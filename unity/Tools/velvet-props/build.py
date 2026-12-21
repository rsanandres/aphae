"""Blender 5.3. Coordinates are camera right, upstage, height in metres."""
from pathlib import Path
from math import pi, cos, sin
import bpy

root = Path(__file__).resolve().parent
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0


def paint(name, rgb, glow=False):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*rgb, 1)
    mat.use_nodes = True
    shader = mat.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = mat.diffuse_color
    if glow:
        shader.inputs["Emission Color"].default_value = mat.diffuse_color
        shader.inputs["Emission Strength"].default_value = 1.25
    return mat


gold = paint("Champagne", (.98, .54, .14))
ink = paint("Midnight", (.022, .013, .043))
wood = paint("Rosewood", (.22, .039, .061))
rose = paint("Carmine", (.68, .026, .083))
wine = paint("Burgundy", (.31, .013, .049))
jade = paint("Peacock", (.013, .31, .32))
ice = paint("Opal", (.68, .88, .94))
lamp = paint("Honey", (1, .51, .12), True)
berry = paint("Cherry", (.97, .06, .068), True)


def finish(name, mat, edge=0):
    ob = bpy.context.object
    ob.name = name
    ob.data.materials.append(mat)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    if edge:
        b = ob.modifiers.new("Rolled edges", "BEVEL")
        b.width, b.segments = edge, 3
    return ob


def slab(name, mat, xyz, size, edge=.02):
    bpy.ops.mesh.primitive_cube_add(location=xyz)
    bpy.context.object.dimensions = size
    return finish(name, mat, edge)


def lathe(name, mat, xyz, bottom, height, top=None, n=32):
    bpy.ops.mesh.primitive_cone_add(vertices=n, radius1=bottom, radius2=bottom if top is None else top,
                                   depth=height, location=xyz)
    return finish(name, mat, min(.014, height/5))


def oval(name, mat, xyz, radius, h=None):
    bpy.ops.mesh.primitive_uv_sphere_add(location=xyz, segments=20, ring_count=12)
    bpy.context.object.scale = (radius, radius, h or radius)
    return finish(name, mat)


# A fan of brass light sockets on the carpeted step.
for z, width, depth, height, mat in [(.09, 1.82, 1.02, .18, wood), (.178, 1.85, 1.04, .04, gold),
                                    (.208, 1.79, 1.01, .024, rose)]:
    slab("Stage step", mat, (-5.85, -.61, z), (width, depth, height), .065)
for i in range(-3, 4):
    oval("Footlight", lamp, (-5.85 + i*.242, -1.121, .096), .045)
slab("Piano plinth", ink, (-6.4, 2.28, .59), (.98, .32, .30), .06)
slab("Piano footrest", wood, (-6.4, 2.28, .89), (1.2, .38, .34), .065)
for i in (-1, 0, 1):
    slab("Pedal", gold, (-6.4 + .27*i, 2.11, .89), (.125, .23, .06), .023)

# Ribbed radio microphones, each with its own hand target.
for x, y, name, accent in [(-4.48, .65, "Microphone", rose), (-7.66, .92, "Harmony", jade)]:
    lathe(name+" base", ink, (x, y, .48), .26, .08, .215)
    lathe(name+" ring", gold, (x, y, .53), .17, .026)
    lathe(name+" stand", gold, (x, y, 1.13), .035, 1.26)
    lathe(name+" collar", accent, (x, y, .7), .07, .34, .047)
    slab(name+" head", gold, (x, y, 1.88), (.31, .23, .43), .105)
    for i in range(-2, 3):
        slab(name+" grille", ink, (x, y-.113, 1.9+.049*i), (.249-.023*abs(i), .018, .024), .009)
    slab(name+" spine", accent, (x, y-.128, 1.9), (.04, .02, .29), .008)
    oval(name+" light", lamp, (x, y-.12, 1.77), .025)

# Bar rail, brackets and suspension lamps.
slab("Bar footrest", gold, (3.4, .42, 1.015), (10, .16, .07), .034)
for x in (-1.1, .7, 2.5, 4.3, 6.1, 7.9):
    slab("Bracket", wood, (x, .57, .94), (.096, .42, .12), .035)
for x in (-1.42, 3.23, 6.1):
    lathe("Drop", gold, (x, 1.57, 4.02), .025, .96)
    oval("Pendant", lamp, (x, 1.57, 3.48), .315, .28)
    lathe("Pleated shade", jade, (x, 1.57, 3.69), .46, .38, .18, 12)
    lathe("Shade binding", gold, (x, 1.57, 3.5), .465, .043, n=12)
    lathe("Finial", gold, (x, 1.57, 3.92), .097, .12)


def cocktail(x, y, z, mat):
    lathe("Coaster", ink, (x, y, z+.014), .19, .028)
    lathe("Glass foot", ice, (x, y, z+.049), .116, .042)
    lathe("Glass stem", gold, (x, y, z+.153), .025, .19)
    lathe("Coupe", ice, (x, y, z+.295), .055, .155, .192)
    lathe("Cocktail", mat, (x, y, z+.389), .188, .053, .205)
    lathe("Sugar rim", ice, (x, y, z+.423), .212, .018)
    lathe("Splash", mat, (x, y, z+.436), .178, .01)
    oval("Cherry", rose, (x+.118, y, z+.467), .065)


