"""Run blender -b -P unity/Tools/board_photos.py. Photograph the five approved actors."""
from pathlib import Path
import bpy
from mathutils import Vector

tools = Path(__file__).resolve().parent
for name, yaw in [('Boo', .23), ('Dot', -.28), ('Pip', .17), ('Mona', -.18), ('Peel', .12)]:
    bpy.ops.wm.open_mainfile(filepath=str(tools / 'velvet-cast' / (name+'.blend')))
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 12
    scene.cycles.use_denoising = True
    scene.render.resolution_x = scene.render.resolution_y = 320
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA'
    scene.view_settings.view_transform = 'Standard'
    scene.world = bpy.data.worlds.new('Bounce')
    scene.world.color = (.46, .5, .59)
    verts = [obj.matrix_world @ v.co for obj in scene.objects if obj.type == 'MESH' for v in obj.data.vertices]
    top = max(v.z for v in verts)
    target = Vector((0, 0, top*.586))
    bpy.ops.object.camera_add(location=target + Vector((yaw*4,-4,.47)))
    cam = scene.camera = bpy.context.object
    cam.rotation_euler = (target-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = max(top*.98, max(v.x for v in verts)-min(v.x for v in verts)+.04)
    for pos, power in [((-2,-3,4),215),((2,1,3),260)]:
        bpy.ops.object.light_add(type='AREA', location=pos)
        lamp = bpy.context.object
        lamp.rotation_euler = (target-lamp.location).to_track_quat('-Z','Y').to_euler()
        lamp.data.energy = power
        lamp.data.size = 3
    scene.render.filepath = str(tools.parent / 'Assets/Aphae/Resources/Board' / (name+'.png'))
    bpy.ops.render.render(write_still=True)
