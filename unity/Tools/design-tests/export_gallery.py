"""Blender 5.3.1 background export. Pass the destination directory after --."""
import sys
from pathlib import Path

import bpy
from mathutils import Vector

SOURCE = Path(__file__).resolve().parent
OUTPUT = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
OUTPUT.mkdir(parents=True, exist_ok=True)


def waveforms(scene):
    heights = (.65, 1.7, 3.3, 1.8, 4.7, 2.8, 1.25, 2.25, .65)
    cabinets = [o for o in scene.objects if o.name.startswith("Cabinet")]
    assert len(cabinets) == 6
    for cabinet in cabinets:
        pixels = [o for o in cabinet.children if o.name.startswith("Pixel")]
        assert len(pixels) == 21
        for i, obj in enumerate(pixels):
            if i >= len(heights):
                bpy.data.objects.remove(obj, do_unlink=True)
                continue
            obj.name = "Sound wave"
            obj.location.x = (i - 4) * .137
            obj.location.z = 2.28
            obj.scale.x *= .63
            obj.scale.z *= heights[i]


def stage_cast(scene):
    for actor in list(scene.objects):
        if actor.type != "EMPTY" or actor.name.split()[0] not in {"Pip", "Mona", "Dot", "Peel", "Boo"}:
            continue
        top = max((part.matrix_world @ Vector(v)).z
                  for part in actor.children if not part.name.startswith(("Note", "Big note"))
                  for v in part.bound_box)
        anchor = bpy.data.objects.new("BubbleAnchor", None)
        scene.collection.objects.link(anchor)
        anchor.parent = actor
        anchor.location.z = top + .05

    card = bpy.data.objects["Punchline"]
    for obj in list(card.children) + [card]:
        bpy.data.objects.remove(obj, do_unlink=True)
    for globe, stem, dx in [("Globe.001", "Tube.002", -1.24), ("Globe.002", "Tube.003", .73)]:
        for name in (globe, stem):
            bpy.data.objects[name].location.x += dx


for source, asset in [("Studio", "Studio"), ("Office", "Office"), ("Pool", "Pool"),
                      ("Arcade", "Arcade"), ("styles/Night", "Velvet"), ("styles/Paper", "VelvetPaper")]:
    bpy.ops.wm.open_mainfile(filepath=str(SOURCE / (source + ".blend")))
    scene = bpy.context.scene
    if asset == "Arcade":
        waveforms(scene)
    elif asset.startswith("Velvet"):
        stage_cast(scene)
    bpy.ops.object.select_all(action="DESELECT")
    labels = [obj for obj in scene.objects if obj.type == "FONT"]
    if labels:
        for label in labels:
            label.select_set(True)
        bpy.context.view_layer.objects.active = labels[0]
        bpy.ops.object.convert(target="MESH")
    bpy.ops.export_scene.gltf(filepath=str(OUTPUT / (asset + ".glb")),
                              export_apply=True, export_lights=False, export_cameras=False)
