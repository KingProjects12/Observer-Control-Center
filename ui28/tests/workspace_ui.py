"""Use only the current test image and its own disposable profile."""
from ctypes import windll
import json
import os
from pathlib import Path
import time
import winreg

from pywinauto.uia_defines import IUIA, NoPatternInterfaceError
from pywinauto.controls.uiawrapper import UIAWrapper
from pywinauto.uia_element_info import UIAElementInfo
from win32com.client import GetObject


def exercise_workspace(ui,main,fixture,output,wait,press,element,find,frame):
    assert os.environ.get("RUNNER_ENVIRONMENT")=="github-hosted"
    uia=IUIA().iuia
    user=windll.user32
    pid=main.process_id()
    profile=Path(os.environ["LOCALAPPDATA"])/"ObserverControlCenter"
    layout=profile/"widgets.json"
    assert not layout.exists()
    pages=["Роутеры","Отчёты","Фильтры","Журнал","Сбор данных","Соединения","Анализ и TCP",
           "TOP трафика","Виджеты рабочего стола","Проблемы","Обновления","Настройки","Справка"]

    def control(name,kind=None):
        cond=uia.CreatePropertyCondition(30005,name)
        if kind is not None:
            cond=uia.CreateAndCondition(cond,uia.CreatePropertyCondition(30003,kind))
        for w in ui.windows(process=pid):
            if w.handle!=main.handle and not w.is_visible(): continue
            root=uia.ElementFromHandle(w.handle)
            results=root.FindAll(4,cond)
            for i in range(results.Length):
                found=results.GetElement(i)
                if not found.CurrentIsOffscreen:
                    return UIAWrapper(UIAElementInfo(found))

    def menu(page):
        label=pages[page]
        press("Ещё")
        item=wait(lambda:control(label,50011) or control(label),label+" in the dock menu",6)
        try:
            item.iface_invoke.Invoke()
        except NoPatternInterfaceError:
            pt=item.rectangle().mid_point()
            assert ui.from_point(pt.x,pt.y).process_id()==pid
            item.click_input()
        wait(lambda:find(label),"navigate "+label,6)
        print("PASS Dock",label,flush=True)

    def set_value(label,text):
        box=wait(lambda:control(label),"field "+label,5)
        box.element_info.element.SetFocus()
        box.iface_value.SetValue(text)
        wait(lambda:box.iface_value.CurrentValue==text,label+" draft",5)

    def arrow(label,vk):
        combo=wait(lambda:control(label),"combo "+label,6)
        combo.element_info.element.SetFocus()
        scan=(user.MapVirtualKeyW(vk,0)<<16)|1
        user.PostMessageW(main.handle,0x100,vk,scan)
        user.PostMessageW(main.handle,0x101,vk,scan|0xc0000000)
        time.sleep(.15)

    def read_layout(size):
        if not layout.is_file(): return False
        return len(json.loads(layout.read_bytes())["Widgets"])==size

    press("Фильтры")
    wait(lambda:find(pages[2]),"Filters")
    field="Фильтр · Сбор NAT"
    target=profile/"nat-network-filters.txt"
    assert not target.exists()
    set_value(field,"192.0.2.0/24")
    press("Сохранить · Сбор NAT")
    wait(lambda:target.exists() and target.read_text()=="192.0.2.0/24" and element("Фильтры сохранены."),"persist through UI",6)
    set_value(field,"")
    press("Сохранить · Сбор NAT")
    wait(lambda:target.read_bytes()==b"" and element("Сохранено. Все назначения."),"clear through UI",6)
    assert not (profile/"analysis-network-filters.txt").exists()
    frame(2,"closed")
    print("PASS blank filter, save and clear NAT without touching the analysis filter",flush=True)
    press("Журнал")
    wait(lambda:find(pages[3]),"session log")
    frame(3,"closed")
    menu(4)
    wait(lambda:element("Начать сбор NAT"),"collection form",5)
    frame(4,"closed")
    menu(5)
    wait(lambda:element("203.0.113.18"),"CSV table",7)
    csv=fixture/"01_All_Connections.csv"
    csv.write_text(csv.read_text().replace("203.0.113.18","203.0.113.19"))
    press("Обновить данные")
    wait(lambda:element("203.0.113.19"),"current CSV changed at the same path",7)
    frame(5,"closed")
    menu(6)
    press("Анализировать")
    wait(lambda:element("Назначений: 1 · Источников: 1"),"analysis via core",10)
    wait(lambda:element("203.0.113.19"),"analyzed destination",6)
    frame(6,"closed")
    print("PASS refreshed CSV and analysis from the same file",flush=True)
    traffic=fixture/"08_Top_Traffic.csv"
    traffic.write_text("Rank;Name;IP;MAC;Download;Upload;Total;TotalBytes;Status;Window\n"
                       "1;Test Laptop;192.0.2.5;02:00:00:00:00:05;2 KiB;1 KiB;3 KiB;3072;OK;1h\n")
    press("Обновить данные")
    menu(7)
    wait(lambda:element("Test Laptop"),"traffic row",7)
    press("Диаграмма")
    wait(lambda:element("Таблица"),"chart visible",5)
    frame(7,"closed")
    menu(9)
    wait(lambda:element("Нет проблемных роутеров в текущем отчёте"),"issues",5)
    frame(9,"closed")
    menu(10)
    wait(lambda:element("Проверить обновления"),"updates page",5)
    frame(10,"closed")
    menu(12)
    frame(12,"closed")
    menu(11)
    frame(11,"closed")
    arrow("Язык интерфейса",0x28)
    press("Применить")
    wait(lambda:find("Settings") and element("Core 2.7.3"),"live English",6)
    arrow("Display language",0x26)
    press("Apply")
    wait(lambda:find(pages[11]) and element("Ядро 2.7.3"),"live Russian",6)
    with winreg.OpenKey(winreg.HKEY_CURRENT_USER,r"Software\KingProjects12\ObserverControlCenter") as reg:
        assert winreg.QueryValueEx(reg,"Language")[0]=="russian"
    print("PASS settings, language RU to EN to RU and existing registry format",flush=True)
    press("Виджеты рабочего стола")
    wait(lambda:find(pages[8]),"editor entry from Settings",5)
    def add():
        press("Изменить раскладку")
        wait(lambda:control("Добавить виджет"),"gallery",6)
        press("Добавить виджет")
        wait(lambda:control("Роутеры",50020),"router tile",6)
    add()
    press("Отмена")
    wait(lambda:element("Размещено карточек: 0"),"discard",6)
    assert not layout.exists()
    add()
    press("Готово")
    wait(lambda:read_layout(1),"saved layout",6)
    wait(lambda:any(w.window_text()=="Observer · Роутеры" for w in ui.windows(process=pid)),"live desktop card",6)
    time.sleep(.32)
    frame(8,"closed")
    print("PASS widget gallery, editor discard, save, actual card visible",flush=True)
    # Simulate provider loss only for the idle child of this test's GUI. No global process matching.
    before=layout.read_bytes()
    reports=set(fixture.parent.iterdir())
    wmi=GetObject("winmgmts:")
    query=f"SELECT * FROM Win32_Process WHERE ParentProcessId={pid} AND Name='Observer.CoreHost.exe'"
    children=list(wmi.ExecQuery(query))
    assert len(children)==1
    child=children[0]
    child_path=Path(child.ExecutablePath)
    assert child_path.parent.name=="core" and child_path.parent.parent.name.startswith("Observer28-")
    import win32api
    import win32con
    assert int(child.ParentProcessId)==pid and child_path.name=="Observer.CoreHost.exe"
    handle=win32api.OpenProcess(win32con.PROCESS_TERMINATE,False,int(child.ProcessId))
    try:
        win32api.TerminateProcess(handle,9)
    finally:
        handle.Close()
    wait(lambda:control("Повторить подключение"),"connection loss",8)
    press("Повторить подключение")
    wait(lambda:control("Ядро 2.7.3") and element("Размещено карточек: 1"),"snapshot after provider restart",12)
    assert layout.read_bytes()==before and set(fixture.parent.iterdir())==reports
    press("Отчёты")
    wait(lambda:find(pages[1]),"reports",6)
    assert not control("Показать в папке")
    wait(lambda:element("Таблицы текущего отчёта"),"session report picker",6)
    press("Показать в Observer")
    wait(lambda:find(pages[5]) and element("203.0.113.19"),"current report in Inspector",8)
    press("Роутеры")
    wait(lambda:find(pages[0]) and element("COMPLETE   ·   1"),"router snapshot after reconnect",6)
    print("PASS all 13 sections and reconnect after provider stop, no state loss or replay",flush=True)
