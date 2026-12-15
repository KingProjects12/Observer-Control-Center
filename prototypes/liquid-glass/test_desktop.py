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

from PIL import Image, ImageStat
from pywinauto import Desktop
from pywinauto.uia_defines import IUIA

sys.stdout.reconfigure(encoding="utf-8")
assert os.environ.get("RUNNER_ENVIRONMENT") == "github-hosted"
def wait(read, description, seconds=45):
    end = time.monotonic() + seconds
    while time.monotonic() < end:
        value = read()
        if value:
            return value
        time.sleep(.15)
    raise AssertionError(description)

def choose_scale():
    os.startfile("ms-settings:display")
    window = Desktop(backend="uia").window(title="Settings")
    window.wait("visible", timeout=20)
    try:
        combo = wait(lambda: next((e for e in window.descendants(control_type="ComboBox")
                     if "scale" in (e.window_text()+e.element_info.automation_id).lower()), None), "Scale")
        combo.expand()
        item = wait(lambda: next((e for e in window.descendants(control_type="ListItem")
                    if e.window_text().startswith("125%")), None), "125%")
        item.select()
        time.sleep(2)
    finally:
        window.close()

if "--125" in sys.argv:
    choose_scale()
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
with tempfile.TemporaryDirectory(prefix="Glass-accept-") as temp:
    folder = Path(temp)
    exe = folder / source.name
    shutil.copyfile(source, exe)
    assert list(folder.iterdir()) == [exe]
    env = os.environ.copy()
    for key in list(env):
        if key.startswith(("QT_", "QML", "QTDIR")):
            del env[key]
    env["PATH"] = os.pathsep.join([str(Path(os.environ["SystemRoot"])/"System32"), os.environ["SystemRoot"]])
    proc = subprocess.Popen([str(exe), "--snapshot-dir", str(output)], cwd=folder, env=env)
    ui = Desktop(backend="win32")
    title = "Observer Glass — "
    def find(name):
        if proc.poll() is not None:
            raise AssertionError(f"Launcher exited early: {proc.returncode}")
        return next((w for w in ui.windows() if w.is_visible() and w.window_text() == title+name), None)

    main = wait(lambda: find("Обзор сети"), "Qt Quick window", 80)
    try:
        dpi = user.GetDpiForWindow(main.handle)
        print(platform.platform(), "window DPI:", dpi, "launcher PID:", proc.pid, "view PID:", main.process_id(), flush=True)
        assert dpi == (120 if "--125" in sys.argv else 96)
        uia = IUIA().iuia
        def press(name):
            # Read the actual accessible button exposed by QML, then invoke its press action.
            panel = uia.ElementFromHandle(main.handle)
            control = wait(lambda: panel.FindFirst(4,uia.CreatePropertyCondition(30005,name)), name, 10)
            from pywinauto.controls.uiawrapper import UIAWrapper
            from pywinauto.uia_element_info import UIAElementInfo
            UIAWrapper(UIAElementInfo(control)).iface_invoke.Invoke()

        def screenshot(index):
            path = output / f"screen-{index}.png"
            wait(lambda: path.exists() and path.stat().st_size > 15000, "rendered screenshot")
            with Image.open(path).convert("RGB") as pic:
                assert pic.width >= 625 and pic.height >= 430 and max(ImageStat.Stat(pic).stddev) > 15
                print(path.name, pic.size, flush=True)
        screenshot(0)
        press("Состояние сети")
        wait(lambda: uia.ElementFromHandle(main.handle).FindFirst(4,
             uia.CreatePropertyCondition(30005,"Архив · резервный канал офлайн")), "island details")
        press("Состояние сети")
        press("Роутеры")
        wait(lambda: find("Роутеры"), "router view")
        screenshot(1)
        press("События")
        wait(lambda: find("События"), "event view")
        screenshot(2)
        press("Обзор")
        wait(lambda: find("Обзор сети"), "overview restored")
        print("PASS single EXE, offline runtime, dock navigation, island details and real rendered frames")
    finally:
        main.close()
        proc.wait(timeout=30)
    assert proc.returncode == 0 and list(folder.iterdir()) == [exe]
