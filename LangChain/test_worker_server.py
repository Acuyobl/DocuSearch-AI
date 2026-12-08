"""Pruebas del worker residente sin red ni dependencias de LangChain: workers falsos en memoria."""
from __future__ import annotations

import json
import os
import subprocess
import sys
import threading
import unittest
import urllib.error
import urllib.request
from http.server import ThreadingHTTPServer
from types import SimpleNamespace

import worker_server

TOKEN = "t" * 64


def fake_worker(handle, flushes: list | None = None) -> SimpleNamespace:
    module = SimpleNamespace(handle=handle)
    if flushes is not None:
        module.flush_langfuse = lambda: flushes.append(1)
    return module


class WorkerServerTests(unittest.TestCase):
    def setUp(self) -> None:
        worker_server.Handler.token = TOKEN
        worker_server._modules.clear()
        self.server = ThreadingHTTPServer(("127.0.0.1", 0), worker_server.Handler)
        self.server.daemon_threads = True
        threading.Thread(target=self.server.serve_forever, daemon=True).start()
        self.base = f"http://127.0.0.1:{self.server.server_address[1]}"

    def tearDown(self) -> None:
        self.server.shutdown()
        self.server.server_close()
        worker_server._modules.clear()

    def call(self, path: str, body: bytes | None = b"{}", token: str | None = TOKEN) -> tuple[int, dict]:
        headers = {"Authorization": f"Bearer {token}"} if token else {}
        request = urllib.request.Request(self.base + path, data=body, headers=headers,
                                         method="POST" if body is not None else "GET")
        try:
            with urllib.request.urlopen(request, timeout=10) as response:
                return response.status, json.loads(response.read())
        except urllib.error.HTTPError as error:
            return error.code, json.loads(error.read())

    def test_rejects_missing_or_wrong_token(self) -> None:
        self.assertEqual(self.call("/health", body=None, token=None)[0], 401)
        self.assertEqual(self.call("/run/opencode_worker.py", token="otro")[0], 401)

    def test_only_known_workers_are_reachable(self) -> None:
        self.assertEqual(self.call("/run/os.py")[0], 404)
        self.assertEqual(self.call("/run/../opencode_worker.py")[0], 404)
        self.assertEqual(self.call("/otra")[0], 404)

    def test_runs_worker_and_returns_its_json(self) -> None:
        received: list[bytes] = []
        flushes: list[int] = []
        worker_server._modules["opencode_worker.py"] = fake_worker(
            lambda payload: received.append(payload) or {"answer": "ok", "citations": [1]}, flushes)
        status, body = self.call("/run/opencode_worker.py", b'{"question":"q"}')
        self.assertEqual((status, body), (200, {"answer": "ok", "citations": [1]}))
        self.assertEqual(received, [b'{"question":"q"}'])
        self.assertEqual(flushes, [1])

    def test_worker_error_is_reported_without_details(self) -> None:
        def fail(payload: bytes) -> dict:
            raise ValueError("secreto del documento")
        worker_server._modules["langgraph_worker.py"] = fake_worker(fail)
        status, body = self.call("/run/langgraph_worker.py")
        self.assertEqual(status, 500)
        self.assertNotIn("secreto", json.dumps(body))

    def test_oversized_request_is_rejected(self) -> None:
        worker_server._modules["opencode_worker.py"] = fake_worker(lambda payload: {})
        status, _ = self.call("/run/opencode_worker.py", b"x" * (worker_server.MAX_BODY_BYTES + 1))
        self.assertEqual(status, 413)

    def test_health_lists_loaded_workers(self) -> None:
        worker_server._modules["opencode_worker.py"] = fake_worker(lambda payload: {})
        self.assertEqual(self.call("/health", body=None), (200, {"status": "ready", "loaded": ["opencode_worker.py"]}))


class WorkerProcessTests(unittest.TestCase):
    def test_announces_port_and_exits_when_stdin_closes(self) -> None:
        env = dict(os.environ, DOCUSEARCH_WORKER_TOKEN=TOKEN)
        process = subprocess.Popen([sys.executable, "-I", worker_server.__file__], env=env,
                                   stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
        try:
            port = json.loads(process.stdout.readline())["port"]
            self.assertGreater(port, 0)
            process.stdin.close()
            self.assertEqual(process.wait(timeout=10), 0)
        finally:
            if process.poll() is None:
                process.kill()
            process.stdout.close()
            process.stderr.close()

    def test_refuses_to_start_without_token(self) -> None:
        env = {k: v for k, v in os.environ.items() if k != "DOCUSEARCH_WORKER_TOKEN"}
        result = subprocess.run([sys.executable, "-I", worker_server.__file__], env=env,
                                stdin=subprocess.DEVNULL, capture_output=True, timeout=30)
        self.assertNotEqual(result.returncode, 0)


if __name__ == "__main__":
    unittest.main()
