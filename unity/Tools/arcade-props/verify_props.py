"""Reimport the shipped models, check their bounds and render Arcade at its configured camera."""
import json
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_props import PREVIEWS, RESOURCES, axis_span, fresh, game_position, hide, shoot, size_of


def load(path, offset):
    bpy.ops.import_scene.gltf(filepath=str(path))
    objects = list(bpy.context.selected_objects)
    for obj in objects:
        if obj.parent is None:
            obj.location += Vector(offset)
    bpy.context.view_layer.update()
    return objects


def check():
    scene = fresh()
    data = json.loads((RESOURCES.parent / "Aphae/Resources/Data/sets/arcade.json").read_text())
    assert data["roomRotationY"] == 180
    room = load(RESOURCES / (data["visualAsset"] + ".glb"), (0, 0, 0))
    for root in room:
        if root.name in data["hiddenPreviewGroups"]:
            hide([root, *root.children_recursive], True)
        for move in data["movedGroups"]:
            if root.name == move["name"]:
                root.location += Vector((-move["x"], move["z"], move["y"]))

    for prop in data["props"]:
        # Sim X is mirrored by PlayableSetStage.Present. Blender Y is depth.
        origin = (-prop["x"], prop["z"], prop["y"])
        objects = load(RESOURCES / (prop["model"] + ".glb"), origin)
        meshes = {o.name: o for o in objects if o.type == "MESH"}
        assert all(o.type not in {"LIGHT", "CAMERA"} for o in objects)
        assert all(o.active_material for o in meshes.values())
        span, lo, hi = size_of(meshes.values())
        print(prop["model"], span, lo, hi, len(meshes), "meshes")
        if prop["name"] == "Photo booth":
            assert (span - Vector((2.04, 1.48, 2.95))).length < 0.001
            seat = meshes["Photo booth stool seat"]
            station = next(s for s in data["stations"] if s["id"] == "confession_booth")
            assert abs(seat.location.x + station["useWorldX"]) < 0.001
            assert abs(seat.location.y - station["useWorldZ"]) < 0.001
            assert abs(axis_span(seat, 2)[1] + 0.06 - station["useWorldY"]) < 0.001
            scale = data["primitiveCharacterScale"]
            for side in ("left", "right"):
                curtain = meshes["Photo booth curtain " + side]
                wall = meshes["Photo booth " + side + " wall"]
                assert axis_span(curtain, 1)[1] < axis_span(wall, 1)[0]
                assert abs(axis_span(curtain, 2)[0]) < 0.001
                assert min(abs(x - origin[0]) for x in axis_span(curtain, 0)) > 0.614 * scale + 0.03
            assert axis_span(meshes["Photo booth star print"], 1)[0] - seat.location.y > 0.456 * scale + 0.03
        else:
            assert (span - Vector((1.60, 1.075, 2.30))).length < 0.001
            pane = meshes["Snack pane"]
            assert pane.active_material.diffuse_color[3] < 0.08
            # The pane must extend under each rail, and the frame and
            # solid lower panel must both reach the cabinet side walls.
            for side, sign in (("left", 1), ("right", -1)):
                rail = meshes["Snack frame " + side]
                wall = meshes["Snack side " + side]
                inside = min(sign * x for x in axis_span(rail, 0))
                assert max(sign * x for x in axis_span(pane, 0)) > inside
                edge = min(sign * x for x in axis_span(wall, 0))
                for part in (rail, meshes["Snack lower panel"]):
                    assert max(sign * x for x in axis_span(part, 0)) > edge
                    assert axis_span(part, 1)[1] > axis_span(wall, 1)[0]
            assert axis_span(pane, 2)[0] < axis_span(meshes["Snack frame lower"], 2)[1]
            assert axis_span(pane, 2)[1] > axis_span(meshes["Snack frame top"], 2)[0]
            foods = [o for n, o in meshes.items() if n.startswith(("Bag ", "Cookie ", "Bar ", "Bottle ", "Can "))]
            assert len(foods) == 29
            assert all(axis_span(o, 1)[0] > pane.location.y for o in foods)

    key = bpy.data.lights.new("Preview key", "SUN")
    key.energy = 3
    light = bpy.data.objects.new("Preview key", key)
    light.rotation_euler = (0.84, 0.56, 0)
    scene.collection.objects.link(light)
    camera = data["camera"]
    assert camera["defaultYaw"] == 0 and camera["defaultPitch"] == 42
    target = (camera["focusX"], camera["focusZ"], camera["focusY"])
    shoot(scene, PREVIEWS / "arcade.png", game_position(target, camera["defaultDistance"]), target, camera["fieldOfView"])


if __name__ == "__main__":
    check()
