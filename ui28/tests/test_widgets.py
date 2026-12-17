"""Exercise the portable entry point through Windows desktop input on a disposable hosted runner."""
import ctypes
import json
import os
from pathlib import Path
import subprocess
import sys
import time
import uuid
import winreg
import hashlib

from PIL import ImageGrab
from pywinauto import Desktop, keyboard, mouse

assert os.environ.get("RUNNER_ENVIRONMENT") == "github-hosted"
with winreg.CreateKey(winreg.HKEY_CURRENT_USER, r"Software\KingProjects12\ObserverControlCenter") as key:
    winreg.SetValueEx(key,"Language",0,winreg.REG_SZ,"russian")
sys.stdout.reconfigure(encoding="utf-8")
profile = Path(os.environ["LOCALAPPDATA"])/"ObserverControlCenter"
profile.mkdir(exist_ok=True)
layout = profile/"widgets.json"
assert not layout.exists(), "Use a clean hosted desktop"
ids = [str(uuid.uuid4()) for _ in range(2)]
items = [dict(Id=ident, Kind=kind, MonitorId="primary", Column=column, Row=0,
              Size=dict(Columns=size,Rows=1), Appearance=dict(Opacity=85))
         for ident,kind,column,size in [(ids[0],0,0,2),(ids[1],4,2,1)]]
legacy = json.dumps(dict(SchemaVersion=1,Widgets=items)).encode()
layout.write_bytes(legacy)
output = Path("glass-evidence").resolve()
output.mkdir(exist_ok=True)
user = ctypes.windll.user32
ui = Desktop(backend="win32")
exe = Path(sys.argv[1]).resolve()
assert hashlib.sha256(exe.read_bytes()).hexdigest()==exe.with_suffix(".exe.sha256").read_text().split()[0]
for window_on_runner in ui.windows():
    if window_on_runner.class_name() in {"CASCADIA_HOSTING_WINDOW_CLASS","ConsoleWindowClass"}:
        window_on_runner.minimize()

def wait(read,description,seconds=15):
    until=time.monotonic()+seconds
    while time.monotonic()<until:
        value=read()
        if value:
            return value
        time.sleep(.08)
    raise AssertionError(description)

def window(title):
    return next((w for w in ui.windows() if w.window_text()==title and w.is_visible()),None)

def start():
    proc=subprocess.Popen([str(exe),"--snapshot-dir",str(output)])
    main=wait(lambda:window("Observer 2.8 — Роутеры"),"main window",65)
    card=wait(lambda:window("Observer · Роутеры"),"restored desktop card")
    wait(lambda:window("Observer · Трафик"),"neighbor card")
    main.minimize()
    user.SetWindowPos(card.handle,0,0,0,0,0,0x13) # HWND_TOP, keep size/position, no activation
    time.sleep(.45)
    return proc,main,card

def current():
    return next(c for c in json.loads(layout.read_bytes())["Widgets"] if c["Id"]==ids[0])

def position():
    entry=current()
    return entry["Column"],entry["Row"]

def point_on_card(x,y):
    # A runner console or the Windows first-use screen can cover a passive desktop widget.
    # Activate only our card and never send a click to an unrelated window.
    def hit():
        return ui.from_point(x,y).handle==card.handle
    if not hit():
        user.SetWindowPos(card.handle,0,0,0,0,0,0x13)
        wait(hit,"widget unobstructed at the pointer",5)
    return x,y

def drag(dx,dy,steps,cancel=False):
    rect=card.rectangle()
    x,y=rect.left+round(cell*.3),rect.top+round(cell*.3)
    mouse.press(coords=point_on_card(x,y))
    try:
        for i in range(1,steps+1):
            mouse.move(coords=(x+round(dx*cell*i/steps),y+round(dy*cell*i/steps)))
            time.sleep(.035)
        grid=wait(lambda:window("Observer · Сетка"),"grid visible during drag")
        time.sleep(.23)
        if steps==12:
            ImageGrab.grab().save(output/"desktop-drag.png")
            hwnd=card.handle
            while hwnd and hwnd!=grid.handle:
                hwnd=user.GetWindow(hwnd,2)
            assert hwnd==grid.handle,"grid above card"
        if cancel:
            keyboard.send_keys("{ESC}")
            wait(lambda:not window("Observer · Сетка"),"Escape closes guide before releasing mouse")
    finally:
        mouse.release(coords=(x+round(dx*cell),y+round(dy*cell)))
    wait(lambda:not window("Observer · Сетка"),"grid dismissed")
    time.sleep(.4)

