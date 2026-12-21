"""Verify the actual export and station data without an Editor or Blender."""
import json
import math
import struct
from pathlib import Path

assets = Path(__file__).resolve().parents[2] / "Assets"
room = json.loads((assets / "Aphae/Resources/Data/sets/velvet.json").read_text())
[prop] = room["props"]
assert room["roomRotationY"] == 180 and not any(prop.get(axis) for axis in "xyz")
stations = {s["id"]: s for s in room["stations"]}

with (assets / "Resources" / (prop["model"] + ".glb")).open("rb") as stream:
    magic, version, _, length, chunk = struct.unpack("<4sIII4s", stream.read(20))
    assert (magic, version, chunk) == (b"glTF", 2, b"JSON")
    gltf = json.loads(stream.read(length))

boxes = {}
for index in gltf["scenes"][gltf["scene"]]["nodes"]:
    node = gltf["nodes"][index]
    assert not {"matrix", "scale", "rotation", "children"}.intersection(node), node["name"]
    [primitive] = gltf["meshes"][node["mesh"]]["primitives"]
    positions = gltf["accessors"][primitive["attributes"]["POSITION"]]
    offset = node.get("translation", [0, 0, 0])
    boxes[node["name"]] = [tuple(a + b for a, b in zip(offset, positions[k])) for k in ("min", "max")]


def centre(name, axis):
    lo, hi = boxes[name]
    return (lo[axis] + hi[axis]) / 2


# The two horizontal station axes are reversed from the GLB.
seat = stations["confession_booth"]
x = -seat["useWorldX"] - seat["seatOffsetX"]
z = -seat["useWorldZ"] - seat["seatOffsetZ"]
scale = room["primitiveCharacterScale"]
assert abs(centre("Booth stool seat", 0) - x) < .001
assert abs(centre("Booth stool seat", 2) - z) < .001
assert abs(boxes["Booth stool seat"][1][1] - seat["useWorldY"]) < .001
assert z - boxes["Booth back"][1][2] > .456 * scale + .03
sides = [n for n in boxes if n.startswith(("Booth curtain", "Booth drape"))]
assert len(sides) == 6
for name in sides:
    assert min(abs(point[0] - x) for point in boxes[name]) > .614 * scale + .025, name

for station, mic in [("harmony", "Harmony"), ("microphone", "Microphone")]:
    target = stations[station]
    base = mic + " base"
    assert abs(boxes[base][0][1] - target["useWorldY"]) < .001
    # Radius and centre of the circular platform in both gallery studies.
    assert math.hypot(centre(base, 0) + 5.85, centre(base, 2) + 2.43) + .26 < 2.875
    for axis in (0, 2):
        assert abs(centre(mic + " stand", axis) - centre(base, axis)) < .001
    assert .5 < math.hypot(centre(base, 0) + target["useWorldX"], centre(base, 2) + target["useWorldZ"]) < .8
for coord in ("approachCol", "approachRow"):
    assert stations["harmony"][coord] == stations["piano"][coord]

for part, count, height in [("Lamp base", 3, 1.435), ("Coaster", 10, 1.435), ("Shaker", 5, 1.92)]:
    pieces = [bounds for name, bounds in boxes.items() if name.startswith(part)]
    assert len(pieces) == count
    assert abs(min(low[1] for low, high in pieces) - height) < .001
