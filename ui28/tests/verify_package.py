"""Use the provider shipped in the Portable binary, including on test-only revisions."""
from hashlib import sha256
import os
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory
from zipfile import ZipFile

assert os.environ.get("RUNNER_ENVIRONMENT") == "github-hosted"
image = Path(sys.argv[1]).resolve()
digest = sha256(image.read_bytes()).hexdigest()
assert image.with_suffix(".exe.sha256").read_text().split() == [digest, image.name]
print(image.name, image.stat().st_size, digest, flush=True)
with TemporaryDirectory() as work:
    # The RC resource is a ZIP. Only the exact named entry goes into a private work folder.
    host = Path(work) / "Observer.CoreHost.exe"
    with ZipFile(image) as payload:
        names = payload.namelist()
        for item in ("LiquidGlassView.exe", "core/Observer.CoreHost.exe", "Qt6Quick.dll",
                     "platforms/qwindows.dll", "licenses/LGPL-3.0-only.txt", "qt.conf"):
            assert names.count(item) == 1, item
        host.write_bytes(payload.read("core/Observer.CoreHost.exe"))
    subprocess.run([sys.executable, str(Path(__file__).with_name("test_contract.py")), str(host)],
                   check=True, timeout=160)
