"""Desktop acceptance check. Run only on an isolated GitHub-hosted Windows runner."""
import argparse, ctypes, json, os, pathlib, subprocess, time, uuid
import sys
import winreg
sys.stdout.reconfigure(encoding='utf-8')
from ctypes import wintypes
from PIL import ImageGrab
from pywinauto import Desktop, mouse, keyboard

def until(read, description, seconds=16):
    end = time.monotonic() + seconds
    while time.monotonic() < end:
        value = read()
        if value:
            return value
        time.sleep(.12)
    raise AssertionError(description)

parser = argparse.ArgumentParser()
parser.add_argument("exe", type=pathlib.Path)
parser.add_argument("--seed", action="store_true")
parser.add_argument("--resumed-pid", type=int)
args = parser.parse_args()
assert os.environ.get("RUNNER_ENVIRONMENT") == "github-hosted"
profile = pathlib.Path(os.environ["LOCALAPPDATA"]) / "ObserverControlCenter"
layout = profile / "widgets.json"
if args.resumed_pid:
    saved = json.loads(layout.read_text(encoding="utf-8-sig"))
    ids = [item["Id"].lower() for item in saved["Widgets"]]
else:
    assert not layout.exists(), "a fresh Windows test profile is required"
    profile.mkdir(exist_ok=True)
    with winreg.CreateKey(winreg.HKEY_CURRENT_USER, r"Software\KingProjects12\ObserverControlCenter") as key:
        winreg.SetValueEx(key, "Language", 0, winreg.REG_SZ, "russian")
    ids = [str(uuid.uuid4()) for _ in range(2)]
    widgets = [dict(Id=i, Kind=k, MonitorId="primary", Column=col, Row=0,
                    Size=dict(Columns=cols, Rows=1), Appearance=dict(Animations=False,Opacity=100))
               for i,k,col,cols in [(ids[0],0,0,2),(ids[1],4,2,1)]]
    layout.write_text(json.dumps(dict(SchemaVersion=1, Widgets=widgets)))
    if args.seed:
        sys.exit(0)
out = pathlib.Path("widget-evidence")
out.mkdir(exist_ok=True)
ui = Desktop(backend="win32")
u = ctypes.windll.user32

def start():
    proc = subprocess.Popen([str(args.exe.resolve())])
    main, card = windows_for(proc.pid)
    return proc, main, card

def windows_for(pid):
    wins = lambda: ui.windows(process=pid, visible_only=True)
    main = until(lambda: next((w for w in wins() if "Observer Control Center" in w.window_text()), None), "main window")
    until(lambda: len(wins()) >= 3, "desktop cards")
    main.minimize()
    card = until(lambda: next((w for w in wins() if w.handle != main.handle and w.rectangle().width() > w.rectangle().height()*1.8 and w.rectangle().height()>90),None), "router card")
    return main, card
def position():
    w = next(x for x in json.loads(layout.read_text(encoding="utf-8-sig"))["Widgets"] if x["Id"].lower()==ids[0])
    return w["Column"],w["Row"]
def snap(card, name):
    r=card.rectangle()
    ImageGrab.grab(bbox=(r.left,r.top,r.right,r.bottom)).save(out/name)
def guide(proc):
    return [w for w in ui.windows(process=proc.pid) if w.is_visible() and w.rectangle().width() >= u.GetSystemMetrics(0)*.85 and w.rectangle().height() >= u.GetSystemMetrics(1)*.8 and not w.window_text()]
def drag(dx,dy,steps,cancel=False):
    r=card.rectangle()
    x,y=r.left+int(cell*.3),r.top+int(cell*.3)
    mouse.press(coords=(x,y))
    try:
        for n in range(1,steps+1):
            mouse.move(coords=(x+round(dx*cell*n/steps),y+round(dy*cell*n/steps)))
            time.sleep(.025)
            if steps==12 and n==8:
                until(lambda: guide(proc), "grid during drag")
                time.sleep(.15)
                ImageGrab.grab().save(out/"drag.png")
                hwnd = card.handle
                guide_hwnd = guide(proc)[0].handle
                while hwnd and hwnd != guide_hwnd:
                    hwnd = u.GetWindow(hwnd, 2)  # GW_HWNDNEXT, lower in Z order
                assert hwnd==guide_hwnd,"guide must stay below the dragged card"
        until(lambda:guide(proc),"placement grid visible")
        if cancel: keyboard.send_keys("{ESC}")
    finally:
        mouse.release(coords=(x+round(dx*cell),y+round(dy*cell)))
    until(lambda:not guide(proc),"placement grid dismissed")
    time.sleep(.25)
for window in ui.windows():
    if window.class_name() in {"CASCADIA_HOSTING_WINDOW_CLASS","ConsoleWindowClass"}:
        window.minimize()
