"""blender -b --factory-startup --python-exit-code 1 -P unity/Tools/screening/build.py"""
from pathlib import Path
import bpy
from mathutils import Vector
from math import pi

tools = Path(__file__).resolve().parent
cart = tools / "ScreeningCart.blend"
out = tools.parents[1] / "Assets/Aphae/Resources/Screening"
out.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0

def paint(name, hexcode, shine=0, glow=0):
    mat = bpy.data.materials.new(name)
    if not mat.use_nodes: mat.use_nodes = True
    surface = mat.node_tree.nodes.get("Principled BSDF")
    rgb = tuple((c / 255) ** 2.2 for c in bytes.fromhex(hexcode)) + (1,)
    surface.inputs["Base Color"].default_value = rgb
    surface.inputs["Metallic"].default_value = shine
    surface.inputs["Roughness"].default_value = .32
    if glow:
        surface.inputs["Emission Color"].default_value = rgb
        surface.inputs["Emission Strength"].default_value = glow
    return mat

ink = paint("Rubber", "1a1c2c")
steel = paint("Steel", "5a6988", .6)
oak = paint("Rosewood", "b86f50")
enamel = paint("Lagoon", "257179", .22)
ivory = paint("Ivory", "ead4aa")
brass = paint("Brass", "ffcd75", .53)
red = paint("Record", "e43b44", glow=.8)
phosphor = paint("Glass", "244762", .24, .22)
bars = [paint("Signal "+s, s, glow=.45) for s in ["f4f4f4","ffcd75","41a6f6","38b764","ef7d57","e43b44","5d275d"]]

def shape(name, pos, size, mat, edge=.01, wheel=False):
    if wheel:
        bpy.ops.mesh.primitive_cylinder_add(vertices=40)
    else:
        bpy.ops.mesh.primitive_cube_add()
    o = bpy.context.object
    o.name = name
    o.dimensions = (size[0],size[2],size[1]) if wheel else size
    o.location = pos
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if wheel: o.rotation_euler.x=pi/2
    bevel = o.modifiers.new("Soft edge", "BEVEL")
    bevel.width = edge
    bevel.segments = 5
    o.modifiers.new("Normals", "WEIGHTED_NORMAL")
    o.data.materials.append(mat)
    return o

def dial(name, x, y, z, diameter, mat):
    shape(name, (x,y,z), (diameter,.04,diameter), mat,.005,True)

for x in (-.385,.385):
    for y in (-.185,.185):
        dial("Caster",x,y,.062,.124,ink)
        dial("Hub",x,y-.01,.062,.058,brass)
        shape("Leg",(x,y,.30),(.043,.043,.46),steel)
for z in (.166,.506):
    shape("Shelf",(0,0,z),(.96,.52,.067),oak,.024)
    shape("Inlay",(0,-.26,z),(.90,.009,.014),brass)
for i in range(3):
    shape("Cassette",(-.132+i*.011,0,.245+i*.073),(.39,.36,.066),ink)
    shape("Label",(-.132+i*.011,-.184,.245+i*.073),(.286,.012,.042),[ivory,red,enamel][i])
shape("Recorder",(.205,-.016,.301),(.214,.34,.20),enamel,.023)
for x in (.153,.254):
    dial("Reel",x,-.19,.316,.082,ivory)
    dial("Spindle",x,-.202,.316,.034,ink)
shape("Cabinet",(0,0,.883),(.929,.48,.691),enamel,.083)
shape("Fascia",(0,-.224,.884),(.885,.091,.608),ivory,.044)
shape("Surround",(-.075,-.26,.882),(.682,.107,.539),ink,.066)
shape("CRT",(-.075,-.309,.882),(.623,.066,.47),phosphor,.033)
for i, color in enumerate(bars):
    shape("Test bar",(-.075+(i-3)*.079,-.344,.92),(.079,.008,.31),color,.002)
for i, color in enumerate((ink,ivory,ink,steel)):
    shape("Ramp",(-.075+(i-1.5)*.138,-.344,.728),(.138,.006,.067),color,.002)
for z in (1.064,.926):
    dial("Tuner",.35,-.279,z,.115,ink)
    dial("Knob",.35,-.302,z,.091,brass)
    shape("Mark",(.35,-.325,z),(.012,.008,.069),ink,.003).rotation_euler.y=.55
for i in range(6):
    shape("Vent",(.35,-.273,.686+.023*i),(.108,.012,.01),ink,.004)
dial("Tally",.35,-.277,.848,.032,red)
for i in (-1,1):
    shape("Rabbit ear",(i*.11,.08,1.353),(.015,.015,.365),steel,.006).rotation_euler.y=i*.67
    dial("Tip",i*.222,.08,1.494,.034,brass)
bpy.ops.wm.save_as_mainfile(filepath=str(cart))

# Pose copies at the named pivots of the editable cast. Nothing is written to the originals.
for name in ("Peel","Mona","Pip","Boo","Dot"):
    bpy.ops.wm.open_mainfile(filepath=str(tools.parent / "velvet-cast" / (name+".blend")))
    scene = bpy.context.scene
    actor = bpy.data.objects[name]
    actor.location=(.64,-.12,0)
    with bpy.data.libraries.load(str(cart)) as (source,dest):
        dest.objects = source.objects
    bpy.ops.object.empty_add(location=(-.54,0,0))
    unit=bpy.context.object
    unit.rotation_euler.z=.46
    for obj in dest.objects:
        scene.collection.objects.link(obj)
        obj.parent=unit
    scene.render.engine="CYCLES"
    scene.cycles.samples=10
    scene.cycles.use_denoising=True
    scene.render.resolution_x,scene.render.resolution_y=640,480
    scene.render.resolution_percentage=100
    scene.render.film_transparent=True
    scene.render.image_settings.file_format="PNG"
    scene.render.image_settings.color_mode="RGBA"
    scene.view_settings.view_transform="Standard"
    scene.world=bpy.data.worlds.new("Bounce")
    scene.world.color=(.32,.37,.46)
    target=Vector((.025,0,.70))
    bpy.ops.object.camera_add(location=target+Vector((0,-5,1.04)))
    camera=scene.camera=bpy.context.object
    camera.rotation_euler=(target-camera.location).to_track_quat("-Z","Y").to_euler()
    camera.data.type="ORTHO"
    camera.data.ortho_scale=2.55
    for pos,power,color in [((-2,-3,4),175,(1,.81,.66)),((2,1,3),202,(.67,.81,1)),((0,-1,1),8,(.59,.94,1))]:
        bpy.ops.object.light_add(type="AREA", location=pos)
        light=bpy.context.object
        light.rotation_euler=(target-light.location).to_track_quat("-Z","Y").to_euler()
        light.data.energy=power
        light.data.color=color
        light.data.size=2
    for turns in (False,True):
        actor.rotation_euler.z=.66 if turns else -.67
        bpy.data.objects["Head"].rotation_euler=(.14 if turns else -.08, -.1, .28 if turns else -.22)
        bpy.data.objects["ArmLeft"].rotation_euler=(-.67 if turns else -.30, .20, .02)
        bpy.data.objects["ArmRight"].rotation_euler=(-.41 if turns else -.12, -.19, -.05)
        scene.render.filepath=str(out / (name+("Away" if turns else "Watch")+".png"))
        bpy.ops.render.render(write_still=True)
