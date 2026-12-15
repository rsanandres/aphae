import bpy as b
from pathlib import Path

root = Path(__file__).resolve().parent
b.ops.wm.open_mainfile(filepath=str(root.parent / "design-tests/styles/Night.blend"))
s = b.context.scene
for o in list(s.objects)[459:552]:
    o.hide_render = True
s.camera.data.ortho_scale = 13
s.render.resolution_x, s.render.resolution_y, s.render.resolution_percentage = (
    1600,
    900,
    100,
)
s.cycles.samples = 12
s.cycles.use_denoising = True
s.render.image_settings.file_format = "PNG"
s.render.filepath = str(root / "proof/room.png")
b.ops.render.render(write_still=True)