if args.resumed_pid:
    from types import SimpleNamespace
    proc = SimpleNamespace(pid=args.resumed_pid)
    main,card = windows_for(proc.pid)
else:
    proc,main,card = start()
r=card.rectangle()
dpi = u.GetDpiForWindow(card.handle)
cell = 83*dpi/96
assert abs(r.width()-324*dpi/96)<2 and abs(r.height()-158*dpi/96)<2, "Card size changed"
legacy_bytes = layout.read_bytes()
print("Primary desktop",u.GetSystemMetrics(0),u.GetSystemMetrics(1),"dpi",u.GetDpiForWindow(card.handle),"monitors",u.GetSystemMetrics(80),flush=True)
time.sleep(.7)
snap(card,"routers.png")
drag(0,1,12)
assert position()==(0,1),position()
backup = layout.with_name("widgets.json.v1.bak")
assert backup.read_bytes() == legacy_bytes, "Original layout backup"
saved = json.loads(layout.read_text(encoding="utf-8-sig"))
neighbor = next(w for w in saved["Widgets"] if w["Id"].lower() == ids[1])
assert saved["SchemaVersion"] == 2 and (neighbor["Column"],neighbor["Row"]) == (4,0)
assert abs(card.rectangle().top-r.top-cell)<2, "Vertical half-step distance"
print("PASS old layout migration, card size and slow drag",flush=True)
if args.resumed_pid:
    sys.exit(0)
# Clear the second grid row occupied by the neighboring 1 × 1 card.
drag(0,1,1)
assert position()==(0,2),position()
drag(1,0,1)
assert position()==(1,2),position()
assert abs(card.rectangle().left-r.left-cell)<2, "Horizontal half-step distance"
print("PASS fast drag",flush=True)
drag(1,0,5,True)
assert position()==(1,2),position()
assert abs(card.rectangle().left-(r.left+cell))<3
print("PASS Escape",flush=True)
drag(2,-2,8)
col,row=position()
assert col + 4 <= 4 or col >= 6 or row >= 2, "The snapped footprint overlaps the neighbor"
print("PASS occupied target",position(),flush=True)
point=(u.GetSystemMetrics(0)-60,u.GetSystemMetrics(1)//2)
owner=ui.from_point(*point)
assert owner.process_id()!=proc.pid,"desktop covered by application"
mouse.click(coords=point)
print("PASS ordinary desktop click",flush=True)
before=card.rectangle()
main.close()
proc.wait(timeout=15)
proc,main,card=start()
assert position()==(col,row) and abs(card.rectangle().left-before.left)<2 and abs(card.rectangle().top-before.top)<2
print("PASS full restart",flush=True)
main.close()
proc.wait(timeout=15)

proc,main,card=start()
automation=Desktop(backend="uia")
def menu_item(label):
    for window in automation.windows(process=proc.pid):
        for item in window.descendants(control_type="MenuItem"):
            if item.window_text()==label and item.is_visible():
                return item
def change(parent,child):
    global card
    r=card.rectangle()
    mouse.click(button="right",coords=(r.left+28,r.top+28))
    item=until(lambda: menu_item(parent),"widget menu "+parent)
    rect=item.rectangle()
    center=rect.mid_point()
    mouse.move(coords=(center.x,center.y))
    time.sleep(1)
    def visible_option():
        found=menu_item(child)
        if found: return found
        return None
    child_item=visible_option()
    if not child_item:
        item.expand()
        time.sleep(.4)
        child_item=visible_option()
    ImageGrab.grab().save(out/("opacity-menu.png" if child=="70%" else "size-menu.png"))
    print("Menu",parent,rect,flush=True)
    if child_item:
        cp=child_item.rectangle().mid_point()
        mouse.click(coords=(cp.x,cp.y))
    else:
        from pywinauto.uia_defines import IUIA
        keyboard.send_keys("{RIGHT}{HOME}")
        for _ in range(8):
            el=IUIA().iuia.GetFocusedElement()
            print("Focused",el.CurrentName,flush=True)
            if el.CurrentName==child: break
            keyboard.send_keys("{DOWN}")
        assert el.CurrentName==child
        keyboard.send_keys("{ENTER}")
    time.sleep(.4)
    card=until(lambda:next((w for w in ui.windows(process=proc.pid) if w.window_text()=="Роутеры"),None),"restored router card")
def state():
    return next(x for x in json.loads(layout.read_text())["Widgets"] if x["Id"].lower()==ids[0])
change("Непрозрачность","70%")
assert state()["Appearance"]["Opacity"]==70, state()
change("Размер","1 × 1")
size = state()["Size"]
assert (size["Columns"],size["Rows"])==(1,1), size
r=card.rectangle()
assert abs(r.width()-r.height())<3, r
print("PASS direct opacity and resize",flush=True)
main.close()
proc.wait(timeout=15)
