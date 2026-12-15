"""Exercise the shipping Portable and the actual export buttons on a disposable Windows desktop."""
import ctypes
import platform
import csv
import os
from pathlib import Path
import re
import subprocess
import sys
import time
from zipfile import ZipFile

import win32gui
import win32con
import win32clipboard
from pywintypes import com_error
from win32com.client import Dispatch
from PIL import ImageGrab
from pywinauto import Desktop, keyboard
from pywinauto.controls.uiawrapper import UIAWrapper
from pywinauto.uia_defines import IUIA
from pywinauto.uia_element_info import UIAElementInfo


def wait(read, description, seconds=60):
    end = time.monotonic() + seconds
    while time.monotonic() < end:
        value = read()
        if value:
            return value
        time.sleep(.05)
    raise AssertionError(description)


sys.stdout.reconfigure(encoding="utf-8")
assert os.environ.get("RUNNER_ENVIRONMENT") == "github-hosted"
reports = Path(os.environ["LOCALAPPDATA"]) / "KeeneticObserver" / "Results"
fixture = reports / "export-island-fixture"
fixture.mkdir(parents=True, exist_ok=False)
small = fixture / "07_Office_To_Connections.csv"
header = "Timestamp;Sample;Router;SourceIP;DestinationIP;DestinationPort;Protocol\n"
small.write_text(header + "2026-01-01;1;Office;192.0.2.5;203.0.113.1;443;TCP\n")
count = 50000
with (fixture / "01_All_Connections.csv").open("w") as stream:
    stream.write(header)
    for port in range(1, count+1):
        stream.write(f"2026-01-01;1;Office;192.0.2.5;203.0.113.1;{port};TCP\n")

def select_desktop_scale():
    """Try the regular Windows 11 Display Settings control on this disposable desktop."""
    os.startfile("ms-settings:display")
    desktop = Desktop(backend="uia")
    settings = desktop.window(title="Settings")
    try:
        settings.wait("visible", timeout=15)
        def scale_combo():
            for combo in settings.descendants(control_type="ComboBox"):
                if "scale" in (combo.window_text() + combo.element_info.automation_id).lower():
                    return combo
        combo = wait(scale_combo, "Display Settings scale control", 8)
        combo.expand()
        option = wait(lambda: next((item for item in settings.descendants(control_type="ListItem")
                                    if item.window_text().startswith("125%")), None), "125% scale choice", 5)
        option.select()
        time.sleep(2)
    except Exception as error:
        print("Display Settings:", str(error), flush=True)
    finally:
        if settings.exists(timeout=1):
            settings.close()


if "--try-scale-125" in sys.argv:
    select_desktop_scale()
proc = subprocess.Popen([str(Path(sys.argv[1]).resolve())])
win = Desktop(backend="win32")
uia = IUIA().iuia
evidence = Path("export-evidence")
evidence.mkdir(exist_ok=True)


def window(title):
    return next((w for w in win.windows(process=proc.pid) if w.is_visible() and title in w.window_text()), None)


def element(hwnd, ident):
    root = uia.ElementFromHandle(hwnd)
    found = root.FindFirst(4, uia.CreatePropertyCondition(30011, ident))
    return UIAWrapper(UIAElementInfo(found)) if found else None


def button(ident):
    def ready():
        item = element(main.handle, ident)
        return item if item and item.is_enabled() else None
    return wait(ready, ident, 120)


def status():
    return element(main.handle, "AccessStatus").window_text()


explorer_states = set()


def explorer_for(path, select_file=False):
    for shell_window in Dispatch("Shell.Application").Windows():
        try:
            document = shell_window.Document
            directory = path.parent if select_file else path
            if Path(document.Folder.Self.Path) != directory:
                continue
            if not select_file:
                return shell_window
            try:
                selected = document.SelectedItems
                if not hasattr(selected, "Count"):
                    selected = selected()
                paths = [Path(selected.Item(i).Path) for i in range(selected.Count)]
                if path in paths:
                    return shell_window
                state = tuple(map(str, paths))
            except (com_error, AttributeError, TypeError) as exc:
                state = str(exc)
            if state not in explorer_states:
                print("Explorer selection in", directory.name, state, flush=True)
                explorer_states.add(state)
            # Explorer also exposes the selected row to UI Automation.
            for row in Desktop(backend="uia").window(handle=shell_window.HWND).descendants(control_type="ListItem"):
                if row.window_text() in (path.name, path.stem) and row.is_selected():
                    return shell_window
        except (com_error, AttributeError, TypeError):
            continue


