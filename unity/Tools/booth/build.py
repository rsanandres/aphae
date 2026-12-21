"""Booth insert, with a hinged film viewer. Blender X right, -Y towards camera."""
from math import radians
from pathlib import Path
import json
import bpy

here = Path(__file__).resolve().parent
assets = here.parents[1] / "Assets/Resources/Props"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0


def enamel(name, rgb):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*rgb, 1)
    mat.use_nodes = True
    shader = mat.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = mat.diffuse_color
    shader.inputs["Roughness"].default_value = .37
    return mat


ink = enamel("Ink", (.013, .016, .047))
lacquer = enamel("Mulberry", (.24, .032, .073))
cherry = enamel("Cherry", (.86, .043, .061))
brass = enamel("Brass", (.96, .49, .107))
paper = enamel("Ivory stock", (.95, .81, .54))
teal = enamel("Teal", (.019, .36, .39))
mint = enamel("Sea glass", (.26, .81, .74))


def group(name, xyz, tilt=0, yaw=0):
    obj = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(obj)
    obj.location = xyz
    obj.rotation_euler = (radians(tilt), 0, radians(yaw))
    return obj


def part(name, mat, pos, size, bevel=.004, parent=None, round=False):
    if round:
        bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=.5, depth=1)
    else:
        bpy.ops.mesh.primitive_cube_add(size=1)
    obj = bpy.context.object
    obj.name = name
    obj.data.materials.append(mat)
    obj.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    obj.parent = parent
    obj.location = pos
    edge = obj.modifiers.new("Soft edge", "BEVEL")
    edge.width, edge.segments = bevel, 3
    return obj


# Inset leather writing surface, brass rail and tapered pedestal.
part("Foot", ink, (0, -.535, .02), (.65, .31, .04), .013, round=True)
part("Pedestal", lacquer, (0, -.535, .279), (.135, .135, .5), .01, round=True)
for z in (.054, .489):
    part("Ferrule", brass, (0, -.535, z), (.154, .154, .028), round=True)
for z, w, d, h, mat in ((.519, 1.48, .416, .066, lacquer), (.554, 1.49, .42, .013, brass),
                        (.577, 1.5, .43, .037, ink), (.596, 1.434, .385, .007, teal)):
    part("Writing table", mat, (0, -.535, z), (w, d, h), .023)

# A fan of index cards with punched tabs and an underlined prompt.
for i, color in enumerate((cherry, brass, paper)):
    card = group("Cue card", (-.433 + .02*i, -.491 - .024*i, .606 + .012*i), 0, 17 - i*14)
    part("Stock", color, (0, 0, 0), (.332, .208, .01), .004, card)
    part("Tab", color, (-.105, .109, 0), (.085, .03, .009), .004, card)
    if i == 2:
        for j, width in enumerate((.146, .246, .197, .221)):
            part("Cue", cherry if not j else ink, (-.124 + width/2, .058 - j*.038, .006),
                 (width, .014 if not j else .007, .002), .001, card)
        part("Rivet", brass, (.124, .063, .006), (.032, .032, .004), .001, card, True)

# Two frames with a continuous waveform, never a likeness or an invented photo.
viewer = group("Evidence", (.431, -.531, .61), 66, -12)
part("Frame rail", brass, (0, .104, 0), (.369, .222, .029), .012, viewer)
part("Film", ink, (0, .104, .017), (.355, .201, .014), .006, viewer)
for side in (-1, 1):
    part("Window", teal, (side*.083, .104, .026), (.15, .127, .006), .003, viewer)
    for j, height in enumerate((.02, .04, .081, .049, .026, .035, .062)):
        part("Sound", mint if side == 1 else paper, (side*.083 + (j-3)*.018, .104, .031),
             (.01, height, .005), .002, viewer)
    for i in range(11):
        part("Perforation", brass, ((i-5)*.03, .104 + side*.082, .026), (.016, .013, .004), .001, viewer)

bpy.ops.export_scene.gltf(filepath=str(assets/"BoothTable.glb"), export_format="GLB",
                          export_apply=True, export_animations=False)

# Preview on the approved rig, kept entirely out of the exported prop.
with bpy.data.libraries.load(str(here.parent/"velvet-cast/Pip.blend")) as (src, dst):
    dst.objects = src.objects
for obj in dst.objects:
    bpy.context.scene.collection.objects.link(obj)

# Additive local rotations at the actor's existing pivots. Map Z-up to Unity Y-up.
poses = {
    "listening": [(6, -3, 1), (3, 11, -12), (-59, 0, -9), (-30, 0, 8)],
    "startled": [(-8, 0, -2), (-6, -4, 3), (-97, 0, -34), (-107, 0, 27)],
    "scoff": [(-4, 12, -5), (-8, 16, 10), (-28, 0, -12), (-111, -12, 15)],
}
names = ("Body", "Head", "ArmLeft", "ArmRight")
data = {}
for frame, (pose, channels) in enumerate(poses.items()):
    bpy.context.scene.timeline_markers.new(pose, frame=frame*20+1)
    data[pose] = {}
    for name, (x, y, z) in zip(names, channels):
        pivot = bpy.data.objects[name]
        pivot.rotation_mode = "XZY"
        pivot.rotation_euler = tuple(map(radians, (x, -z, y)))
        pivot.keyframe_insert(data_path="rotation_euler", frame=frame*20+1)
        data[pose][name] = dict(x=x, y=y, z=z)
bpy.context.scene.frame_end = 41
bpy.context.scene.frame_set(1)
(assets/"BoothPoses.json").write_text(json.dumps(data, indent=2) + "\n")
bpy.ops.wm.save_as_mainfile(filepath=str(here/"Interview.blend"), compress=True)
