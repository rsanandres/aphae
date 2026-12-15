"""Run from Blender in background mode to export all five sets."""
from pathlib import Path

import bpy

directory = Path(__file__).resolve().parent
for name in ("Studio", "Office", "Velvet", "Arcade", "Pool"):
    bpy.ops.wm.open_mainfile(filepath=str(directory / f"{name}.blend"))
    bpy.ops.object.select_all(action="DESELECT")
    labels = [obj for obj in bpy.context.scene.objects if obj.type == "FONT"]
    if labels:
        for label in labels:
            label.select_set(True)
        bpy.context.view_layer.objects.active = labels[0]
        bpy.ops.object.convert(target="MESH")
    bpy.ops.export_scene.gltf(
        filepath=str(directory / f"{name}.glb"),
        export_apply=True,
        export_cameras=False,
        export_lights=False,
    )