def path_dialog(title, path):
    dialog = wait(lambda: window(title), title)
    def filename_field():
        edits = dialog.descendants(class_name="Edit")
        for edit in edits:
            if edit.control_id() in (1148, 1001) or edit.window_text() in (small.name, small.stem):
                return edit
            parent = edit.parent()
            while parent and parent.handle != dialog.handle:
                if parent.control_id() == 1148:
                    return edit
                parent = parent.parent()
        for edit in edits:
            if edit.parent().class_name() == "ComboBox" and edit.is_visible():
                return edit
        return None

    win32clipboard.OpenClipboard()
    try:
        win32clipboard.EmptyClipboard()
        win32clipboard.SetClipboardText(str(path), win32con.CF_UNICODETEXT)
    finally:
        win32clipboard.CloseClipboard()

    if win32gui.GetForegroundWindow() == dialog.handle:
        keyboard.send_keys("%n^a^v")
        wait(lambda: any(edit.window_text() == str(path) for edit in dialog.descendants(class_name="Edit")), "file name pasted")
        keyboard.send_keys("{ENTER}")
    else:
        native = Desktop(backend="uia").window(handle=dialog.handle)
        print("File fields:", [(item.element_info.automation_id, item.window_text()) for item in native.descendants(control_type="Edit")], flush=True)
        # Modern Save As creates its native edit on focus. The File name combo
        # identifies it even when the shell omits the CSV extension.
        if title == "Save As":
            for combo in native.descendants(control_type="ComboBox"):
                if combo.element_info.automation_id == "FileNameControlHost" or "File name" in combo.window_text():
                    combo.set_focus()
                    break
        field = wait(filename_field, "File name edit in common dialog", 10)
        print("Native dialog in background", title, "field", field.control_id(), flush=True)
        field.send_message(win32con.EM_SETSEL, 0, -1)
        field.send_message(win32con.WM_PASTE)
        wait(lambda: field.window_text() == str(path), "file name pasted")
        accept = wait(lambda: element(dialog.handle, "1"), "Open or Save button")
        accept.iface_invoke.Invoke()
        # On Windows 11 the first Open/Save can navigate to the pasted directory
        # and leave the basename in the field. Confirm that visible selection.
        def navigated_or_closed():
            if not win32gui.IsWindowVisible(dialog.handle):
                return True
            return any(edit.window_text() in (path.name, path.stem) for edit in dialog.descendants(class_name="Edit"))
        wait(navigated_or_closed, "dialog completed or navigated to destination")
        if win32gui.IsWindowVisible(dialog.handle):
            accept = wait(lambda: element(dialog.handle, "1"), "confirm file in destination folder")
            accept.iface_invoke.Invoke()
    try:
        wait(lambda: not win32gui.IsWindowVisible(dialog.handle), "file dialog closed: "+title, 10)
    except AssertionError:
        print("Dialog windows:", [(w.window_text(), w.class_name()) for w in win.windows(process=proc.pid)], flush=True)
        print("Dialog controls:", [(w.class_name(), w.control_id(), w.window_text()) for w in dialog.descendants()
                                    if w.class_name() in ("Button", "Static", "Edit", "ComboBox")], flush=True)
        ImageGrab.grab().save(evidence/("dialog-" + title + ".png"))
        raise
    print("PASS native file dialog", title, path.name, flush=True)


