"""From the checkout run blender -b --factory-startup --python-exit-code 1 -P unity/Tools/story-props/build.py"""
from pathlib import Path
from math import sin, pi
import bpy

root = Path(__file__).resolve().parent
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0


def paint(name, colour, glow=False):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*colour, 1)
    m.use_nodes = True
    bs = m.node_tree.nodes.get("Principled BSDF")
    bs.inputs["Base Color"].default_value = m.diffuse_color
    if glow:
        bs.inputs["Emission Color"].default_value = m.diffuse_color
        bs.inputs["Emission Strength"].default_value = 1.0
    return m


wood = paint("Black cherry", (.105, .025, .047))
ink = paint("Ink", (.019, .013, .041))
brass = paint("Warm brass", (.84, .41, .093))
velvet = paint("Peony", (.57, .024, .083))
plum = paint("Damson", (.21, .022, .075))
linen = paint("Milk", (.95, .77, .5))
lamp = paint("On air", (1, .12, .045), True)
jade = paint("Jade", (.023, .36, .32))


def finish(name, mat, bevel=0):
    ob = bpy.context.object
    ob.name = prefix + name
    ob.data.materials.append(mat)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    if bevel:
        b = ob.modifiers.new("Rolled edge", "BEVEL")
        b.width, b.segments = bevel, 4


def panel(name, mat, xyz, size, radius=.02):
    bpy.ops.mesh.primitive_cube_add(size=1, location=xyz)
    bpy.context.object.dimensions = size
    finish(name, mat, radius)


def disc(name, mat, xyz, radius, depth, front=False):
    bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=radius, depth=depth, location=xyz,
                                       rotation=(pi/2 if front else 0, 0, 0))
    finish(name, mat, min(.018, depth/4))


def export(name):
    bpy.ops.object.select_all(action="DESELECT")
    for ob in bpy.context.scene.objects:
        ob.select_set(ob.name.startswith(prefix))
    target = root.parents[1] / "Assets/Resources/Props" / (name + ".glb")
    bpy.ops.export_scene.gltf(filepath=str(target), use_selection=True, export_apply=True,
                              export_format="GLB", export_animations=False)


prefix = "Booth "
panel("floor", wood, (0, 0, .06), (2.18, 1.65, .12))
panel("threshold", brass, (0, -.825, .07), (2.13, .02, .025))
panel("back", wood, (0, .78, 1.42), (2.16, .08, 2.66))
# Channel upholstery with a brass button along the high seam.
for i in range(-5, 6):
    x = i * .18
    panel("bolster", plum, (x, .694, 1.42), (.18, .106, 2.59), .049)
    disc("tuft", brass, (x, .64, 2.35), .024, .025, True)
for side, sign in (("left", 1), ("right", -1)):
    panel(side+" wall", wood, (sign*1.04, .05, 1.41), (.08, 1.54, 2.66))
    panel(side+" inlay", plum, (sign*1.082, .09, 1.43), (.026, 1.29, 2.40))
    for y in (-.58, .76):
        panel("piping", brass, (sign*1.086, y, 1.43), (.02, .026, 2.49))
    # Drawn velvet gathers at a narrow waist, then fans out at the hem.
    verts, faces = [], []
    for row in range(33):
        z = .12 + 2.62*row/32
        width = .09 + .095 * min(1, abs(z-1.09))**.65
        for col in range(25):
            u = col/24
            verts.append((sign*(1.125-width*u), -.71+.048*sin(u*6*pi), z))
            k = len(verts)-1
            if row and col:
                faces.append((k-26,k-25,k,k-1))
    mesh = bpy.data.meshes.new("Pleats")
    mesh.from_pydata(verts, [], faces)
    cloth = bpy.data.objects.new(prefix+"curtain "+side, mesh)
    bpy.context.collection.objects.link(cloth)
    cloth.data.materials.append(velvet)
    cloth.modifiers.new("Lining","SOLIDIFY").thickness = .009
    panel("drape tie "+side, brass, (sign*1.07, -.706, 1.09), (.147, .151, .084))
    disc("stud", linen, (sign*1.07, -.791, 1.09), .026, .02, True)
panel("roof", wood, (0, 0, 2.81), (2.3, 1.76, .2), .058)
panel("cornice", brass, (0, 0, 2.78), (2.312, 1.772, .037))
panel("marquee", ink, (0, -.88, 2.82), (1.03, .075, .23), .035)
for i, h in enumerate([.04,.09,.15,.06,.11]):
    for s in (-1,1):
        panel("wave", brass, (s*(.42-.054*i), -.924, 2.82), (.03,.016,h))
disc("record rim", brass, (0,-.919,2.82), .106,.03,True)
disc("record", lamp, (0,-.95,2.82), .077,.047,True)
disc("bench base", ink, (0,-.18,.15), .34,.06)
disc("bench post", brass, (0,-.18,.41), .087,.49)
disc("welt", brass, (0,-.18,.643), .406,.055)
disc("bench seat", velvet, (0,-.18,.74), .42,.16)
export("StoryBooth")

prefix = "Latte "
disc("cup", linen, (0,0,0), .094,.23)
disc("sleeve", jade, (0,0,0), .099,.135)
disc("lid", ink, (0,0,.122), .104,.035)
disc("crest", brass, (0,-.099,0), .042,.011,True)
export("StoryLatte")
for obj in bpy.context.selected_objects:
    obj.location.x += 1.6
    obj.location.z += .12
# Local +Y after export. Only the shaft changes length at runtime.
prefix = "Picker "
disc("grip", jade, (0,0,0), .05,.33)
disc("heel", brass, (0,0,-.17), .056,.041)
disc("shaft", brass, (0,0,.5), .023,1)
disc("pad", velvet, (0,0,.985), .083,.03)
disc("collar", ink, (0,0,.945), .046,.06)
export("CardPicker")
for obj in bpy.context.selected_objects:
    obj.location.x += 1.9
    obj.location.z += .2
bpy.ops.wm.save_as_mainfile(filepath=str(root / "StoryProps.blend"), compress=True)
