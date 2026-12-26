"""Generate the built-in model index from the two pinned Intel ZIPs, without packaging drivers."""
from pathlib import Path
import re, hashlib, zipfile, sys

root = Path(__file__).resolve().parents[1] / "src/DriverAssistant"
sources = (root / "Sources.cs").read_text(encoding="utf-8-sig")
lines = set()
for tag, path in zip(("Wifi","Wired"), sys.argv[1:], strict=True):
    expected = re.search(rf'{tag}=new\(.*"([a-f0-9]{{128}})"\);', sources)[1]
    with open(path, "rb") as stream:
        if hashlib.file_digest(stream, "sha512").hexdigest() != expected:
            raise ValueError("Unexpected Intel ZIP")
    with zipfile.ZipFile(path) as package:
        for entry in package.namelist():
            if not entry.lower().endswith(".inf"):
                continue
            raw = package.read(entry)
            text = raw.decode("utf-16" if raw.startswith(b"\xff\xfe") else "latin1")
            if not re.search(r"(?im)^\s*class\s*=\s*net\s*(?:;.*)?$",text):
                continue
            version = re.search(r"(?im)^\s*driverver\s*=.*?,\s*(\d+(?:\.\d+){1,3})",text)
            if not version:
                continue
            section = None
            for line in text.splitlines():
                line = line.split(";")[0].strip()
                if line.startswith("["):
                    section = re.search(r"(?i)\.ntamd64(?:\.10\.0(?:\.1?\.\.(\d+))?)?\]$",line)
                elif section and "=" in line and "," in line:
                    model = line.split(",")[1].strip().upper()
                    if model.startswith("PCI\\VEN_8086&DEV_"):
                        lines.add("\t".join((model,tag,section[1] or "0",version[1],entry)))
print(len(lines), "Intel model records")
(root / "Intel.tsv").write_text("\n".join(sorted(lines))+"\n",encoding="utf-8")
