"""Additional UI checks on the already running, verified Portable image."""
from ctypes import byref, windll, wintypes
import os
import re
import time
from zipfile import ZipFile

from PIL import ImageGrab
import win32con
import win32gui
import win32clipboard
from pywinauto import keyboard


def exercise_exports(ui,main,fixture,output,wait,press,element,selected):
    assert os.environ.get("RUNNER_ENVIRONMENT")=="github-hosted"
    user=windll.user32
    pid=main.process_id()
    def island():
        return next((w for w in ui.windows(process=pid)
                     if w.window_text()=="Observer · Мини-островок" and w.is_visible()),None)

    def click(name):
        control=wait(lambda:element(name),name,10)
        point=control.rectangle().mid_point()
        pos=wintypes.POINT(point.x,point.y)
        user.ScreenToClient(main.handle,byref(pos))
        packed=(pos.y<<16)|(pos.x&65535)
        user.PostMessageW(main.handle,win32con.WM_LBUTTONDOWN,1,packed)
        user.PostMessageW(main.handle,win32con.WM_LBUTTONUP,0,packed)

    def native_file(action,path):
        click(action)
        dialog=wait(lambda:next((w for w in ui.windows(process=pid)
                    if w.class_name()=="#32770" and w.is_visible()),None),"native file dialog",12)
        # A native IFileDialog can display WM_SETTEXT without updating the chosen path.
        # Paste into the same file name control a user edits on the disposable desktop.
        win32clipboard.OpenClipboard()
        try:
            win32clipboard.EmptyClipboard()
            win32clipboard.SetClipboardText(str(path),win32con.CF_UNICODETEXT)
        finally:
            win32clipboard.CloseClipboard()
        def filled():
            return any(x.window_text()==str(path) for x in dialog.descendants(class_name="Edit"))
        try:
            if win32gui.GetForegroundWindow()==dialog.handle:
                keyboard.send_keys("%n^a^v")
            else:
                field=wait(lambda:next((x for x in dialog.descendants(class_name="Edit")
                           if x.control_id() in (1148,1001)),None),"file name",8)
                field.send_message(win32con.EM_SETSEL,0,-1)
                field.send_message(win32con.WM_PASTE)
            wait(filled,"path entered in native dialog",5)
            if win32gui.GetForegroundWindow()==dialog.handle:
                keyboard.send_keys("{ENTER}")
            else:
                ok=wait(lambda:next((x for x in dialog.descendants(class_name="Button")
                        if x.control_id()==1 and x.is_enabled()),None),"dialog confirmation",5)
                ok.click()
            wait(lambda:not win32gui.IsWindowVisible(dialog.handle),"file dialog dismissed",8)
            print("PASS native dialog",action,path.name,flush=True)
        except AssertionError:
            print("Native dialog controls",[(x.class_name(),x.control_id(),x.window_text()[:100])
                  for x in dialog.descendants() if x.class_name() in ("Button","Edit","Static")],flush=True)
            ImageGrab.grab().save(output/"native-dialog.png")
            raise

    press("В островок")
    small=wait(island,"compact island",8)
    wait(lambda:element("Подробности островка",small),"details button",5).iface_invoke.Invoke()
    wait(lambda:element("Acceptance · PARTIAL",small),"compact router status",6)
    element("Вернуть Observer",small).iface_invoke.Invoke()
    wait(lambda:main.is_visible() and not island(),"restore app",6)
    print("PASS compact island details and restore",flush=True)

    copy=fixture/"копия отчёта.csv"
    source=fixture/"01_All_Connections.csv"
    native_file("Сохранить CSV",copy)
    wait(lambda:copy.is_file() and element("Сохранено CSV: 1 · "+copy.name),"CSV copy receipt",12)
    assert source.read_bytes()==copy.read_bytes()
    press("Показать в папке")
    wait(lambda:selected([copy]),"Explorer selected saved CSV",15).Quit()
    copy.rename(fixture/"moved.csv")
    press("Показать в папке")
    wait(lambda:element("Файл перемещён или удалён."),"missing file message",6)
    print("PASS native Save As, exact CSV, Explorer selection and moved file",flush=True)

    # Real analysis, CSV writes and XLSX compression are long enough to observe both stages.
    count=32000
    large=fixture/"long.csv"
    with large.open("w") as stream:
        stream.write(source.read_text().splitlines()[0]+"\n")
        for port in range(1,count+1):
            stream.write(f"2026-01-01;1;Acceptance;192.0.2.5;203.0.113.18;{port};TCP\n")
    native_file("Выбрать CSV",large)
    wait(lambda:element(str(large.resolve())) or element(str(large)),"new source selected",8)
    def folders():
        return set(fixture.parent.glob("Access_*"))
    before=folders()
    press("Экспорт CSV и XLSX")
    small=wait(island,"temporary export indicator",8)
    seen=set()
    observed=set()
    end=time.monotonic()+80
    while time.monotonic()<end and small.is_visible():
        badge=element("Статус экспорта",small)
        primary=element("Вернуть Observer",small)
        if not badge or not primary:
            time.sleep(.025)
            continue
        # Qt exposes Accessible.description through UIA_FullDescriptionPropertyId.
        description=badge.element_info.element.GetCurrentPropertyValue(30159) or ""
        router_label=primary.element_info.element.GetCurrentPropertyValue(30159) or ""
        if len(observed)<5 and description not in observed:
            observed.add(description)
            print("Observed badge",repr(description),repr(router_label),flush=True)
        match=re.fullmatch(r"(CSV|XLSX)\s+(\d+)/(\d+)",description)
        if match and match[1] not in seen:
            assert 0<=int(match[2])<=int(match[3])=={"CSV":3,"XLSX":4}[match[1]]
            assert router_label=="Роутеров в отчёте: 1",router_label
            seen.add(match[1])
            r=small.rectangle()
            if ui.from_point(r.left+30,r.top+30).process_id()==pid:
                ImageGrab.grab(bbox=(r.left,r.top,r.right,r.bottom)).save(output/("island-"+match[1]+".png"))
            print("PASS export badge and unchanged router status",description,flush=True)
        time.sleep(.025)
    assert seen=={"CSV","XLSX"},(seen,observed)
    wait(lambda:element("Выгрузка завершена") and not island(),"finished badge cleared",10)
    export,=folders()-before
    assert len(list(export.glob("*.csv")))==3
    with ZipFile(export/"Office_Access_Analysis.xlsx") as book:
        assert book.testzip() is None
    with (export/"Office_IP_Port.csv").open(encoding="utf-8-sig") as stream:
        assert sum(1 for _ in stream)==count+1

    before=folders()
    press("Экспорт CSV и XLSX")
    until=time.monotonic()+45
    while time.monotonic()<until and not (folders()-before):
        time.sleep(.01)
    partial,=folders()-before
    (partial/"Office_Access_Analysis.xlsx").mkdir()
    wait(lambda:element("Частичный результат") and not island(),"workbook error and badge dismissal",45)
    assert len(list(partial.glob("*.csv")))==3
    press("Экспорт CSV и XLSX")
    wait(island,"export started again",8)
    press("Отменить")
    wait(lambda:element("Выгрузка отменена") and not island(),"cancel export and dismiss progress",12)
    print("PASS workbook failure retains 3 CSV files, cancellation clears progress",flush=True)
