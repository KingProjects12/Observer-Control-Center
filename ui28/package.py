"""Build the x64 standalone launcher from the deployed Qt runtime (MSVC shell)."""
import hashlib
import os
from pathlib import Path
import shutil
import subprocess
import sys
from zipfile import ZipFile, ZIP_DEFLATED

src = Path(__file__).resolve().parent
stage, output = [Path(p).resolve() for p in sys.argv[1:]]
output.mkdir(parents=True, exist_ok=True)
crt = Path(os.environ["VCToolsRedistDir"]) / "x64"
runtime = next(p for p in crt.glob("Microsoft.VC*.CRT") if p.is_dir())
translations = Path(shutil.which("qmake")).parent.parent / "translations"
if (translations/"qtbase_ru.qm").is_file():
    (stage/"translations").mkdir(exist_ok=True)
    shutil.copy2(translations/"qtbase_ru.qm",stage/"translations")
for dll in runtime.glob("*.dll"):
    shutil.copy2(dll, stage / dll.name)
(stage / "qt.conf").write_text("[Paths]\nPrefix=.\nPlugins=.\nQmlImports=qml\n", encoding="utf-8")
shutil.copy2(src / "README.md", stage / "Distribution-notices.md")
zip_path = output / "runtime.zip"
with ZipFile(zip_path, "w", ZIP_DEFLATED, compresslevel=6) as archive:
    for p in sorted(stage.rglob("*")):
        if p.is_file():
            archive.write(p, p.relative_to(stage).as_posix())
(output / "payload.rc").write_text('101 RCDATA "runtime.zip"\n', encoding="ascii")
subprocess.run(["rc", "/nologo", "payload.rc"], cwd=output, check=True)
exe = output / "Observer28.exe"
subprocess.run(["cl", "/nologo", "/std:c++17", "/EHsc", "/O2", "/MT", "/utf-8",
                str(src / "launcher.cpp"), "payload.res", "ole32.lib", "user32.lib",
                "/Fe:Observer28.exe", "/link", "/SUBSYSTEM:WINDOWS", "/MACHINE:X64"], cwd=output, check=True)
digest = hashlib.sha256(exe.read_bytes()).hexdigest()
(output / "Observer28.exe.sha256").write_text(digest+"  "+exe.name+"\n", encoding="ascii")
print(exe.name, exe.stat().st_size, digest)
