"""Confirm a single hash-verified test executable in the hosted runner's file dialog."""
import os
import sys
from pathlib import Path
from pywinauto import Desktop

assert os.environ.get("RUNNER_ENVIRONMENT") == "github-hosted"
exe = Path(sys.argv[1]).resolve()
assert exe.name == "Observer.ControlCenter.exe"
assert exe.parent.parent == Path(os.environ["RUNNER_TEMP"]).resolve()
assert exe.parent.name.startswith("ObserverUpgrade-")
ui = Desktop(backend="uia")
dialog = ui.window(handle=int(sys.argv[2]))
assert dialog.window_text() == "Open File - Security Warning"
names = [item.window_text() for item in dialog.descendants()]
# Windows may elide the start of the path. Match the unique folder suffix as well.
assert any(name.lower().endswith(str(exe)[-30:].lower()) for name in names), names
button = dialog.child_window(title="Run", control_type="Button").wrapper_object()
dialog.set_focus()
center = button.rectangle().mid_point()
assert ui.from_point(center.x, center.y).element_info == button.element_info
button.click_input()
print("Confirmed Run for the verified Portable in the Windows file warning", flush=True)