def menu_item(label):
    for win in Desktop(backend="uia").windows(process=main.process_id()):
        for elem in win.descendants():
            if elem.window_text()==label and elem.is_visible() and elem.rectangle().width()>0:
                return elem

def choose(parent,option):
    r=card.rectangle()
    mouse.click(button="right",coords=point_on_card(r.left+22,r.top+23))
    item=wait(lambda:menu_item(parent),"context menu "+parent)
    center=item.rectangle().mid_point()
    mouse.move(coords=(center.x,center.y))
    time.sleep(.8)
    child=wait(lambda:menu_item(option),"widget submenu "+option)
    if parent=="Непрозрачность":
        ImageGrab.grab().save(output/"desktop-menu.png")
    point=child.rectangle().mid_point()
    mouse.click(coords=(point.x,point.y))

proc,main,card=start()
try:
    dpi=user.GetDpiForWindow(card.handle)
    assert dpi==(120 if "--125" in sys.argv else 96),dpi
    cell=83*dpi/96
    start_rect=card.rectangle()
    print("Widget DPI",dpi,"resolution",user.GetSystemMetrics(0),user.GetSystemMetrics(1),flush=True)
    assert abs(start_rect.width()-324*dpi/96)<3 and abs(start_rect.height()-158*dpi/96)<3
    assert layout.read_bytes()==legacy
    drag(0,1,12)
    assert position()==(0,1),position()
    assert (profile/"widgets.json.v1.bak").read_bytes()==legacy
    drag(0,1,1)
    drag(1,0,1)
    assert position()==(1,2),position()
    assert abs(card.rectangle().left-start_rect.left-cell)<3
    print("PASS grid below card, old layout, slow and fast drag",flush=True)
    drag(1,0,5,True)
    assert position()==(1,2),position()
    drag(2,-2,8)
    wait(lambda:position()==(3,2),"closest unoccupied target committed")
    col,row=position()
    assert col+4<=4 or col>=6 or row>=2,(col,row)
    point=(user.GetSystemMetrics(0)-60,user.GetSystemMetrics(1)//2)
    owner=ui.from_point(*point)
    assert owner.process_id()!=main.process_id()
    if owner.class_name() in ("SysListView32","WorkerW","Progman","SHELLDLL_DefView"):
        mouse.click(coords=point)
    print("PASS Escape, occupied cell, desktop hit test",position(),owner.class_name(),flush=True)
    choose("Непрозрачность","70%")
    wait(lambda:current()["Appearance"]["Opacity"]==70,"save opacity")
    assert position()==(col,row),("opacity",position(),col,row)
    choose("Размер","1 × 1")
    wait(lambda:current()["Size"]["Columns"]==1,"save size")
    wait(lambda:abs(card.rectangle().width()-158*dpi/96)<3,"new size applied to window")
    assert position()==(col,row),("resize",position(),col,row)
    print("PASS context menu opacity and resize",flush=True)
    before=card.rectangle()
    before_bytes=layout.read_bytes()
    print("Saved before restart",position(),before,flush=True)
except Exception:
    ImageGrab.grab().save(output/"desktop-failure.png")
    raise
finally:
    main.close()
    proc.wait(timeout=30)
assert proc.returncode==0
proc,main,card=start()
try:
    print("Restored after restart",position(),card.rectangle(),flush=True)
    assert layout.read_bytes()==before_bytes
    assert position()==(col,row),(position(),col,row)
    assert abs(card.rectangle().left-before.left)<3 and abs(card.rectangle().top-before.top)<3
    assert abs(card.rectangle().width()-158*dpi/96)<3 and current()["Appearance"]["Opacity"]==70
    print("PASS widget layout, dimensions and appearance after full restart",flush=True)
finally:
    main.close()
    proc.wait(timeout=30)
assert proc.returncode==0
