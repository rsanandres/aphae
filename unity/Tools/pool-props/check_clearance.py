"""Check the playable Pool's exported changing cabin in CI, without Unity or Blender."""
import json
import struct
from pathlib import Path

ASSETS = Path(__file__).resolve().parents[2] / "Assets"


def read_model(prop):
    with (ASSETS / "Resources" / (prop["model"] + ".glb")).open("rb") as model:
        magic, version, _, size, kind = struct.unpack("<4sIII4s", model.read(20))
        assert (magic, version, kind) == (b"glTF", 2, b"JSON")
        return json.loads(model.read(size))


def check(pool, cabin):
    prop = next(p for p in pool["props"] if p["name"] == "Changing cabin")
    seat = next(s for s in pool["stations"] if s["id"] == "confession_booth")
    # The stage mirrors the sim in X. At room yaw 180, exported +Z faces the door.
    assert pool["roomRotationY"] == 180
    x = prop["x"] - seat["useWorldX"]
    z = prop["z"] - seat["useWorldZ"]
    scale = pool["primitiveCharacterScale"]
    roots = {cabin["nodes"][i]["name"]: cabin["nodes"][i]
             for i in cabin["scenes"][cabin["scene"]]["nodes"]}

    def span(name, axis):
        # Only measure unrotated scene roots. Fail on a changed export hierarchy.
        node = roots["Cabin " + name]
        assert not {"rotation", "scale", "matrix"}.intersection(node), name
        offset = node.get("translation", [0, 0, 0])[axis]
        vertices = [cabin["accessors"][p["attributes"]["POSITION"]]
                    for p in cabin["meshes"][node["mesh"]]["primitives"]]
        return (offset + min(a["min"][axis] for a in vertices),
                offset + max(a["max"][axis] for a in vertices))

    def meet(one, two):
        for axis in range(3):
            lo, hi = span(one, axis)
            start, end = span(two, axis)
            assert lo <= end and hi >= start, f"gap between {one} and {two}"

    for axis, centre in ((0, x), (2, z)):
        low, high = span("bench seat", axis)
        assert abs((low + high) / 2 - centre) < .001, "bench off station"
    top = prop["y"] + span("bench seat", 1)[1]
    assert abs(seat["useWorldY"] - top - .06) < .001, "bench height"
    assert z - span("back", 2)[1] > .456 * scale + .03, "Boo touches the back"

    edges = []
    for side, sign in (("left", -1), ("right", 1)):
        wall, fabric, tie = side + " wall", f"curtain {side} fabric", f"curtain {side} tie"
        meet(wall, "back")
        meet(wall, fabric)
        meet(fabric, tie)
        inner = min(sign * (end - x) for part in (wall, fabric, tie) for end in span(part, 0))
        assert inner > .614 * scale + .03, f"Boo's hand too close on the {side}"
        edges.append(inner)
    assert sum(edges) >= 1.70, "narrow cabin opening"


if __name__ == "__main__":
    data = json.loads((ASSETS / "Aphae/Resources/Data/sets/pool.json").read_text())
    check(data, read_model(next(p for p in data["props"] if p["name"] == "Changing cabin")))