for x in (-6.45, -.8, 5.67):
    lathe("Table footrest", wood, (x, -3.16, .72), .92, .06, .95)
    lathe("Binding", gold, (x, -3.16, .694), .94, .024)
    for side, mat in [(-1, rose), (1, jade)]:
        cocktail(x + side*.544, -3.2, 1.435, mat)
    lathe("Lamp base", gold, (x, -2.95, 1.486), .175, .102, .094)
    lathe("Lamp stem", gold, (x, -2.95, 1.65), .032, .252)
    oval("Lamp bulb", lamp, (x, -2.95, 1.78), .141)
    lathe("Silk shade", rose, (x, -2.95, 1.934), .25, .284, .119, 12)
    lathe("Fringe", gold, (x, -2.95, 1.8), .255, .038, n=12)
for x, mat in [(-.48, jade), (2.5, rose), (5.34, jade), (6.91, rose)]:
    cocktail(x, 1.32, 1.92, mat)
for z, r, h, t, mat in [(0, .16, .5, .231, ice), (.16, .189, .12, .21, jade),
                         (.5, .24, .055, .24, gold), (.555, .23, .17, .096, ice),
                         (.725, .114, .11, .114, gold)]:
    lathe("Shaker", mat, (1.78, 1.44, 1.92+z+h/2), r, h, t)

# The booth projects beyond the edge like a theatre box. The sill below
# the floor ties it to the stage. Leave room for Boo's outstretched hands.
# Stop the gallery return behind the booth instead of crossing the stool.
slab("Side return", ink, (9.5, 1.24, .21), (.25, 7.87, .42))
slab("Return cap", gold, (9.5, 1.24, .44), (.30, 7.87, .07))
x = 9.08
slab("Booth sill", ink, (x, -3.58, -.13), (2.82, 1.69, .26), .063)
slab("Booth floor", wood, (x, -3.58, .09), (2.82, 1.69, .18), .065)
slab("Booth threshold", gold, (x, -4.42, .143), (2.76, .03, .039))
slab("Booth back", wine, (x, -2.78, 1.7), (2.8, .08, 3.16))
lathe("Booth stool post", gold, (x, -3.91, .29), .17, .22, .08)
lathe("Booth stool seat", rose, (x, -3.91, .455), .37, .19)
for side in (-1, 1):
    verts, faces = [], []
    for j in range(17):
        u = j/16
        for i in range(57):
            v = i/56
            fold = .027*cos(v*14*pi)
            verts.append((x + side*(1.372 + fold), -2.78 - v*1.51, .18 + u*3.08))
            if i and j:
                k = len(verts)-1
                faces.append((k-58, k-57, k, k-1))
    mesh = bpy.data.meshes.new("Pleats")
    mesh.from_pydata(verts, [], faces)
    ob = bpy.data.objects.new("Booth drape", mesh)
    bpy.context.collection.objects.link(ob)
    ob.modifiers.new("Lining", "SOLIDIFY").thickness = .014
    mesh.materials.append(wine)
    # One continuous velvet bundle drawn tight around a gilt band.
    verts, faces = [], []
    for j, (z, radius) in enumerate(((.18, .074), (1.49, .052), (1.59, .052), (3.24, .078))):
        for i in range(32):
            a = i*pi/16
            r = radius*(1 + .12*cos(a*8))
            verts.append((x+side*1.343+r*cos(a), -4.31+r*sin(a), z))
            if j:
                k = j*32+i
                n = j*32+(i+1)%32
                faces.append((k-32, n-32, n, k))
    mesh = bpy.data.meshes.new("Gather")
    mesh.from_pydata(verts, [], faces)
    ob = bpy.data.objects.new("Booth curtain "+("left" if side < 0 else "right"), mesh)
    bpy.context.collection.objects.link(ob)
    mesh.materials.append(rose)
    lathe("Booth drape tie", gold, (x+side*1.343, -4.31, 1.54), .078, .15)
slab("Booth roof", wood, (x, -3.59, 3.34), (2.84, 1.72, .2), .075)
slab("Booth braid", gold, (x, -4.45, 3.337), (2.82, .034, .047))
for i in range(-3, 4):
    oval("Booth scallop", rose, (x+i*.39, -4.43, 3.303), .207, .143)
lathe("Booth socket", gold, (x, -4.1, 3.473), .178, .066)
oval("Booth lamp", berry, (x, -4.1, 3.597), .14)

bpy.ops.wm.save_as_mainfile(filepath=str(root / "VelvetProps.blend"), compress=True)
bpy.ops.export_scene.gltf(filepath=str(root.parents[1] / "Assets/Resources/Props/VelvetProps.glb"),
                          export_apply=True, export_format="GLB", export_animations=False)
