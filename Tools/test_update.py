"""Локальная раздача проверочного установщика Full Lock."""

import argparse
import hashlib
import json
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("setup", type=Path)
    parser.add_argument("--port", type=int, default=8765)
    parser.add_argument("--bad-hash", action="store_true", help="отдать неверный SHA-256")
    parser.add_argument("--slow", action="store_true", help="дать время на отмену")
    args = parser.parse_args()
    sha = hashlib.sha256()
    with args.setup.open("rb") as source:
        for chunk in iter(lambda: source.read(1024 * 1024), b""):
            sha.update(chunk)
    size = args.setup.stat().st_size
    name = "FullLock_Setup_v99.0.exe"

    class Handler(BaseHTTPRequestHandler):
        def do_GET(self):
            if self.path == "/latest":
                self.headers_for("application/json", len(body))
                self.wfile.write(body)
            elif self.path == "/" + name:
                self.headers_for("application/octet-stream", size)
                try:
                    with args.setup.open("rb") as source:
                        chunk_size = max(1, min(1024 * 1024, size // 100))
                        for index, chunk in enumerate(iter(lambda: source.read(chunk_size), b"")):
                            self.wfile.write(chunk)
                            if args.slow and index < 100:
                                time.sleep(0.1)
                except (ConnectionResetError, ConnectionAbortedError, BrokenPipeError):
                    pass  # Игрок отменил загрузку.
            else:
                self.send_error(404)

        def headers_for(self, kind, length):
            self.send_response(200)
            self.send_header("Content-Type", kind)
            self.send_header("Content-Length", str(length))
            self.end_headers()

    with ThreadingHTTPServer(("127.0.0.1", args.port), Handler) as server:
        base = f"http://127.0.0.1:{server.server_port}"
        asset = dict(name=name, size=size, browser_download_url=base + "/" + name,
                     digest="sha256:" + ("0" * 64 if args.bad_hash else sha.hexdigest()))
        body = json.dumps(dict(tag_name="v99.0", assets=[asset])).encode()
        print(f"-updatefeed {base}/latest", flush=True)
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            pass


if __name__ == "__main__":
    main()
