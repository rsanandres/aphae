"""Bundle an MSVC host and a local DesktopBuild.BuildWindows result."""
from argparse import ArgumentParser
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED

parser = ArgumentParser(description=__doc__)
parser.add_argument("host", type=Path, help="Corner.exe from build.cmd")
parser.add_argument("player", type=Path, help="directory containing Aphae.exe")
parser.add_argument("output", type=Path, help="new zip file")
args = parser.parse_args()

files = [(args.host, Path("Corner.exe"))]
for name in ("Aphae.exe", "UnityPlayer.dll", "UnityCrashHandler64.exe",
             "Aphae_Data", "MonoBleedingEdge", "D3D12"):
    source = args.player / name
    if not source.exists():
        parser.error(f"missing {source}")
    for path in (sorted(source.rglob("*")) if source.is_dir() else [source]):
        if path.is_file() and path.name != ".DS_Store":
            files.append((path, Path("Player") / path.relative_to(args.player)))

with ZipFile(args.output, "x", ZIP_DEFLATED) as bundle:
    for source, destination in files:
        bundle.write(source, Path("Aphae Corner") / destination)
