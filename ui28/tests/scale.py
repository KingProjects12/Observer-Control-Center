"""Choose 125% with the normal Display Settings on an isolated hosted Windows 11 runner."""
import os
import time
from pywinauto import Desktop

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


choose_scale()
