"""Run just the distributed x64 file on a disposable machine without a Qt SDK."""
import ctypes as c
from ctypes import wintypes as wt
import hashlib
import os
from pathlib import Path
import platform
import shutil
import struct
import subprocess
import sys
import tempfile
import time
import winreg

from PIL import Image, ImageStat
from pywinauto import Desktop
from pywinauto.uia_defines import IUIA

sys.stdout.reconfigure(encoding="utf-8")
assert os.environ.get("RUNNER_ENVIRONMENT") == "github-hosted"
with winreg.CreateKey(winreg.HKEY_CURRENT_USER, r"Software\KingProjects12\ObserverControlCenter") as key:
    winreg.SetValueEx(key,"Language",0,winreg.REG_SZ,"russian")
def wait(read, description, seconds=45):
    end = time.monotonic() + seconds
    while time.monotonic() < end:
        value = read()
        if value:
            return value
        time.sleep(.15)
    raise AssertionError(description)

source = Path(sys.argv[1]).resolve()
expected = source.with_suffix(".exe.sha256").read_text().split()[0]
assert hashlib.sha256(source.read_bytes()).hexdigest() == expected
with source.open("rb") as stream:
    stream.seek(0x3c)
    stream.seek(struct.unpack("<I", stream.read(4))[0])
    assert stream.read(6) == b"PE\x00\x00\x64\x86", "launcher is not x64"
