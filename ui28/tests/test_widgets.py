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

def pointer(x,y):
    # Never click a system or third-party window, including OOBE on hosted ARM.
    hit=ui.from_point(x,y).handle==card.handle
    if not hit and "--125" not in sys.argv:
        raise AssertionError("Desktop pointer does not hit the widget")
    return hit

def key(vk):
    # An arrow without KF_EXTENDED is the numeric keypad key in the Windows Qt plugin.
    flags=(user.MapVirtualKeyW(vk,0)<<16)|1
    if vk in (0x25,0x26,0x27,0x28,0x5d): flags|=1<<24
    assert user.PostMessageW(card.handle,0x100,vk,flags)
    assert user.PostMessageW(card.handle,0x101,vk,flags|0xc0000000)
    time.sleep(.10)

def drag(dx,dy,steps,cancel=False):
    rect=card.rectangle()
    x,y=rect.left+round(cell*.3),rect.top+round(cell*.3)
    assert pointer(x,y)
    mouse.press(coords=(x,y))
    try:
        for i in range(1,steps+1):
            coords=(x+round(dx*cell*i/steps),y+round(dy*cell*i/steps))
            mouse.move(coords=coords)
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
            if user.GetForegroundWindow()==card.handle:
                keyboard.send_keys("{ESC}")
            else:
                key(0x1b)
            wait(lambda:not window("Observer · Сетка"),"Escape closes guide before releasing mouse")
    finally:
        coords=x+round(dx*cell),y+round(dy*cell)
        mouse.release(coords=coords)
    wait(lambda:not window("Observer · Сетка"),"grid dismissed")
    time.sleep(.4)

def menu_item(label):
    for win in Desktop(backend="uia").windows(process=main.process_id()):
        for elem in win.descendants():
            if elem.window_text()==label and elem.is_visible() and elem.rectangle().width()>0:
                return elem

def choose(parent,option):
    r=card.rectangle()
    x,y=r.left+22,r.top+23
    assert pointer(x,y)
    mouse.click(button="right",coords=(x,y))
    item=wait(lambda:menu_item(parent),"context menu "+parent)
    center=item.rectangle().mid_point()
    assert ui.from_point(center.x,center.y).process_id()==main.process_id()
    mouse.move(coords=(center.x,center.y))
    time.sleep(.8)
    child=wait(lambda:menu_item(option),"widget submenu "+option)
    if parent=="Непрозрачность":
        ImageGrab.grab().save(output/"desktop-menu.png")
    point=child.rectangle().mid_point()
    assert ui.from_point(point.x,point.y).process_id()==main.process_id()
    mouse.click(coords=(point.x,point.y))

def covered_arm_display(rect):
    # Verify a system surface actually owns the screen before taking the alternative path.
    # This never clicks it, dismisses a prompt, or changes any privacy setting.
    assert "--125" in sys.argv and user.GetDpiForWindow(card.handle)==120
    from win32com.client import GetObject
    owner=ui.from_point(rect.left+22,rect.top+23)
    pid=owner.process_id()
    assert pid!=main.process_id()
    wmi=GetObject("winmgmts:")
    process,=list(wmi.ExecQuery(f"SELECT Name,ExecutablePath FROM Win32_Process WHERE ProcessId={pid}"))
    name=process.Name.lower()
    print("Desktop owner",name,owner.class_name(),flush=True)
    assert name in {"cloudexperiencehostbroker.exe","cloudexperiencehost.exe","applicationframehost.exe",
                    "useroobebroker.exe","wwahost.exe","oobeldr.exe","oobenetworkconnectionflow.exe",
                    "oobeuser.exe","oobesettings.exe","webexperiencehost.exe","runtimebroker.exe"},name
    print("::warning::Windows first-run UI owns the ARM desktop. No ARM pointer test. Checking native 120 DPI card geometry, editor and full restart instead.",flush=True)
    main.restore()
    def click(name):
        item=wait(lambda:menu_item(name),"accessible control "+name,8)
        item.iface_invoke.Invoke()
    click("Ещё")
    click("Виджеты рабочего стола")
    wait(lambda:window("Observer 2.8 — Виджеты рабочего стола"),"desktop editor page")
    # Query the Qt window directly, as in the workspace test. Enumerating all
    # desktop descendants through a foreground OOBE surface misses static text.
    from pywinauto.uia_defines import IUIA
    uia=IUIA().iuia
    root=uia.ElementFromHandle(main.handle)
    def text_count(name):
        condition=uia.CreateAndCondition(uia.CreatePropertyCondition(30005,name),
                                         uia.CreatePropertyCondition(30003,50020))
        return root.FindAll(4,condition).Length
    def count_label(n):
        return root.FindFirst(4,uia.CreatePropertyCondition(30005,f"Размещено карточек: {n}"))
    def live_cards(routers,traffic):
        titles=[w.window_text() for w in ui.windows(process=main.process_id()) if w.is_visible()]
        return titles.count("Observer · Роутеры")==routers and titles.count("Observer · Трафик")==traffic
    wait(lambda:count_label(2) and live_cards(1,1),"two saved desktop cards before editing")
    click("Изменить раскладку")
    wait(lambda:text_count("Трафик")==1 and live_cards(0,0),"two-card draft opened")
    initial=text_count("Роутеры")
    assert initial>=1
    click("Очистить")
    wait(lambda:text_count("Трафик")==0 and text_count("Роутеры")==initial-1,"only the draft cleared")
    assert layout.read_bytes()==legacy
    click("Отмена")
    wait(lambda:count_label(2) and live_cards(1,1),"discard restored both cards")
    restored_rect=window("Observer · Роутеры").rectangle()
    assert all(abs(getattr(restored_rect,k)-getattr(rect,k))<3 for k in ("left","top","right","bottom"))
    assert layout.read_bytes()==legacy
    print("PASS draft cleared, discard restored both actual desktop windows and unchanged layout",flush=True)
    click("Изменить раскладку")
    wait(lambda:text_count("Трафик")==1 and live_cards(0,0),"second draft opened")
    click("Добавить виджет")
    wait(lambda:text_count("Роутеры")==initial+1,"additional router tile visible in draft")
    click("Готово")
    wait(lambda:count_label(3) and live_cards(2,1),"saved third card")
    assert (profile/"widgets.json.v1.bak").read_bytes()==legacy
    assert len(json.loads(layout.read_bytes())["Widgets"])==3
    assert current()["Appearance"]["Opacity"]==85 and position()==(0,0)
    main.minimize()
    def restored():
        cards=[w for w in ui.windows(process=main.process_id()) if w.window_text()=="Observer · Роутеры"]
        if len(cards)==2:
            return next((w for w in cards if abs(w.rectangle().left-rect.left)<3 and abs(w.rectangle().top-rect.top)<3),None)
    restored_card=wait(restored,"restored original widget with the second router card")
    assert abs(restored_card.rectangle().width()-rect.width())<3
    print("PASS Windows 11 editor clear/discard, add/save, v1 backup, desktop geometry at DPI 120",flush=True)
    return restored_card

