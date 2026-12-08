import json
import subprocess
import sys
import unittest
from unittest.mock import patch

from pydantic import ValidationError

import opencode_worker


def request(**overrides: object) -> opencode_worker.Request:
    payload = {
        "base_url": "http://127.0.0.1:4097",
        "password": "secreto",
        "provider_id": "opencode",
        "model_id": "free-model",
        "timeout": 10,
        "question": "What SLA?",
        "sources": [{"id": 1, "code": "TEST-001", "title": "Synthetic", "page": 1, "text": "SLA 99.99%."}],
        "system": "Use only the provided sources.",
    }
    payload.update(overrides)
    return opencode_worker.Request.model_validate(payload)


class FakeResponse:
    def __init__(self, data: object, status: int = 200) -> None:
        self._data = data
        self.status_code = status

    def raise_for_status(self) -> None:
        if self.status_code >= 400:
            raise RuntimeError(f"HTTP {self.status_code}")

    def json(self) -> object:
        return self._data


class FakeClient:
    instances: list["FakeClient"] = []

    def __init__(self, **kwargs: object) -> None:
        self.kwargs = kwargs
        self.session_payload: dict | None = None
        self.prompt_payload: dict | None = None
        self.deleted = False
        FakeClient.instances.append(self)

    def __enter__(self) -> "FakeClient":
        return self

    def __exit__(self, *args: object) -> None:
        return None

    def get(self, path: str, params: object = None) -> FakeResponse:
        if path == "/api/session/ses_test/message":
            return FakeResponse(
                {
                    "data": [
                        {
                            "type": "assistant",
                            "content": [{"type": "text", "text": '{"answer":"SLA 99.99%","citations":[1]}'}],
                            "tokens": {"input": 3, "output": 5},
                            "finish": "stop",
                        }
                    ]
                }
            )
        raise AssertionError(path)

    def post(self, path: str, json: object = None) -> FakeResponse:
        # Servidor solo con la API clásica: /session no existe y el worker cae a /api.
        if path == "/session":
            return FakeResponse({}, 404)
        if path == "/api/session":
            self.session_payload = json  # type: ignore[assignment]
            return FakeResponse({"data": {"id": "ses_test"}})
        if path == "/api/session/ses_test/prompt":
            self.prompt_payload = json  # type: ignore[assignment]
            return FakeResponse({"data": {}})
        raise AssertionError(path)

    def delete(self, path: str) -> FakeResponse:
        self.deleted = path == "/api/session/ses_test"
        return FakeResponse({})


class NewApiClient(FakeClient):
    """OpenCode 1.19+/2.x: sesión síncrona con /session/{id}/message."""

    def post(self, path: str, json: object = None) -> FakeResponse:
        if path == "/session":
            self.session_payload = json  # type: ignore[assignment]
            return FakeResponse({"id": "ses_new"})
        if path == "/session/ses_new/message":
            self.prompt_payload = json  # type: ignore[assignment]
            return FakeResponse({
                "parts": [{"type": "text", "text": '{"answer":"SLA 99.99%","citations":[1]}'}],
                "info": {"tokens": {"input": 7, "output": 2}},
            })
        raise AssertionError(path)

    def delete(self, path: str) -> FakeResponse:
        self.deleted = path == "/session/ses_new"
        return FakeResponse({})


class NotOpenCode2Client(FakeClient):
    """Responde 200 pero no crea sesión en ninguna de las dos APIs."""

    def post(self, path: str, json: object = None) -> FakeResponse:
        if path in ("/session", "/api/session"):
            return FakeResponse({})
        raise AssertionError(path)


class OpenCodeWorkerTests(unittest.TestCase):
    def setUp(self) -> None:
        FakeClient.instances.clear()

    def test_check_mode_reports_langchain(self) -> None:
        result = subprocess.run(
            [sys.executable, "-I", opencode_worker.__file__, "--check"],
            capture_output=True, check=True, timeout=30,
        )
        payload = json.loads(result.stdout.decode("utf-8"))
        self.assertEqual(payload["status"], "ready")
        self.assertEqual(payload["framework"], "LangChain")
        self.assertEqual(payload["provider"], "opencode-local")

    def test_rejects_remote_endpoint(self) -> None:
        with self.assertRaises(ValidationError):
            request(base_url="https://api.example.com")

    def test_rejects_cloud_model(self) -> None:
        with self.assertRaises(ValidationError):
            request(model_id="cloud-model")

    def test_chain_creates_denied_session_and_parses_answer(self) -> None:
        with patch.object(opencode_worker.httpx, "Client", FakeClient):
            result = opencode_worker.build_chain(request()).invoke(
                {"context": '{"question":"What SLA?","sources":[{"id":1,"text":"SLA 99.99%."}]}'}
            )
        self.assertEqual(result["answer"], "SLA 99.99%")
        self.assertEqual(result["citations"], [1])
        self.assertEqual(result["input_tokens"], 3)
        self.assertEqual(result["output_tokens"], 5)
        client = FakeClient.instances[-1]
        self.assertTrue(client.deleted)
        self.assertEqual(
            client.session_payload["permissions"],
            [{"action": "*", "resource": "*", "effect": "deny"}],
        )
        self.assertEqual(
            client.session_payload["model"],
            {"providerID": "opencode", "id": "free-model"},
        )
        self.assertIn("SLA 99.99%", client.prompt_payload["text"])
        self.assertIn("Use only the provided sources.", client.prompt_payload["text"])

    def test_chain_uses_new_session_api(self) -> None:
        with patch.object(opencode_worker.httpx, "Client", NewApiClient):
            result = opencode_worker.build_chain(request()).invoke(
                {"context": '{"question":"What SLA?","sources":[{"id":1,"text":"SLA 99.99%."}]}'}
            )
        self.assertEqual(result["answer"], "SLA 99.99%")
        self.assertEqual((result["input_tokens"], result["output_tokens"]), (7, 2))
        client = FakeClient.instances[-1]
        self.assertTrue(client.deleted)
        self.assertEqual(
            client.session_payload["permissions"],
            [{"action": "*", "resource": "*", "effect": "deny"}],
        )
        self.assertIn("SLA 99.99%", client.prompt_payload["parts"][0]["text"])

    def test_chain_rejects_non_open_code_2_server(self) -> None:
        with patch.object(opencode_worker.httpx, "Client", NotOpenCode2Client):
            with self.assertRaises(ValueError):
                opencode_worker.build_chain(request()).invoke(
                    {"context": '{"question":"What SLA?","sources":[{"id":1,"text":"SLA 99.99%."}]}'}
                )

    def test_parse_answer_rejects_plain_text(self) -> None:
        with self.assertRaises(ValueError):
            opencode_worker.parse_answer("no json here")


if __name__ == "__main__":
    unittest.main()
