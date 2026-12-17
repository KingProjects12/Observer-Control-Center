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
from local_router import local_router

assert os.environ.get("RUNNER_ENVIRONMENT") == "github-hosted"
token = uuid.uuid4().hex
address = "\\\\.\\pipe\\Observer28-" + token
profile = Path(os.environ["LOCALAPPDATA"])/"ObserverControlCenter"
layout = profile/"widgets.json"
assert not layout.exists(), "Use a fresh disposable profile"
profile.mkdir(exist_ok=True)
original = json.dumps({"SchemaVersion":1,"Widgets":[
    dict(Id=str(uuid.uuid4()),Kind=kind,MonitorId="primary",Column=i*2,Row=0,
         Size={"Columns":2 if i==0 else 1,"Rows":1},Appearance={"Opacity":85})
    for i,kind in enumerate([0,4])]}).encode()
layout.write_bytes(original)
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
        assert call(pipe,"hello")["version"]==1
        assert call(pipe,"journal.clear",version=2)["error"]["code"]=="version"
    # A different process on this same test account is not the provider's GUI.
    peer_test = """
import sys, time
for _ in range(100):
    try:
        foreign=open(sys.argv[1],"r+b",buffering=0)
        break
    except OSError:
        time.sleep(.025)
else:
    raise TimeoutError("No listener")
with foreign:
    try: assert not foreign.read(1)
    except BrokenPipeError: pass
"""
    subprocess.run([sys.executable,"-c",peer_test,address],check=True,timeout=10)
    print("PASS local same-account non-owner client rejected, command version checked")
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
            other=root/"unexpected.csv"
            assert call(pipe,"export.csv",{"path":str(other)},key)["error"]["code"]=="conflict"
            assert not other.exists()
            def complete(op, expected="complete"):
                for _ in range(800):
                    state = call(pipe,"snapshot")["result"]
                    if state["activity"]["id"] == op and state["activity"]["state"]!="running":
                        assert state["activity"]["state"]==expected, state["activity"]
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
            assert "error" in call(pipe,"router.probe",{"addresses":"203.0.113.5"})
            assert "error" in call(pipe,"collection.nat",{"addresses":"192.168.1.1"})
            assert "error" in call(pipe,"collection.retry",{})
            assert "error" in call(pipe,"analysis.tcp",{})
            assert "error" in call(pipe,"filters.save",{"kind":"analysis","text":"bad"})
            assert not call(pipe,"snapshot")["result"]["filter"]
            state=call(pipe,"snapshot")["result"]
            assert state["filter"]==state["natFilter"]==""
            nat=profile/"nat-network-filters.txt"
            analysis=profile/"analysis-network-filters.txt"
            assert not nat.exists() and not analysis.exists()
            def save(kind,text,previous=""):
                return call(pipe,"filters.save",dict(kind=kind,text=text,previous=previous))
            network="192.0.2.0/24"
            other="203.0.113.0/24"
            assert save("nat",network+";"+network)["result"]["value"]==network
            assert save("analysis",other)["result"]["value"]==other
            assert nat.read_text()==network and analysis.read_text()==other
            nat.write_text(other)
            assert save("nat","",network)["error"]["code"]=="state"
            assert nat.read_text()==other and not list(profile.glob("*.tmp"))
            assert call(pipe,"reports.refresh")["result"]["natFilter"]==other
            for kind in ("nat","analysis"):
                assert save(kind,"",other)["result"]["value"]==""
            assert nat.read_bytes()==analysis.read_bytes()==b""
            print("PASS independent filters, empty profile, normalized CIDR and stale edit protection")
            prefs=state["settings"]
            alt=next(t["id"] for t in state["themes"] if t["id"]!=prefs["theme"])
            changed=dict(language="ru" if prefs["language"]=="en" else "en",
                         theme=alt,snow=not prefs["snow"])
            saved_prefs=call(pipe,"settings.save",changed)
            assert saved_prefs.get("result",{}).get("accepted"),saved_prefs.get("error")
            read_prefs=call(pipe,"snapshot")["result"]["settings"]
            assert all(read_prefs[k]==v for k,v in changed.items())
            assert read_prefs["autoCheck"]==prefs["autoCheck"]
            assert "error" in call(pipe,"settings.save",dict(changed,theme="unknown"))
            saved_prefs=call(pipe,"settings.save",prefs)
            assert saved_prefs.get("result",{}).get("accepted"),saved_prefs.get("error")
            assert call(pipe,"snapshot")["result"]["settings"]==prefs
            print("PASS theme, language, snow and unchanged stable update preference")
            protocol=profile/"collector-protocol.txt"
            assert prefs["https"] and not protocol.exists()
            protocol.write_text("http")
            assert not call(pipe,"reports.refresh")["result"]["settings"]["https"]
            assert protocol.read_bytes()==b"http"
            for value in (True,False,True):
                reply=call(pipe,"settings.protocol",dict(https=value))
                assert reply.get("result",{}).get("accepted"),reply.get("error")
                assert protocol.read_bytes()==(b"https" if value else b"http")
                assert call(pipe,"snapshot")["result"]["settings"]["https"]==value
            print("PASS saved collector protocol read and changed only on request")
            pages=root/"pages.csv"
            pages.write_text("Router;Port\n"+"".join(f"router_{i};{i}\n" for i in range(56)))
            selected=call(pipe,"reports.select",dict(path=str(pages)))["result"]
            assert selected["receipt"] is None
            for off,expected in [(0,25),(25,25),(50,6),(90,0)]:
                page=call(pipe,"table.page",dict(view="csv",offset=off))["result"]
                assert page["total"]==56 and len(page["rows"])==expected
                assert page["rows"]==[[f"router_{i}",str(i)] for i in range(off,off+expected)]
            pages.write_text("Router;Port\nUpdated;443\n")
            assert call(pipe,"reports.refresh")["result"]["reportRevision"]>selected["reportRevision"]
            assert call(pipe,"table.page",dict(view="csv"))["result"]["rows"]==[["Updated","443"]]
            assert "error" not in call(pipe,"reports.select",dict(path=str(source)))
            print("PASS first, next, final, empty page and refresh after replacing the same CSV")
            later=root/"later.csv"
            later.write_text(source.read_text().replace("203.0.113.18","203.0.113.19"))
            compare=call(pipe,"analysis.compare",{"files":[str(source)],"later":[str(later)]})
            state=complete(compare["result"]["operationId"])
            assert state["analysis"]["destinations"]==2 and state["analysis"]["changes"]==2
            assert not state["analysis"]["canCheckTcp"]
            tab=call(pipe,"table.page",{"view":"changes","query":"203.0.113.19"})["result"]
            assert tab["total"]==1 and "NEW OBSERVATION" in tab["rows"][0],tab
            saved=complete(call(pipe,"export.analysis")["result"]["operationId"])["receipt"]
            assert saved["csvFiles"]>3 and Path(saved["workbook"]).exists(),saved
            assert call(pipe,"analysis.clear")["result"]["accepted"]
            cleared=call(pipe,"snapshot")["result"]
            assert cleared["analysis"] is None and cleared["receipt"] is None
            table=call(pipe,"table.page",{"view":"csv","query":"192.0.2.5"})["result"]
            assert table["total"]==1 and "Acceptance" in table["rows"][0]
            broken=root/"wrong.csv"
            broken.write_text("First;Second\na;b\n")
            state=complete(call(pipe,"analysis.run",{"files":[str(source),str(broken)]})["result"]["operationId"],"partial")
            assert "Required NAT columns" in state["activity"]["error"]
            complete(call(pipe,"analysis.run",{"files":[str(broken)]})["result"]["operationId"],"error")
            assert call(pipe,"snapshot")["result"]["analysis"] is None
            imported=complete(call(pipe,"flow.import",{"path":str(source)})["result"]["operationId"])
            assert Path(imported["source"]).is_file()
            assert "203.0.113.18" in Path(imported["source"]).read_text(encoding="utf-8-sig")
            screen={"screenColumns":12,"screenRows":8}
            def widget_state():
                return call(pipe,"snapshot")["result"]["layout"]
            def change(action,**args):
                result=call(pipe,"widgets.change",dict(screen,action=action,stamp=widget_state()["stamp"],**args))
                assert "error" not in result, result
                return widget_state()
            call(pipe,"widgets.refresh",screen)
            before=widget_state()
            card=before["cards"][0]
            assert before["cards"][1]["column"]==4 and layout.read_bytes()==original
            assert change("begin")["editing"]
            assert not change("clear")["cards"]
            assert len(change("discard")["cards"])==2 and layout.read_bytes()==original
            prediction=call(pipe,"widgets.target",dict(screen,id=card["id"],x=3,y=0))["result"]
            assert prediction["valid"] and prediction["row"]>=2
            moved=change("move",id=card["id"],x=3,y=0)
            assert (moved["cards"][0]["column"],moved["cards"][0]["row"])==(prediction["column"],prediction["row"])
            assert (profile/"widgets.json.v1.bak").read_bytes()==original
            assert "error" in call(pipe,"widgets.change",dict(screen,action="remove",stamp=before["stamp"],id=card["id"]))
            locked=change("lock",id=card["id"])
            assert "error" in call(pipe,"widgets.change",dict(screen,action="move",stamp=locked["stamp"],id=card["id"],x=1,y=4))
            styled=change("appearance",id=card["id"],values={"opacity":70,"accent":"#00FFAA"})
            assert styled["cards"][0]["appearance"]["opacity"]==70
            assert change("begin")["editing"]
            change("add",kind="Tcp",rows=1,columns=1)
            assert len(change("commit")["cards"])==3
            assert len(json.loads(layout.read_bytes())["Widgets"])==3
            with local_router() as router:
                if router is None:
                    print("SKIP local RCI fixture: hosted runner has no eligible private address")
                else:
                    host_ip,port=router.server_address
                    options=dict(addresses=f"{host_ip}:{port}",user="fixture",password="test-only-secret",
                                 vpn=True,https=False,samples=1,interval=1,period=0)
                    assert "error" in call(pipe,"collection.nat",options)
                    assert not router.received
                    options["allowHttp"]=True
                    def run(name,args,expected="complete"):
                        reply=call(pipe,name,args)
                        assert "result" in reply, reply.get("error")
                        return complete(reply["result"]["operationId"],expected)
                    assert "TCP" in run("router.probe",options)["checkResult"]
                    router.fail_nat=True
                    failed=run("collection.nat",options,"partial")
                    assert failed["retryCount"]==1
                    router.fail_nat=False
                    collected=run("collection.retry",options)
                    assert collected["routers"][0]["status"]=="COMPLETE" and collected["retryCount"]==0
                    assert collected["connectionCount"]==1
                    names={Path(item["path"]).name for item in collected["reportViews"]}
                    assert {"00_Router_Status.csv","01_All_Connections.csv","07_Office_To_Connections.csv"}<=names,names
                    assert "test-only-secret" not in json.dumps(collected)
                    assert "error" not in call(pipe,"filters.save",{"kind":"analysis","text":host_ip+"/32"})
                    tested=run("analysis.run",{"files":[collected["source"]]})
                    assert tested["analysis"]["canCheckTcp"] and tested["analysis"]["destinations"]==1
                    assert "error" in call(pipe,"analysis.tcp",{})
                    assert run("analysis.tcp",{"confirmed":True})["analysis"]["openTcp"]==1
                    traffic=run("collection.traffic",options)
                    assert traffic["deviceCount"]==1 and traffic["activeDevices"]==1
                    assert traffic["trafficBars"][0]["fraction"]==1
                    assert any(v["traffic"] and Path(v["path"]).samefile(traffic["trafficFile"]) for v in traffic["reportViews"])
                    assert "test-only-secret" not in json.dumps(traffic)
                    traffic_copy=root/"traffic-copy.csv"
                    run("export.csv",{"view":"traffic","path":str(traffic_copy)})
                    assert traffic_copy.read_bytes()==Path(traffic["trafficFile"]).read_bytes()
                    assert set(router.received)<={"/auth","/rci/show/version","/rci/show/ip/hotspot/host",
                        "/rci/show/ip/nat","/rci/show/ip/route","/rci/show/interface","/rci/show/ip/hotspot/summary"}
                    print("PASS local RCI fixture: blocked unconfirmed HTTP, router probe, NAT error and retry, observed TCP, TOP traffic and export")
    print("PASS offline flow import, editor cancel and commit, v1 backup, collision placement, lock, appearance, stale change rejection")
    print("PASS comparison, query, changes export, partial/bad CSV, router guardrails")
    print("PASS version rejection, bounded framing, local paths, reconnect snapshot, no double export, exact CSV copy, core CSV/XLSX")
finally:
    host.stdin.close()
    host.wait(timeout=15)
