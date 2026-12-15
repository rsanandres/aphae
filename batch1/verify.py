"""Check shipping files independently of Blender, including stored glTF defaults."""

import csv, json, struct
from pathlib import Path
from PIL import Image


def check_transform(node, scale):
    # glTF matrices are column-major. Inactive faces have zero linear scale,
    # but still need a zero translation and homogeneous bottom-right 1.
    def close(values, expected):
        return len(values) == len(expected) and all(
            abs(a - b) <= 1e-6 for a, b in zip(values, expected)
        )

    if "matrix" in node:
        assert not {"rotation", "translation", "scale"}.intersection(node), (
            "mixed matrix and TRS"
        )
        matrix = [0] * 16
        matrix[0] = matrix[5] = matrix[10] = scale
        matrix[15] = 1
        assert close(node["matrix"], matrix), f"matrix {node['matrix']}"
        return
    rotation = node.get("rotation", [0, 0, 0, 1])
    # A quaternion and its negation represent the same rotation.
    assert any(close(rotation, [0, 0, 0, w]) for w in (-1, 1)), f"rotation {rotation}"
    assert close(node.get("translation", [0] * 3), [0] * 3), (
        f"translation {node.get('translation')}"
    )
    assert close(node.get("scale", [1] * 3), [scale] * 3), f"scale {node.get('scale')}"


errors = []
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
    expected = {row["asset"]: 1}
    if i < 9:
        expected = {
            key: int(key in ("Body", "Happy"))
            for key in "Body Happy Angry Sad Shocked Smug InLove".split()
        }
    assert sorted(n["name"] for n in doc["nodes"]) == sorted(expected), row["asset"]
    for node in doc["nodes"]:
        try:
            check_transform(node, expected[node["name"]])
        except AssertionError as exc:
            errors.append(f"{row['asset']}/{node['name']}: {exc}")
assert not errors, "\n" + "\n".join(errors)
images = list(Path(".").glob("*.jpg"))
assert len(images) == 28
for f in images:
    with Image.open(f) as im:
        if f.stem not in "Pixel Looks Cast Props Sampler After".split():
            assert im.size == (1280, 720)
        im.verify()
print(len(files), "files, largest", max(f.stat().st_size for f in files), "bytes")