proc,main,card=start()
try:
    dpi=user.GetDpiForWindow(card.handle)
    assert dpi==(120 if "--125" in sys.argv else 96),dpi
    scale=1.25 if "--qt125" in sys.argv else dpi/96
    cell=83*scale
    start_rect=card.rectangle()
    print("Widget DPI",dpi,"resolution",user.GetSystemMetrics(0),user.GetSystemMetrics(1),flush=True)
    assert abs(start_rect.width()-324*scale)<3 and abs(start_rect.height()-158*scale)<3,start_rect
    physical=pointer(start_rect.left+22,start_rect.top+23)
    if not physical:
        card=covered_arm_display(start_rect)
        col,row=position()
    else:
        # Exercise keyboard cancellation on an active and unobstructed card too.
        mouse.click(coords=(start_rect.left+22,start_rect.top+23))
        wait(lambda:user.GetForegroundWindow()==card.handle,"card has desktop focus",5)
        keyboard.send_keys("{DOWN}")
        wait(lambda:window("Observer · Сетка"),"grid via keyboard",5)
        if user.GetForegroundWindow()==card.handle: keyboard.send_keys("{ESC}")
        else: key(0x1b)
        wait(lambda:not window("Observer · Сетка"),"keyboard move cancelled",5)
        assert position()==(0,0) and layout.read_bytes()==legacy
        print("PASS keyboard arrows, Esc and unchanged legacy layout",flush=True)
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
        wait(lambda:abs(card.rectangle().width()-158*scale)<3,"new size applied to window")
        assert position()==(col,row),("resize",position(),col,row)
        print("PASS context menu opacity and resize",flush=True)
    before=card.rectangle()
    before_bytes=layout.read_bytes()
    print("Saved before restart",position(),before,flush=True)
except Exception:
    if "--125" not in sys.argv: ImageGrab.grab().save(output/"desktop-failure.png")
    raise
finally:
    main.close()
    proc.wait(timeout=30)
assert proc.returncode==0
proc,main,card=start()
try:
    if not physical:
        wait(lambda:sum(w.window_text()=="Observer · Роутеры" for w in ui.windows(process=main.process_id()))==2,
             "both router cards after restart")
        cards=wait(lambda:[w for w in ui.windows(process=main.process_id()) if w.window_text()=="Observer · Роутеры"
                           and abs(w.rectangle().left-before.left)<3 and abs(w.rectangle().top-before.top)<3],
                   "original widget after restart at 125%")
        card=cards[0]
    print("Restored after restart",position(),card.rectangle(),flush=True)
    assert layout.read_bytes()==before_bytes
    assert position()==(col,row),(position(),col,row)
    assert abs(card.rectangle().left-before.left)<3 and abs(card.rectangle().top-before.top)<3
    assert abs(card.rectangle().width()-(158 if physical else 324)*scale)<3
    assert current()["Appearance"]["Opacity"]==(70 if physical else 85)
    print("PASS widget layout, dimensions and appearance after full restart",flush=True)
finally:
    main.close()
    proc.wait(timeout=30)
assert proc.returncode==0
