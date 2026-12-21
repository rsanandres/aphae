"""Check Boo's widest gesture against the shipped booth without Blender or Unity."""
import json
import struct
from pathlib import Path

ASSETS = Path(__file__).resolve().parents[2] / "Assets"


def check(data):
    prop = next(p for p in data["props"] if p["name"] == "Booth")
    seat = next(s for s in data["stations"] if s["id"] == "confession_booth")
    with (ASSETS / "Resources" / (prop["model"] + ".glb")).open("rb") as file:
        magic, version, _, length, chunk = struct.unpack("<4sIII4s", file.read(20))
        assert (magic, version, chunk) == (b"glTF", 2, b"JSON")
        gltf = json.loads(file.read(length))

    # For this export each measured mesh is an axis-aligned scene root.
    # Fail if that changes instead of silently ignoring parent transforms.
    roots = {gltf["nodes"][i]["name"]: gltf["nodes"][i]
             for i in gltf["scenes"][gltf["scene"]]["nodes"]}

    def edge(part, axis, bound):
        node = roots["Booth " + part]
        assert not {"matrix", "rotation", "scale"}.intersection(node), part
        primitives = gltf["meshes"][node["mesh"]]["primitives"]
        limits = [gltf["accessors"][p["attributes"]["POSITION"]][bound][axis] for p in primitives]
        return node.get("translation", [0, 0, 0])[axis] + (min if bound == "min" else max)(limits)

    # Story's 180° room rotation maps glTF +X to world +X and +Z to
    # world -Z. The stage mirrors the station and prop origins in X.
    assert data["roomRotationY"] == 180
    centre = prop["x"] - seat["useWorldX"]
    scale = data["primitiveCharacterScale"]
    for side, sign in (("left", 1), ("right", -1)):
        for part in (side + " wall", "curtain " + side, "drape tie " + side):
            x = edge(part, 0, "min" if sign == 1 else "max")
            clearance = sign * (x - centre) - 0.614 * scale
            assert clearance > 0.03, f"{part} leaves {clearance:.4f} m at Boo's hand"
        inner = edge(side + " wall", 0, "min" if sign == 1 else "max")
        assert sign * (edge("curtain " + side, 0, "max" if sign == 1 else "min") - inner) >= 0
        assert edge(side + " wall", 2, "min") <= edge("back", 2, "max")
        assert edge(side + " wall", 2, "max") >= edge("curtain " + side, 2, "min")
    for axis, origin, station in [(0, "x", "useWorldX"), (2, "z", "useWorldZ")]:
        mid = (edge("bench seat", axis, "min") + edge("bench seat", axis, "max")) / 2
        assert abs(prop[origin] - seat[station] - mid) < .001
    assert abs(prop["y"] + edge("bench seat", 1, "max") - seat["useWorldY"]) < .001
    assert edge("roof", 1, "min") - edge("bench seat", 1, "max") > 1.8
    assert abs(edge("floor", 1, "min") + prop["y"]) < .001
    assert edge("curtain left", 0, "min") - edge("curtain right", 0, "max") >= 1.7
    back = prop["z"] - max(edge(name[6:], 2, "max") for name in roots
                           if name.startswith(("Booth tuft", "Booth bolster", "Booth back")))
    assert back - seat["useWorldZ"] > 0.456 * scale + 0.03, "Boo touches the backdrop"


if __name__ == "__main__":
    check(json.loads((ASSETS / "Aphae/Resources/Data/sets/story_room.json").read_text()))