output = Path("glass-evidence").resolve()
output.mkdir(exist_ok=True)
user = c.windll.user32
k = c.windll.kernel32
with tempfile.TemporaryDirectory(prefix="Glass-accept-",ignore_cleanup_errors=True) as temp:
    folder = Path(temp)
    exe = folder / source.name
    shutil.copyfile(source, exe)
    assert list(folder.iterdir()) == [exe]
    env = os.environ.copy()
    for key in list(env):
        if key.startswith(("QT_", "QML", "QTDIR")):
            del env[key]
    env["PATH"] = os.pathsep.join([str(Path(os.environ["SystemRoot"])/"System32"), os.environ["SystemRoot"]])
    # Create real 2.7.3-format input files only in this disposable runner profile.
    fixture = Path(os.environ["LOCALAPPDATA"])/"KeeneticObserver"/"Results"/"ui28-accept"
    fixture.mkdir(parents=True,exist_ok=False)
    (fixture/"00_Router_Status.csv").write_text("Router;Status;OfficeRows;AllRows;ReportFolder\nAcceptance;COMPLETE;1;1;\n")
    (fixture/"01_All_Connections.csv").write_text("Timestamp;Sample;Router;SourceIP;DestinationIP;DestinationPort;Protocol\n2026-01-01;1;Acceptance;192.0.2.5;203.0.113.18;443;TCP\n")
    proc = subprocess.Popen([str(exe), "--snapshot-dir", str(output)], cwd=folder, env=env)
    ui = Desktop(backend="win32")
    title = "Observer 2.8 — "
    def find(page, expanded=False):
        if proc.poll() is not None:
            raise AssertionError(f"Launcher exited early: {proc.returncode}")
        name=title+page+(" · Состояние" if expanded else "")
        return next((w for w in ui.windows() if w.is_visible() and w.window_text()==name),None)
    def remove_exited_copy():
        try:
            exe.unlink(missing_ok=True)
            return True
        except PermissionError:
            return False
    try:
        main=wait(lambda: find("Роутеры"),"Qt window",80)
    except Exception:
        if (output/"qml-errors.txt").exists():
            print((output/"qml-errors.txt").read_text(encoding="utf-8"))
        if proc.poll() is not None:
            wait(remove_exited_copy,"release failed-launch image",30)
        raise
    uia=IUIA().iuia
    def element(name,window=None):
        from pywinauto.controls.uiawrapper import UIAWrapper
        from pywinauto.uia_element_info import UIAElementInfo
        root=uia.ElementFromHandle((window or main).handle)
        obj=root.FindFirst(4,uia.CreatePropertyCondition(30005,name))
        return UIAWrapper(UIAElementInfo(obj)) if obj else None
    def press(name):
        control=wait(lambda:element(name),name,12)
        from pywinauto.uia_defines import NoPatternInterfaceError
        try:
            action = control.iface_invoke
        except NoPatternInterfaceError:
            control.iface_toggle.Toggle()
        else:
            action.Invoke()
    def frame(page, mode):
        path=output/f"screen-{page}-{mode}.png"
        wait(lambda:path.exists() and path.stat().st_size>12000,"window capture "+path.name,15)
        with Image.open(path) as pic:
            assert pic.width>=620 and max(ImageStat.Stat(pic.convert("RGB")).stddev)>13
            return pic.convert("RGB").copy()
    def exercise_app():
        dpi=user.GetDpiForWindow(main.handle)
        print(platform.platform(),"actual window DPI",dpi,flush=True)
        assert dpi==(120 if "--125" in sys.argv else 96)
        wait(lambda:element("Ядро 2.7.3"),"verified local provider")
        closed=frame(0,"closed")
        press("Состояние сети")
        wait(lambda:find("Роутеры",True),"UIA island expanded")
        detail=wait(lambda:element("Acceptance · COMPLETE"),"visible island detail")
        assert not detail.element_info.element.CurrentIsOffscreen
        opened=frame(0,"open")
        from PIL import ImageChops
        region=(closed.width//4,0,3*closed.width//4,min(130,closed.height))
        assert ImageChops.difference(closed.crop(region),opened.crop(region)).getbbox()
        # Use actual window input for the same button, then exercise the keyboard handler.
        control=element("Состояние сети")
        point=control.rectangle().mid_point()
        pos=wt.POINT(point.x,point.y)
        user.ScreenToClient(main.handle,c.byref(pos))
        packed=(pos.y<<16)|(pos.x&65535)
        user.SendMessageW(main.handle,0x201,1,packed)
        user.SendMessageW(main.handle,0x202,0,packed)
        wait(lambda:find("Роутеры"),"mouse closed island")
        control.element_info.element.SetFocus()
        user.PostMessageW(main.handle,0x100,0x20,0x390001)
        user.PostMessageW(main.handle,0x101,0x20,0xc0390001)
        wait(lambda:find("Роутеры",True),"keyboard opened island")
        user.PostMessageW(main.handle,0x100,0x1b,0x10001)
        user.PostMessageW(main.handle,0x101,0x1b,0xc0010001)
        wait(lambda:find("Роутеры"),"Escape closed island")
        # A refreshed snapshot must drive both the table and the island.
        (fixture/"00_Router_Status.csv").write_text("Router;Status;OfficeRows;AllRows;ReportFolder\nAcceptance;PARTIAL;1;2;\n")
        press("Обновить данные")
        wait(lambda:element("PARTIAL   ·   2"),"live router table after refresh")
        press("Состояние сети")
        wait(lambda:element("Acceptance · PARTIAL"),"updated island status")
        press("Состояние сети")
        press("Отчёты")
        wait(lambda:find("Отчёты"),"dock navigation")
        press("Экспорт CSV и XLSX")
        wait(lambda:element("Выгрузка завершена"),"core export completed")
        files=list(fixture.parent.glob("Access_*/Office_Access_Analysis.xlsx"))
        assert files and any("203.0.113.18" in (f.parent/"Office_IP_Port.csv").read_text(encoding="utf-8-sig") for f in files)
        button=element("Показать в папке")
        assert button and button.is_enabled()
        press("Показать в папке")
        from win32com.client import Dispatch
        from pywintypes import com_error
        observed=set()
        def selected(files=files):
            for shell in Dispatch("Shell.Application").Windows():
                try:
                    doc=shell.Document
                    folder_path=Path(doc.Folder.Self.Path)
                    expected_files=[p for p in files if p.parent.samefile(folder_path)]
                    if not expected_files:
                        continue
                    try:
                        entries=doc.SelectedItems
                        if not hasattr(entries,"Count"): entries=entries()
                        paths=[Path(entries.Item(i).Path) for i in range(entries.Count)]
                        if any(p.samefile(item) for item in paths for p in expected_files):
                            return shell
                        status=tuple(x.name for x in paths)
                    except (AttributeError,TypeError,com_error,OSError) as exc:
                        status=type(exc).__name__
                    if status not in observed:
                        observed.add(status)
                        print("Explorer selection",folder_path.name,status,flush=True)
                    rows=Desktop(backend="uia").window(handle=shell.HWND).descendants(control_type="ListItem")
                    if any(row.is_selected() and row.window_text() in (p.name,p.stem)
                           for row in rows for p in expected_files):
                        return shell
                except (AttributeError,TypeError,com_error,OSError): pass
        wait(selected,"Explorer selected the exported workbook",30).Quit()
        frame(1,"closed")
        print("PASS desktop navigation, router state, core XLSX and Explorer",flush=True)
        if "--125" not in sys.argv:
            from export_ui import exercise_exports
            exercise_exports(ui,main,fixture,output,wait,press,element,selected)
    try:
        if "--workspace" in sys.argv:
            from workspace_ui import exercise_workspace
            wait(lambda:element("Ядро 2.7.3"),"verified local provider")
            exercise_workspace(ui,main,fixture,output,wait,press,element,find,frame)
        else:
            exercise_app()
    finally:
        if proc.poll() is None:
            print("Closing application",main.window_text(),flush=True)
            assert user.PostMessageW(main.handle,0x10,0,0)
            try:
                proc.wait(timeout=18)
            except subprocess.TimeoutExpired:
                print("Remaining application windows",[(w.class_name(),w.window_text()[:70]) for w in ui.windows(process=main.process_id())],flush=True)
                if (output/"lifetime.txt").exists(): print((output/"lifetime.txt").read_text(),flush=True)
                raise
    assert proc.returncode==0 and list(folder.iterdir())==[exe]
    # ARM emulation can keep the image mapped briefly after exit.
    wait(remove_exited_copy,"release portable image after orderly exit",30)
    if "--workspace" not in sys.argv:
        print("PASS router snapshot update, mouse/keyboard/UIA island, dock, core export, Explorer selection",flush=True)
    print("PASS orderly exit and standalone image cleanup",flush=True)