try:
    main = wait(lambda: window("Observer Control Center"), "main window")
    print("Windows", platform.version(), "DPI", ctypes.windll.user32.GetDpiForWindow(main.handle), flush=True)
    button("Module_connections").iface_invoke.Invoke()
    button("AnalyzeAccessCsv").iface_invoke.Invoke()
    export = button("ExportAccessReport")
    assert status().startswith("COMPLETE"), status()
    export.iface_invoke.Invoke()
    island = wait(lambda: window("Mini Island"), "export island")
    primary = element(island.handle, "StatusText")
    detail = element(island.handle, "CountText")
    label = element(island.handle, "ExportValue")
    seen = set()
    end = time.monotonic()+120
    while island.is_visible() and time.monotonic() < end:
        text = label.window_text()
        match = re.fullmatch(r"(CSV|XLSX)\s+(\d+)/(\d+)", text)
        if match and int(match[2]) > 0 and match[1] not in seen:
            assert primary.window_text() == "Routers" and detail.window_text() == "No collection yet"
            assert 0 <= int(match[2]) <= int(match[3])
            seen.add(match[1])
            time.sleep(.035)
            r = island.rectangle()
            ImageGrab.grab(bbox=(r.left,r.top,r.right,r.bottom)).save(evidence/(match[1]+".png"))
            print("PASS live export", text, "with", primary.window_text(), flush=True)
        time.sleep(.025)
    assert seen == {"CSV","XLSX"} and not island.is_visible(), seen
    assert status().startswith("COMPLETE"), status()
    assert "CSV files saved: 3" in status() and "Office_Access_Analysis.xlsx" in status(), status()
    result, = reports.glob("Access_*")
    button("OpenAccessExportFolder").iface_invoke.Invoke()
    wait(lambda: explorer_for(result), "last export folder opened").Quit()
    with (result/"Office_IP_Port.csv").open(encoding="utf-8-sig") as stream:
        assert sum(1 for _ in csv.reader(stream, delimiter=";")) == count+1
    with ZipFile(result/"Office_Access_Analysis.xlsx") as book:
        assert book.testzip() is None and "xl/worksheets/sheet4.xml" in book.namelist()

    export.iface_invoke.Invoke()
    other = wait(lambda: next((p for p in reports.glob("Access_*") if p != result), None), "second export")
    # A directory at the workbook destination causes a real XLSX write failure.
    (other/"Office_Access_Analysis.xlsx").mkdir()
    wait(lambda: status().startswith("PARTIAL"), "XLSX failure reported", 120)
    wait(lambda: not window("Mini Island"), "export island dismissed", 5)
    assert "CSV files saved: 3" in status() and "Office_Access_Analysis.xlsx" in status(), status()
    assert len(list(other.glob("*.csv"))) == 3
    print("PASS XLSX error retains CSV and clears badge", flush=True)

    # Fail directory creation in this disposable profile and retry from the same button.
    parked = reports.with_name("Results-before-failure")
    reports.rename(parked)
    try:
        reports.write_text("test fixture")
        export.iface_invoke.Invoke()
        wait(lambda: status().startswith("ERROR"), "CSV failure reported")
        wait(lambda: not window("Mini Island"), "export island dismissed", 5)
    finally:
        reports.unlink()
        parked.rename(reports)
    print("PASS CSV error clears badge", flush=True)

    button("BtnSettings").iface_invoke.Invoke()
    # WPF menu popup can be part of the main window's automation tree.
    desktop = Desktop(backend="uia")
    def import_item():
        for w in desktop.windows(process=proc.pid):
            item = w.element_info.element.FindFirst(4, uia.CreatePropertyCondition(30005,"Import CSV"))
            if item:
                return UIAWrapper(UIAElementInfo(item))
    wait(import_item, "Import CSV menu").iface_invoke.Invoke()
    path_dialog("Import Keenetic",small)
    button("DashboardExport").iface_invoke.Invoke()
    destination = fixture/"copied отчёт.csv"
    path_dialog("Save As",destination)
    wait(destination.is_file, "dashboard CSV copy")
    assert destination.read_bytes() == small.read_bytes()
    wait(lambda: not window("Mini Island"), "export island dismissed", 5)
    reveal = button("RevealExportedCsv")
    assert element(main.handle, "CsvReceiptText").window_text() == "Last saved CSV: " + destination.name
    reveal.iface_invoke.Invoke()
    wait(lambda: explorer_for(destination, True), "exported CSV selected in Explorer").Quit()
    destination.rename(fixture/"moved.csv")
    reveal.iface_invoke.Invoke()
    wait(lambda: "moved or deleted" in element(main.handle, "CsvReceiptText").window_text(), "missing file feedback")
    assert not reveal.is_enabled()
    print("PASS dashboard CSV receipt, Explorer selection and moved file", flush=True)
finally:
    if proc.poll() is None:
        for w in win.windows(process=proc.pid):
            if "Observer Control Center" in w.window_text():
                win32gui.PostMessage(w.handle, 0x10, 0, 0)
                break
