"""A read-only fixture using only the disposable Windows runner's own private NIC."""
from contextlib import contextmanager
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import ipaddress
import json
import os
import socket
import threading
from urllib.parse import urlsplit


@contextmanager
def local_router():
    assert os.environ.get("RUNNER_ENVIRONMENT") == "github-hosted"
    private = [ipaddress.ip_network(block) for block in ("10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16")]
    addresses = socket.gethostbyname_ex(socket.gethostname())[2]
    host = next((address for address in addresses if any(ipaddress.ip_address(address) in block for block in private)), None)
    if host is None:
        yield None
        return

    class LocalOnly(ThreadingHTTPServer):
        def verify_request(self, request, client_address):
            return client_address[0] == host

    class Router(BaseHTTPRequestHandler):
        def log_message(self, fmt, *args):
            pass

        def do_GET(self):
            path = urlsplit(self.path).path
            self.server.received.append(path)
            routes = {
                "/auth": {},
                "/rci/show/version": {"manufacturer": "Keenetic", "release": "fixture"},
                "/rci/show/ip/hotspot/host": [{"ip":"192.0.2.5","mac":"02:00:00:00:00:05","name":"Endpoint"}],
                "/rci/show/ip/nat": [{"src":"192.0.2.5","sport":"12345","dst":host,
                                      "dport":str(self.server.server_port),"protocol":"tcp"}],
                "/rci/show/ip/route": [],
                "/rci/show/interface": {},
                "/rci/show/ip/hotspot/summary": {"host":[{"mac":"02:00:00:00:00:05","name":"Endpoint",
                    "sumbytes":6144,"rxbytes":4096,"txbytes":2048}]},
            }
            if path not in routes:
                self.send_error(404)
                return
            if path == "/rci/show/ip/nat" and self.server.fail_nat:
                self.send_error(500)
                return
            payload = json.dumps(routes[path]).encode()
            self.send_response(200)
            self.send_header("Content-Type","application/json")
            self.send_header("Content-Length",str(len(payload)))
            self.end_headers()
            self.wfile.write(payload)

    with LocalOnly((host,0), Router) as server:
        server.fail_nat = False
        server.received = []
        worker = threading.Thread(target=server.serve_forever, daemon=True)
        worker.start()
        try:
            yield server
        finally:
            server.shutdown()
            worker.join(timeout=5)
