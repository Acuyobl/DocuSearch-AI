"""Worker Python residente para DocuSearch.

Evita pagar en cada pregunta el arranque del intérprete y la importación de LangChain
y LangGraph (2-3 s). Lo lanza la aplicación (ResidentPythonWorker) y vive mientras ella:

- Escucha solo en 127.0.0.1, en un puerto efímero que anuncia en la primera línea de
  stdout como {"port": N}.
- Exige la cabecera Authorization: Bearer <DOCUSEARCH_WORKER_TOKEN>, un token aleatorio
  que genera la aplicación en cada arranque.
- Termina cuando se cierra su stdin: si la aplicación muere, el worker no queda huérfano.
- POST /run/<script> procesa la misma petición JSON que el script por stdin y devuelve
  la misma respuesta. Los errores se informan sin detalles (nunca hay fallback remoto).
"""
from __future__ import annotations

import hmac
import importlib
import json
import os
import sys
import threading
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from types import ModuleType

# Con -I (modo aislado) Python no añade la carpeta del script a sys.path; los workers viven
# junto a este archivo, así que se añade solo esa carpeta (no PYTHONPATH ni el directorio actual).
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

MAX_BODY_BYTES = 200_000
# Única forma de elegir el worker: nombre de script -> módulo. Nada más es importable.
WORKERS = {"opencode_worker.py": "opencode_worker", "langgraph_worker.py": "langgraph_worker"}

_modules: dict[str, ModuleType] = {}
_lock = threading.Lock()


def load(script: str) -> ModuleType:
    """Importa el worker la primera vez; después se reutiliza ya cargado."""
    with _lock:
        if script not in _modules:
            _modules[script] = importlib.import_module(WORKERS[script])
        return _modules[script]


class Handler(BaseHTTPRequestHandler):
    server_version = "DocuSearchWorker"
    sys_version = ""
    token = ""

    def log_message(self, format: str, *args: object) -> None:  # noqa: A002
        # Sin registro por petición: las preguntas y fuentes no deben acabar en logs.
        return

    def _reply(self, status: int, body: object) -> None:
        data = json.dumps(body, ensure_ascii=False).encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def _authorized(self) -> bool:
        expected = f"Bearer {Handler.token}".encode("utf-8")
        received = self.headers.get("Authorization", "").encode("utf-8")
        return bool(Handler.token) and hmac.compare_digest(received, expected)

    def do_GET(self) -> None:  # noqa: N802
        if not self._authorized():
            self._reply(401, {"error": "unauthorized"})
        elif self.path == "/health":
            self._reply(200, {"status": "ready", "loaded": sorted(_modules)})
        else:
            self._reply(404, {"error": "not_found"})

    def do_POST(self) -> None:  # noqa: N802
        if not self._authorized():
            self._reply(401, {"error": "unauthorized"})
            return
        script = self.path.removeprefix("/run/")
        if not self.path.startswith("/run/") or script not in WORKERS:
            self._reply(404, {"error": "not_found"})
            return
        try:
            length = int(self.headers.get("Content-Length", "0"))
        except ValueError:
            length = -1
        if length < 0 or length > MAX_BODY_BYTES:
            self._reply(413, {"error": "Request exceeds the context limit."})
            return
        payload = self.rfile.read(length)
        try:
            module = load(script)
        except ImportError as error:
            print(f"Worker {script} unavailable ({type(error).__name__}: {error}).", file=sys.stderr, flush=True)
            self._reply(503, {"error": f"{script} no está disponible: faltan dependencias de Python."})
            return
        try:
            result = module.handle(payload)
        except Exception as error:  # noqa: BLE001 - mismo contrato que el script: error sin detalles
            print(f"Worker {script} failed ({type(error).__name__}); no fallback was used.", file=sys.stderr, flush=True)
            self._reply(500, {"error": f"{type(error).__name__}"})
            return
        finally:
            flush = getattr(module, "flush_langfuse", None)
            if flush is not None:
                try:
                    flush()
                except Exception:  # noqa: BLE001 - la observabilidad nunca rompe la respuesta
                    pass
        self._reply(200, result)


def exit_when_parent_closes_stdin() -> None:
    sys.stdin.buffer.read()
    os._exit(0)


def main() -> None:
    Handler.token = os.environ.get("DOCUSEARCH_WORKER_TOKEN", "")
    if len(Handler.token) < 32:
        raise SystemExit("DOCUSEARCH_WORKER_TOKEN is missing or too short.")
    server = ThreadingHTTPServer(("127.0.0.1", 0), Handler)
    server.daemon_threads = True
    threading.Thread(target=exit_when_parent_closes_stdin, daemon=True).start()
    # Importación anticipada del worker principal: la primera pregunta ya no la paga.
    for script in sys.argv[1:]:
        if script in WORKERS:
            try:
                load(script)
            except ImportError as error:
                print(f"Worker {script} unavailable ({type(error).__name__}: {error}).", file=sys.stderr, flush=True)
    print(json.dumps({"port": server.server_address[1]}), flush=True)
    server.serve_forever()


if __name__ == "__main__":
    main()
