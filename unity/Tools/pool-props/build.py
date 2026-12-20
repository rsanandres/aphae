"""Blender 5.3. Run blender -b --factory-startup --python-exit-code 1 -P unity/Tools/pool-props/build.py
Metres. Front is -Y. The cabin origin is on the deck, the bottles sit on the counter.
"""
from math import cos, sin, pi
from pathlib import Path
import bpy

root = Path(__file__).resolve().parent
out = root.parents[1] / "Assets/Resources/Props"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0


def paint(name, color, shine=.55):
    material = bpy.data.materials.new(name)
    material.diffuse_color = (*color, 1)
    material.roughness = shine
    material.use_nodes = True
    bsdf = material.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Roughness"].default_value = shine
    return material


cream = paint("Cotton", (.99, .87, .72))
white = paint("Shell", (1, .97, .91))
aqua = paint("Lagoon", (.09, .65, .67))
teal = paint("Deep end", (.025, .24, .29))
wood = paint("Oiled teak", (.52, .20, .105))
honey = paint("Honey", (.87, .43, .19))
coral = paint("Guava", (.98, .22, .20))
rose = paint("Melon", (1, .42, .35))
gold = paint("Brass", (1, .59, .12), .28)
blue = paint("Blue soda", (.015, .37, .48), .2)
orange = paint("Citrus", (.98, .24, .035), .23)


def finish(name, material, bevel=0):
    ob = bpy.context.object
    ob.name = name
    ob.data.materials.append(material)
    if bevel:
        edge = ob.modifiers.new("Piping", "BEVEL")
        edge.width = bevel
        edge.segments = 4
        ob.modifiers.new("Soft edges", "WEIGHTED_NORMAL")
    return ob


def panel(name, xyz, size, mat, bevel=.012):
    bpy.ops.mesh.primitive_cube_add(size=1, location=xyz)
    bpy.context.object.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(name, mat, bevel)


def disk(name, xyz, radius, height, mat, bevel=.008, front=False):
    bpy.ops.mesh.primitive_cylinder_add(vertices=40, radius=radius, depth=height, location=xyz)
    ob = finish(name, mat, bevel)
    if front:
        ob.rotation_euler.x = pi/2
    return ob


def mesh(name, vertices, faces, mat):
    data = bpy.data.meshes.new(name)
    data.from_pydata(vertices, [], faces)
    ob = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    finish(name, mat)
    for face in data.polygons:
        face.use_smooth = True
    return ob


def export(name, x):
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.gltf(filepath=str(out / (name + ".glb")), use_selection=True,
                             export_apply=True, export_texcoords=False, export_cameras=False, export_lights=False)
    # Keep all three editable props in one scene, separated for inspection.
    for ob in list(bpy.context.scene.objects):
        ob.location.x += x
        ob.hide_set(True)


def curtain(side, label):
    # A gathered, corrugated panel. Keep even the wide hem outside Boo's reach.
    points, faces = [], []
    for k in range(25):
        t = k/24
        width = .128 - .056 * sin(pi*t)**2
        for j in range(33):
            u = j/32
            points.append((side*(1.066 - width*u), -.729 + .045*cos(6*pi*u),
                           .14 + t*2.43 + .018*cos(6*pi*u)*(1-t)))
            i = len(points)-1
            if j and k:
                faces.append((i-34, i-33, i, i-1))
    cloth = mesh("Cabin curtain " + label + " fabric", points, faces, coral)
    cloth.modifiers.new("Woven", "SOLIDIFY").thickness = .009
    panel("Cabin curtain " + label + " tie", (side*1.03, -.735, 1.35), (.116, .108, .09), gold, .028)


