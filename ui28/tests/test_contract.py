"""Exercise the packaged provider and the production named pipe on a disposable Windows account."""
import json
import os
from pathlib import Path
import struct
import subprocess
import sys
import tempfile
import time
import uuid
from zipfile import ZipFile

assert os.environ.get("RUNNER_ENVIRONMENT") == "github-hosted"
token = uuid.uuid4().hex
address = "\\\\.\\pipe\\Observer28-" + token
host = subprocess.Popen([str(Path(sys.argv[1]).resolve()), token, str(os.getpid())], stdin=subprocess.PIPE)

def connect():
    deadline = time.monotonic() + 15
    while time.monotonic() < deadline:
        if host.poll() is not None:
            raise RuntimeError(f"Provider exited with {host.returncode}")
        try:
            return open(address, "r+b", buffering=0)
        except OSError:
            time.sleep(.05)
    raise TimeoutError(address)

def exact(stream, size):
    data = bytearray()
    while len(data) < size:
        block = stream.read(size-len(data))
        if not block: raise EOFError()
        data.extend(block)
    return bytes(data)

def read(stream):
    size, = struct.unpack("<I",exact(stream,4))
    assert 2 <= size <= 1024**2
    return json.loads(exact(stream,size))

def call(stream, name, args=None, ident=None, version=1):
    ident = ident or str(uuid.uuid4())
    body = json.dumps(dict(id=ident, version=version, command=name, data=args or {})).encode()
    stream.write(struct.pack("<I",len(body))+body)
    while True:
        msg = read(stream)
        if msg.get("id") == ident: return msg

try:
    with connect() as pipe:
        assert call(pipe,"hello",version=2)["error"]["code"]=="version"
    with connect() as pipe:
        pipe.write(struct.pack("<I",1024**2+1))
        try:
            assert not pipe.read(1)
        except BrokenPipeError:
            pass
    with tempfile.TemporaryDirectory() as directory:
        root = Path(directory)
        source = root/"input.csv"
        source.write_text("Timestamp;Sample;Router;SourceIP;DestinationIP;DestinationPort;Protocol\n"
                          "2026-01-01;1;Acceptance;192.0.2.5;203.0.113.18;443;TCP\n")
        key = str(uuid.uuid4())
        with connect() as pipe:
            hello = call(pipe,"hello")
            assert hello["version"] == 1 and "export.analysis" in hello["capabilities"]
            assert "error" in call(pipe,"reports.select",{"path":"\\\\network\\share\\input.csv"})
            selected = call(pipe, "reports.select", {"path": str(source)})
            assert "error" not in selected, selected
            assert source.samefile(selected["result"]["source"]), selected["result"]["source"]
            dest = root/"copy.csv"
            ident = call(pipe,"export.csv",{"path":str(dest)},key)["result"]["operationId"]
        with connect() as pipe:
            msg = call(pipe,"hello")
            restored = msg["snapshot"]["source"]
            assert restored == selected["result"]["source"] and source.samefile(restored), (source, restored)
            assert call(pipe,"export.csv",{"path":str(dest)},key)["result"]["operationId"] == ident
            def complete(op):
                for _ in range(150):
                    state = call(pipe,"snapshot")["result"]
                    if state["activity"]["id"] == op and state["activity"]["state"]!="running":
                        assert state["activity"]["state"]=="complete", state["activity"]
                        return state
                    time.sleep(.05)
                raise TimeoutError(op)
            state=complete(ident)
            assert dest.read_bytes()==source.read_bytes() and len(state["history"])==1
            ident=call(pipe,"export.analysis")["result"]["operationId"]
            state=complete(ident)
            receipt=state["receipt"]
            assert receipt["csvFiles"]==3 and not receipt["workbookError"]
            with ZipFile(receipt["workbook"]) as workbook:
                assert workbook.testzip() is None
            assert "203.0.113.18" in (Path(receipt["workbook"]).parent/"Office_IP_Port.csv").read_text(encoding="utf-8-sig")
    print("PASS version rejection, bounded framing, local paths, reconnect snapshot, no double export, exact CSV copy, core CSV/XLSX")
finally:
    host.stdin.close()
    host.wait(timeout=15)
