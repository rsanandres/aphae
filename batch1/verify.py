"""Check shipping files independently of Blender, including stored glTF defaults."""

import csv, json, struct
from pathlib import Path
from PIL import Image

files = [f for f in Path(".").iterdir() if f.is_file()]
assert all(f.stat().st_size < 10_000_000 for f in files)
rows = list(csv.DictReader(open("inventory.csv")))
assert len(rows) == 34 == len(list(Path(".").glob("*.glb")))
for i, row in enumerate(rows):
    data = Path(row["asset"] + ".glb").read_bytes()
    assert data[:4] == b"glTF" and len(data) == int(row["bytes"])
    doc = json.loads(data[20 : 20 + struct.unpack_from("<I", data, 12)[0]])
    counts = [
        doc["accessors"][p["indices"]]["count"]
        for m in doc["meshes"]
        for p in m["primitives"]
    ]
    assert sum(counts) == 3 * int(row["triangles"])
    nodes = {n["name"]: n.get("scale", [1] * 3) for n in doc["nodes"]}
    if i < 9:
        assert nodes == {
            key: [int(key in ("Body", "Happy"))] * 3
            for key in "Body Happy Angry Sad Shocked Smug InLove".split()
        }
    else:
        assert nodes == {row["asset"]: [1] * 3}
images = list(Path(".").glob("*.jpg"))
assert len(images) == 28
for f in images:
    with Image.open(f) as im:
        if f.stem not in "Pixel Looks Cast Props Sampler After".split():
            assert im.size == (1280, 720)
        im.verify()
print(len(files), "files, largest", max(f.stat().st_size for f in files), "bytes")