def cabin():
    panel("Cabin floor", (0, 0, .06), (2.16, 1.64, .12), wood, .025)
    panel("Cabin back", (0, .78, 1.385), (2.16, .08, 2.55), cream)
    for i in range(11):
        panel("Matchboard", ((i-5)*.18, .736, 1.37), (.176, .022, 2.51), white, .008)
    for side, label in [(-1, "left"), (1, "right")]:
        panel("Cabin " + label + " wall", (side*1.04, .065, 1.385), (.08, 1.51, 2.55), cream)
        for i in range(8):
            panel("Plank", (side*1.079, -.59+i*.181, 1.37), (.026, .175, 2.48), aqua)
        for y in (-.672, .742):
            panel("Stile", (side*1.055, y, 1.37), (.121, .111, 2.54), teal)
        curtain(side, label)
    panel("Cabin roof", (0, 0, 2.73), (2.3, 1.8, .14), teal, .032)
    panel("Canopy rail", (0, -.76, 2.594), (2.18, .072, .088), honey)
    # Rounded scallops along the leading edge of the candy-stripe sunshade.
    for j in range(9):
        x = (j-4)*.26
        mat = coral if j % 2 == 0 else white
        panel("Canvas", (x, -.04, 2.809), (.26, 1.92, .083), mat, .019)
        panel("Valance", (x, -.967, 2.73), (.26, .066, .19), mat)
        disk("Scallop", (x, -.966, 2.638), .13, .065, mat, .01, True)
    panel("Cabin bench seat", (0, -.18, .68), (1.43, .65, .16), rose, .075)
    panel("Bench frame", (0, -.18, .57), (1.39, .6, .10), honey, .025)
    for x in (-.55, .55):
        panel("Bench leg", (x, -.18, .325), (.105, .49, .41), wood)
    panel("Peg board", (0, .69, 1.94), (1.81, .06, .14), aqua, .027)
    for x in (-.76, -.46, .46, .76):
        disk("Hook", (x, .64, 1.94), .046, .115, gold, .012, True)
    # Life ring above the bench.
    bpy.ops.mesh.primitive_torus_add(major_radius=.219, minor_radius=.068,
                                    location=(0, .59, 2.19), rotation=(pi/2, 0, 0),
                                    major_segments=48, minor_segments=12)
    ring = finish("Life ring", white)
    ring.data.materials.append(coral)
    for face in ring.data.polygons:
        face.material_index = int((face.index // 12 + 2) % 12 < 4)
        face.use_smooth = True


def bottle(name, profile, mat, accent, height, radius):
    vertices = [(r*cos(i*pi/24), r*sin(i*pi/24), h) for r, h in profile for i in range(48)]
    faces = []
    for j in range(len(profile)-1):
        for i in range(48):
            a, b = j*48+i, j*48+(i+1)%48
            faces.append((a, b, b+48, a+48))
    faces.extend([tuple(reversed(range(48))), tuple(range(len(vertices)-48, len(vertices)))])
    mesh(name, vertices, faces, mat)
    disk("Porcelain label", (0, 0, .21), radius+.002, .17, cream, .006)
    disk("Fruit", (0, -radius, .21), .057, .018, accent, .007, True)
    panel("Leaf", (.028, -radius-.006, .266), (.062, .012, .024), teal, .006).rotation_euler.y = -.5
    disk("Collar", (0, 0, height-.07), profile[-1][0]+.006, .031, cream, .003)
    disk("Cap", (0, 0, height-.026), profile[-1][0]+.012, .052, accent)


cabin()
export("ChangingCabin", 0)
bottle("Lagoon fizz", [(.108, 0), (.124, .014), (.128, .038), (.128, .34), (.12, .39),
       (.068, .47), (.056, .51), (.056, .72)], blue, gold, .75, .128)
export("LagoonFizz", 1.6)
bottle("Blood orange", [(.12, 0), (.151, .022), (.16, .08), (.16, .302), (.154, .332),
       (.127, .362), (.074, .387), (.074, .47)], orange, aqua, .5, .16)
export("BloodOrange", 2.04)
for obj in bpy.context.scene.objects:
    obj.hide_set(False)
bpy.ops.wm.save_as_mainfile(filepath=str(root / "PoolProps.blend"), compress=True)
