"""Build the closed Arcade photo booth and the snack machine.

From the repository root, run
blender -b --factory-startup --python-exit-code 1 -P unity/Tools/arcade-props/build_props.py

Blender 5.3, Z up. The front faces -Y. Like Arcade.glb it needs the room's
180 degree yaw after glTFast import. The floor origin is (8.25, 0, 3.6)
in set coordinates and the seat is 0.10 m forward of it.
"""
import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parent
RESOURCES = ROOT.parents[1] / "Assets" / "Resources"
EXPORT = RESOURCES / "Props"
PREVIEWS = ROOT / "previews"

# Colours taken from unity/Tools/design-tests/Arcade.blend.
NAVY = (0.010, 0.013, 0.040, 1)
WALL = (0.017, 0.008, 0.078, 1)
PLUM = (0.220, 0.049, 0.389, 1)
PLUM_LT = (0.437, 0.136, 0.774, 1)
PINK = (0.966, 0.038, 0.251, 1)
CYAN = (0.034, 0.708, 0.599, 1)
ORANGE = (0.949, 0.316, 0.036, 1)
GOLD = (1.0, 0.517, 0.089, 1)
PEACH = (0.957, 0.302, 0.220, 1)
CREAM = (1.0, 0.883, 0.687, 1)
DECK = (0.037, 0.053, 0.133, 1)
TEAL = (0.190, 0.708, 0.599, 1)
WARM = (1.0, 0.805, 0.410, 1)
PINK_LIT = (1.0, 0.060, 0.334, 1)

# Shell, in the prop's own space. Unity drop-in (8.25, 0, 3.6) is this origin.
FOOT_W = 2.04
FOOT_D = 1.48
HEIGHT = 2.95
ROOF_T = 0.12
ROOF_UNDER = HEIGHT - ROOF_T
WALL_T = 0.08
HALF_W = FOOT_W * 0.5
HALF_D = FOOT_D * 0.5
INNER_W = FOOT_W - 2 * WALL_T
SEAT_TOP = 0.92
SEAT_Y = -0.10
# Leave room for Boo's widest gesture (0.614 * 1.45 on each side).
OPENING = 1.85
WALL_FRONT = -0.503
ROD_Z = 2.72
ROD_Y = -0.68
FIGURE_W = 1.64
FIGURE_SEATED = 2.62
CAST_SCALE = 1.45


def cast_dir():
    if "--" in sys.argv:
        return Path(sys.argv[sys.argv.index("--") + 1])
    return RESOURCES / "Characters"


def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    # Blender 5 names the Eevee engine BLENDER_EEVEE. EEVEE_NEXT is gone.
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.dither_intensity = 0
    scene.render.film_transparent = False
    scene.render.image_settings.file_format = "PNG"
    if hasattr(scene, "eevee") and hasattr(scene.eevee, "taa_render_samples"):
        scene.eevee.taa_render_samples = 16
    world = bpy.data.worlds.new("Night")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.14, 0.10, 0.22, 1)
    bg.inputs[1].default_value = 0.9
    return scene


def bsdf_of(mat):
    return next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")


def material(name, color, emission=0.0, alpha=1.0, roughness=0.5):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = bsdf_of(mat)
    rgba = (color[0], color[1], color[2], 1)
    bsdf.inputs["Base Color"].default_value = rgba
    bsdf.inputs["Roughness"].default_value = roughness
    if emission:
        bsdf.inputs["Emission Color"].default_value = rgba
        bsdf.inputs["Emission Strength"].default_value = emission
    if alpha < 1:
        bsdf.inputs["Alpha"].default_value = alpha
        mat.surface_render_method = "BLENDED"
    return mat


def link(obj, collection):
    for parent in list(obj.users_collection):
        parent.objects.unlink(obj)
    collection.objects.link(obj)
    return obj


def activate(obj):
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    return obj


def smooth(obj):
    activate(obj)
    bpy.ops.object.shade_smooth()
    return obj


def box(name, size, loc, mat, collection, bevel=0.012):
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, 0))
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.location = loc
    if bevel:
        mod = obj.modifiers.new("Bevel", "BEVEL")
        mod.width = min(bevel, min(size) * 0.35)
        mod.segments = 1
        mod.affect = "EDGES"
        bpy.ops.object.modifier_apply(modifier=mod.name)
    obj.data.materials.append(mat)
    return link(obj, collection)


def cylinder(name, radius, depth, loc, mat, collection, vertices=32):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=depth, location=(0, 0, 0))
    obj = bpy.context.active_object
    obj.name = name
    obj.location = loc
    obj.data.materials.append(mat)
    return link(obj, collection)


def letters(name, text, size, loc, mat, collection, extrude=0.008):
    bpy.ops.object.text_add(location=(0, 0, 0))
    obj = bpy.context.active_object
    obj.name = name
    obj.data.body = text
    obj.data.size = size
    obj.data.extrude = extrude
    obj.data.align_x = "CENTER"
    obj.data.align_y = "CENTER"
    obj.data.bevel_depth = 0.0015
    bpy.ops.object.convert(target="MESH")
    # Face -Y (out of the booth / out of the machine) and stay upright.
    obj.rotation_euler = (math.pi / 2, 0, 0)
    obj.location = loc
    obj.data.materials.append(mat)
    return link(obj, collection)


def bounds(objects):
    lo = Vector((1e9, 1e9, 1e9))
    hi = Vector((-1e9, -1e9, -1e9))
    for obj in objects:
        if obj.type != "MESH":
            continue
        for corner in obj.bound_box:
            world = obj.matrix_world @ Vector(corner)
            lo = Vector((min(lo.x, world.x), min(lo.y, world.y), min(lo.z, world.z)))
            hi = Vector((max(hi.x, world.x), max(hi.y, world.y), max(hi.z, world.z)))
    return lo, hi


def size_of(objects):
    lo, hi = bounds(objects)
    return hi - lo, lo, hi


def axis_span(obj, axis):
    values = [(obj.matrix_world @ Vector(c))[axis] for c in obj.bound_box]
    return min(values), max(values)


def shoot(scene, path, location, look, fov):
    cam_data = bpy.data.cameras.new("Shot")
    cam_data.sensor_fit = "VERTICAL"
    cam_data.angle = math.radians(fov)
    cam = bpy.data.objects.new("Shot", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.location = location
    direction = Vector(look) - Vector(location)
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    bpy.context.view_layer.update()
    forward = cam.matrix_world.to_quaternion() @ Vector((0, 0, -1))
    horiz = math.hypot(forward.x, forward.y)
    pitch = math.degrees(math.atan2(-forward.z, horiz))
    fov_deg = math.degrees(cam.data.angle)
    print(f"SHOT {Path(path).name} pitch {pitch:.2f} fov {fov_deg:.2f} at {tuple(round(v, 2) for v in location)}")
    scene.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam, do_unlink=True)
    bpy.data.cameras.remove(cam_data)
    return pitch, fov_deg


def hide(objects, hidden):
    for obj in objects:
        obj.hide_render = hidden
        obj.hide_set(hidden)


def gathered_curtain(name, side, mat, collection):
    """Folded cloth bunched to one side, hung from the rod, hem on the floor."""
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    cols, rows = 48, 64
    grid = []
    # The pleats fan out from a low tie. All of the fabric lives in a
    # dedicated recess in front of the jambs, including the outer folds.
    for iv in range(rows + 1):
        v = iv / rows
        # Compress the pleats inside the full height of the tie.
        half_band = 0.022
        spread = max(0, abs(v - 0.59) - half_band) / ((0.59 if v < 0.59 else 0.41) - half_band)
        # Keep the front edge clear of Boo even at full spread. Pack the
        # cloth in depth, with three accordion folds curling back toward
        # the jamb. They flatten at the tie and open again at the hem.
        flare = math.sin(spread * math.pi / 2) ** 0.62
        bow = math.sin(math.pi * spread)
        inner = OPENING / 2 + 0.046 * (1 - flare)
        outer = 1.014 - 0.018 * (1 - flare)
        row = []
        for iu in range(cols + 1):
            u = iu / cols
            phase = math.tau * (3 * u + 0.16 * bow * math.sin(math.pi * u))
            x = inner + (outer - inner) * u + 0.002 * bow * math.sin(phase)
            # Draw the waist back toward the jamb. Each crest starts
            # on a ring and sweeps forward again below the tie.
            front = ROD_Y + 0.124 * (1 - flare) - 0.047 * bow - 0.012 * flare * min(1, 10 * v)
            depth = 0.014 + 0.145 * flare
            y = front + depth * (0.5 - 0.5 * math.cos(phase))
            # Slightly scalloped hem; each fold still touches the floor.
            z = (ROD_Z - 0.03) * (1 - v) + 0.008 * v ** 5 * (1 - math.cos(phase))
            row.append(bm.verts.new((side * x, y, z)))
        grid.append(row)
    for iv in range(rows):
        for iu in range(cols):
            bm.faces.new((grid[iv][iu], grid[iv][iu + 1], grid[iv + 1][iu + 1], grid[iv + 1][iu]))
    bm.normal_update()
    if sum(f.normal.y for f in bm.faces) > 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.data.materials.append(mat)
    activate(obj)
    mod = obj.modifiers.new("Solidify", "SOLIDIFY")
    mod.thickness = 0.001
    mod.offset = 0
    bpy.ops.object.modifier_apply(modifier=mod.name)
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    for vert in bm.verts:
        if vert.co.z < 0:
            vert.co.z = 0
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    smooth(obj)
    return link(obj, collection)


def ring(name, loc, mat, collection):
    bpy.ops.mesh.primitive_torus_add(
        major_radius=0.032,
        minor_radius=0.006,
        major_segments=20,
        minor_segments=8,
        location=(0, 0, 0),
    )
    obj = bpy.context.active_object
    obj.name = name
    obj.rotation_euler = (0, math.pi / 2, 0)
    obj.location = loc
    obj.data.materials.append(mat)
    smooth(obj)
    return link(obj, collection)


def printed_fabric(name, color):
    # A low diffuse component keeps the print even behind a face when
    # the header shades the upper wall. Emission stays within core glTF.
    mat = material(name, color, emission=0.68, roughness=1)
    shader = bsdf_of(mat)
    shader.inputs["Base Color"].default_value = (*[0.026 * c for c in color], 1)
    shader.inputs["Specular IOR Level"].default_value = 0
    return mat


def build_booth(collection):
    navy = material("Enclosure", NAVY)
    pink = material("Curtain", PINK, roughness=0.82)
    bsdf_of(pink).inputs["Specular IOR Level"].default_value = 0.15
    peach = material("Seat", PEACH, roughness=0.55)
    deck = material("Sofa frame", DECK)
    field = printed_fabric("Dusk", (0.19, 0.085, 0.31))
    warm = material("Warm lamp", WARM, emission=5, roughness=0.35)
    sign_mat = material("Header", PINK)
    letters_mat = material("Hush letters", CREAM, emission=2.5)
    gold = material("Rod", GOLD, roughness=0.35)
    glint = printed_fabric("Twinkle", (0.34, 0.17, 0.45))

    back_y = HALF_D - WALL_T * 0.5
    side_y1 = back_y
    side_y0 = WALL_FRONT
    side_depth = side_y1 - side_y0
    side_y = (side_y0 + side_y1) * 0.5
    wall_top = ROOF_UNDER + 0.05
    wall_z = wall_top * 0.5

    box("Floor", (FOOT_W, HALF_D - WALL_FRONT, 0.08), (0, (HALF_D + WALL_FRONT) / 2, 0.04), deck, collection, 0.01)
    box("Back", (FOOT_W, WALL_T, wall_top), (0, back_y, wall_z), navy, collection, 0.015)
    box("Side left", (WALL_T, side_depth, wall_top), (HALF_W - WALL_T * 0.5, side_y, wall_z), navy, collection, 0.012)
    box("Side right", (WALL_T, side_depth, wall_top), (-(HALF_W - WALL_T * 0.5), side_y, wall_z), navy, collection, 0.012)
    box("Roof", (FOOT_W, FOOT_D - 0.04, ROOF_T), (0, 0.02, ROOF_UNDER + ROOF_T * 0.5), navy, collection, 0.012)

    # Outside front, above the curtains. Flush with the front face.
    box("Sign board", (1.28, 0.045, 0.18), (0, -HALF_D + 0.034, 2.845), sign_mat, collection, 0.008)
    letters("Hush", "HUSH", 0.11, (0, -HALF_D + 0.0095, 2.845), letters_mat, collection)

    # Staggered four-point stars on a single lining. One mesh for the
    # whole print, inset just far enough to avoid fighting the backing.
    box("Backdrop field", (INNER_W, 0.012, ROOF_UNDER - 0.08),
        (0, HALF_D - WALL_T - 0.006, (ROOF_UNDER + 0.08) / 2), field, collection, 0)
    vertices, faces = [], []
    for row in range(13):
        for col in range(7 - row % 2):
            x = (col - 3 + 0.5 * (row % 2)) * 0.28
            z = 0.19 + row * 0.21
            r = 0.046 if row % 2 else 0.025
            start = len(vertices)
            vertices.append((x, 0.645, z))
            for k in range(8):
                a = k * math.pi / 4
                radius = r if k % 2 == 0 else r * 0.38
                vertices.append((x + radius * math.cos(a), 0.645, z + 1.45 * radius * math.sin(a)))
                faces.append((start, start + k + 1, start + (k + 1) % 8 + 1))
    mesh = bpy.data.meshes.new("Star print")
    mesh.from_pydata(vertices, [], faces)
    mesh.materials.append(glint)
    collection.objects.link(bpy.data.objects.new("Star print", mesh))

    # Lamp is a tube on brackets under the roof, not a loose bulb.
    box("Lamp bracket left", (0.03, 0.05, 0.18), (-0.26, 0.50, 2.74), navy, collection, 0.0)
    box("Lamp bracket right", (0.03, 0.05, 0.18), (0.26, 0.50, 2.74), navy, collection, 0.0)
    box("Lamp hood", (0.58, 0.07, 0.025), (0, 0.50, 2.79), deck, collection, 0.003)
    tube = cylinder("Lamp tube", 0.018, 0.52, (0, 0.48, 2.755), warm, collection, 24)
    tube.rotation_euler[1] = math.pi / 2
    smooth(tube)

    # Stool. Seat top stays at 0.92. Many sides plus smooth shading.
    cylinder("Stool post", 0.08, 0.68, (0, SEAT_Y, 0.42), navy, collection, 20)
    seat = cylinder("Stool seat", 0.34, 0.16, (0, SEAT_Y, SEAT_TOP - 0.08), peach, collection, 64)
    smooth(seat)

    rod = cylinder("Curtain rod", 0.02, 2.038, (0, ROD_Y, ROD_Z), gold, collection, 24)
    rod.rotation_euler[1] = math.pi / 2
    smooth(rod)
    for side, label in ((1, "left"), (-1, "right")):
        x = side * 0.90
        box(f"Bracket {label}", (0.04, 0.13, 0.04), (x, -0.67, ROD_Z), gold, collection, 0.004)
        box(f"Bracket strap {label}", (0.035, 0.07, 0.14), (x, -0.67, ROD_Z + 0.06), gold, collection, 0.0)
        gathered_curtain(f"Curtain {label}", side, pink, collection)
        for i, anchor in enumerate((0.925, 0.955, 0.984, 1.014)):
            ring(f"Ring {label} {i}", (side * anchor, ROD_Y, ROD_Z), gold, collection)
        tie = cylinder(f"Tie {label}", 0.030, 0.068, (side * 0.984, ROD_Y + 0.131, 1.103), gold, collection)
        smooth(tie)


def upright_disc(name, radius, depth, loc, mat, collection, vertices=40):
    obj = cylinder(name, radius, depth, loc, mat, collection, vertices)
    obj.rotation_euler[0] = math.pi / 2
    smooth(obj)
    return obj


def build_snack(collection):
    navy = material("Snack enclosure", NAVY)
    pink = material("Snack header", PINK)
    deck = material("Snack deck", DECK)
    cream = material("Snack cream", CREAM, roughness=0.45)
    warm = material("Snack lamp", WARM, emission=4, roughness=0.4)
    sign = material("Snack sign", CREAM, emission=2.5)
    gold = material("Snack gold", GOLD, roughness=0.35)
    peach = material("Snack peach", PEACH, roughness=0.45)
    teal = material("Snack teal", TEAL, roughness=0.28)
    cyan = material("Snack cyan", CYAN, roughness=0.28)
    orange = material("Snack orange", ORANGE, roughness=0.4)
    plum = material("Snack plum", PLUM, roughness=0.4)
    pink_food = material("Snack pink food", PINK, roughness=0.45)
    glass = material("Snack glass", (0.82, 0.93, 0.98), alpha=0.055, roughness=0.04)
    glass_bsdf = bsdf_of(glass)
    glass_bsdf.inputs["Transmission Weight"].default_value = 0.0
    glass_bsdf.inputs["Coat Weight"].default_value = 0.05
    glass_bsdf.inputs["Coat Roughness"].default_value = 0.08
    glass_bsdf.inputs["Specular IOR Level"].default_value = 0.18

    # Shell: back, sides, top, bottom. The front is a frame, a pane, and a solid tray panel.
    box("Snack back", (1.60, 0.06, 2.18), (0, 0.47, 1.09), navy, collection, 0.01)
    box("Snack side left", (0.06, 0.96, 2.18), (0.77, 0.02, 1.09), navy, collection, 0.008)
    box("Snack side right", (0.06, 0.96, 2.18), (-0.77, 0.02, 1.09), navy, collection, 0.008)
    box("Snack top", (1.60, 0.94, 0.08), (0, 0.03, 2.22), navy, collection, 0.008)
    box("Snack bottom", (1.48, 0.90, 0.08), (0, 0.04, 0.04), navy, collection, 0.008)
    box("Snack header", (1.60, 0.12, 0.24), (0, -0.46, 2.18), pink, collection, 0.01)
    letters("Nib", "NIB", 0.12, (0, -0.535, 2.18), sign, collection)

    # Window frame, then a single blended plane in front of the food.
    box("Snack frame top", (1.50, 0.075, 0.14), (0, -0.47, 2.00), deck, collection, 0.003)
    box("Snack frame lower", (1.50, 0.075, 0.06), (0, -0.47, 0.62), deck, collection, 0.003)
    box("Snack frame left", (0.13, 0.075, 1.28), (0.685, -0.47, 1.29), deck, collection, 0.003)
    box("Snack frame right", (0.13, 0.075, 1.28), (-0.685, -0.47, 1.29), deck, collection, 0.003)
    pane(collection, glass)

    box("Snack lamp bar", (1.05, 0.04, 0.025), (0, -0.10, 1.90), warm, collection, 0.0)
    shelves = (1.50, 1.15, 0.78)
    for kind, surface in zip(("bags", "mixed", "drinks"), shelves):
        box(f"Snack shelf {kind}", (1.20, 0.35, 0.02), (0, -0.26, surface - 0.01), deck, collection, 0.0)
    place_foods(collection, {
        "pink": pink_food, "gold": gold, "orange": orange, "cyan": cyan,
        "cream": cream, "peach": peach, "plum": plum, "teal": teal,
    }, shelves)

    # Solid panel around the tray. The tray itself is a closed bin, not an open hole.
    box("Snack lower panel", (1.50, 0.075, 0.59), (0, -0.47, 0.295), navy, collection, 0.004)
    box("Snack tray floor", (1.08, 0.14, 0.035), (0, -0.50, 0.22), cream, collection, 0.004)
    box("Snack tray lip", (1.08, 0.03, 0.07), (0, -0.56, 0.25), peach, collection, 0.003)
    box("Snack tray side left", (0.035, 0.12, 0.07), (-0.52, -0.51, 0.25), navy, collection, 0.0)
    box("Snack tray side right", (0.035, 0.12, 0.07), (0.52, -0.51, 0.25), navy, collection, 0.0)

    for i, (z, mat) in enumerate(((1.05, gold), (0.90, peach), (0.75, teal))):
        button = cylinder(f"Snack button {i}", 0.038, 0.02, (0.71, -0.50, z), mat, collection, 24)
        button.rotation_euler[0] = math.pi / 2
        smooth(button)

    light_data = bpy.data.lights.new("Snack case light", "AREA")
    light_data.energy = 16
    light_data.size = 0.9
    light_data.color = (1.0, 0.96, 0.88)
    light = bpy.data.objects.new("Snack case light", light_data)
    light.location = (0, -0.15, 1.88)
    collection.objects.link(light)
    point = bpy.data.lights.new("Snack front light", "POINT")
    point.energy = 3
    point.color = (1.0, 0.97, 0.9)
    point_obj = bpy.data.objects.new("Snack front light", point)
    point_obj.location = (0, -0.42, 1.35)
    collection.objects.link(point_obj)
    return light


def pane(collection, glass):
    bpy.ops.mesh.primitive_plane_add(size=1, location=(0, 0, 0))
    obj = bpy.context.active_object
    obj.name = "Snack pane"
    obj.scale = (1.26, 1.30, 1)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.rotation_euler = (math.pi / 2, 0, 0)
    obj.location = (0, -0.455, 1.29)
    obj.data.materials.append(glass)
    return link(obj, collection)


def place_foods(collection, mats, shelves):
    top, mid, low = shelves
    y = -0.35
    # Give food a little emission without lighting up the buttons and tray.
    for name in ("gold", "cream", "peach", "teal"):
        mats[name] = mats[name].copy()
        mats[name].name = "Food " + name
    for mat in mats.values():
        shader = bsdf_of(mat)
        shader.inputs["Emission Color"].default_value = shader.inputs["Base Color"].default_value
        shader.inputs["Emission Strength"].default_value = 0.28
    bag_colors = (mats["pink"], mats["gold"], mats["orange"], mats["cyan"])
    for i, mat in enumerate(bag_colors):
        x = -0.42 + i * 0.28
        bag(f"Bag {i}", (x, y, top + 0.144), mat, collection)
    upright_disc("Cookie 0", 0.11, 0.032, (-0.36, y - 0.02, mid + 0.11), mats["cream"], collection, 48)
    sphere_bit("Cookie chip 0", 0.024, (-0.32, y - 0.05, mid + 0.14), mats["plum"], collection)
    sphere_bit("Cookie chip 1", 0.02, (-0.40, y - 0.04, mid + 0.09), mats["plum"], collection)
    upright_disc("Cookie 1", 0.10, 0.032, (-0.12, y - 0.02, mid + 0.10), mats["peach"], collection, 48)
    sphere_bit("Cookie chip 2", 0.022, (-0.08, y - 0.05, mid + 0.12), mats["pink"], collection)
    box("Bar 0", (0.22, 0.04, 0.11), (0.16, y, mid + 0.055), mats["plum"], collection, 0.004)
    box("Bar stripe 0", (0.224, 0.024, 0.024), (0.16, y - 0.016, mid + 0.055), mats["gold"], collection, 0.0)
    box("Bar 1", (0.20, 0.04, 0.10), (0.40, y, mid + 0.05), mats["gold"], collection, 0.004)
    box("Bar stripe 1", (0.204, 0.024, 0.02), (0.40, y - 0.016, mid + 0.05), mats["cream"], collection, 0.0)
    bottle("Bottle 0", (-0.38, y, low), mats["teal"], mats["cream"], collection)
    can("Can 0", (-0.12, y, low), mats["orange"], mats["pink"], mats["cream"], collection)
    bottle("Bottle 1", (0.16, y, low), mats["cyan"], mats["gold"], collection)
    can("Can 1", (0.40, y, low), mats["gold"], mats["cyan"], mats["cream"], collection)


def bag(name, loc, mat, collection):
    """A puffed packet with a crimped top. No printing."""
    bpy.ops.mesh.primitive_uv_sphere_add(segments=18, ring_count=12, radius=1.0, location=(0, 0, 0))
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = (0.11, 0.064, 0.144)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.location = loc
    obj.data.materials.append(mat)
    smooth(obj)
    link(obj, collection)
    box(f"{name} seal", (0.156, 0.04, 0.028), (loc[0], loc[1], loc[2] + 0.148), mat, collection, 0.002)


def sphere_bit(name, radius, loc, mat, collection):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=radius, location=(0, 0, 0), segments=16, ring_count=8)
    obj = bpy.context.active_object
    obj.name = name
    obj.location = loc
    obj.data.materials.append(mat)
    smooth(obj)
    return link(obj, collection)


def bottle(name, loc, body_mat, cap_mat, collection):
    x, y, z = loc
    body = cylinder(f"{name} body", 0.068, 0.2, (x, y, z + 0.1), body_mat, collection, 28)
    smooth(body)
    neck = cylinder(f"{name} neck", 0.028, 0.076, (x, y, z + 0.23), body_mat, collection, 16)
    smooth(neck)
    cap = cylinder(f"{name} cap", 0.034, 0.04, (x, y, z + 0.284), cap_mat, collection, 16)
    smooth(cap)


def can(name, loc, body_mat, band_mat, lid_mat, collection):
    x, y, z = loc
    body = cylinder(f"{name} body", 0.072, 0.2, (x, y, z + 0.1), body_mat, collection, 32)
    smooth(body)
    band = cylinder(f"{name} band", 0.076, 0.044, (x, y, z + 0.12), band_mat, collection, 32)
    smooth(band)
    lid = cylinder(f"{name} lid", 0.068, 0.024, (x, y, z + 0.208), lid_mat, collection, 32)
    smooth(lid)


def import_cast(stem, directory):
    before = set(bpy.data.objects)
    path = directory / f"{stem}.glb"
    if not path.exists():
        raise SystemExit(f"missing cast file {path}")
    bpy.ops.import_scene.gltf(filepath=str(path))
    fresh = [o for o in bpy.data.objects if o not in before]
    root = next(o for o in fresh if o.type == "EMPTY" and o.name == stem and o.parent is None)
    root.scale = (CAST_SCALE, CAST_SCALE, CAST_SCALE)
    # Keep every mesh. The round top and the hat are part of the new files.
    bpy.context.view_layer.update()
    meshes = [o for o in fresh if o.type == "MESH"]
    span, lo, hi = size_of(meshes)
    print(f"{stem.upper()} at scale {CAST_SCALE:.2f}: {span.x:.3f} wide, {span.y:.3f} deep, {span.z:.3f} tall")
    return fresh, root, span, lo, hi


def seat_on(root, lo, hi):
    root.location = Vector((
        -(lo.x + hi.x) * 0.5,
        SEAT_Y - (lo.y + hi.y) * 0.5,
        SEAT_TOP - lo.z,
    ))
    bpy.context.view_layer.update()


def drop(objects):
    for obj in list(objects):
        bpy.data.objects.remove(obj, do_unlink=True)


def window_stats(path):
    img = bpy.data.images.load(str(path), check_existing=False)
    w, h = img.size
    px = [0.0] * len(img.pixels)
    img.pixels.foreach_get(px)
    lums = []
    peak = 0.0
    colorful = 0
    x0, x1 = int(w * 0.38), int(w * 0.62)
    y0, y1 = int(h * 0.32), int(h * 0.70)
    for y in range(y0, y1, 2):
        for x in range(x0, x1, 2):
            i = (y * w + x) * 4
            r, g, b = px[i], px[i + 1], px[i + 2]
            lum = 0.2126 * r + 0.7152 * g + 0.0722 * b
            lums.append(lum)
            peak = max(peak, r, g, b)
            if max(r, g, b) - min(r, g, b) > 0.12 and max(r, g, b) > 0.18:
                colorful += 1
    mean = sum(lums) / len(lums)
    var = sum((v - mean) ** 2 for v in lums) / len(lums)
    std = math.sqrt(var)
    print(f"WINDOW {Path(path).name} mean {mean:.3f} std {std:.3f} peak {peak:.3f} colorful {colorful}")
    bpy.data.images.remove(img)
    return std, peak, colorful


def assert_close(value, target, tol, label):
    if abs(value - target) > tol:
        raise SystemExit(f"{label} {value:.3f} is not about {target:.3f}")


def main():
    directory = cast_dir()
    EXPORT.mkdir(parents=True, exist_ok=True)
    PREVIEWS.mkdir(parents=True, exist_ok=True)
    scene = fresh()
    print("BLENDER", bpy.app.version_string, "ENGINE", scene.render.engine)

    booth = bpy.data.collections.new("Photo booth")
    snack = bpy.data.collections.new("Snack machine")
    scene.collection.children.link(booth)
    scene.collection.children.link(snack)
    build_booth(booth)
    build_snack(snack)
    bpy.context.view_layer.update()

    shell_names = {"Floor", "Back", "Side left", "Side right", "Roof"}
    shell = [o for o in booth.objects if o.name in shell_names]
    shell_span, _, shell_hi = size_of(shell)
    booth_span, booth_lo, booth_hi = size_of([o for o in booth.objects if o.type == "MESH"])
    snack_meshes = [o for o in snack.objects if o.type == "MESH"]
    snack_span, snack_lo, snack_hi = size_of(snack_meshes)
    print(f"SHELL {shell_span.x:.3f} x {shell_span.y:.3f} x {shell_span.z:.3f}")
    print(f"BOOTH {booth_span.x:.3f} x {booth_span.y:.3f} x {booth_span.z:.3f}")
    print(f"SNACK {snack_span.x:.3f} x {snack_span.y:.3f} x {snack_span.z:.3f}")

    assert_close(shell_span.x, FOOT_W, 0.03, "booth width")
    assert_close(booth_span.y, FOOT_D, 0.001, "booth depth")
    assert_close(shell_hi.z, HEIGHT, 0.03, "booth height")
    assert shell_span.z > 2.90

    left_in = axis_span(booth.objects["Side left"], 0)[0]
    right_out = axis_span(booth.objects["Side right"], 0)[1]
    inner = left_in - right_out
    back_front = axis_span(booth.objects["Back"], 1)[0]
    for side_name in ("Side left", "Side right"):
        side_y = axis_span(booth.objects[side_name], 1)
        side_z = axis_span(booth.objects[side_name], 2)
        roof_z = axis_span(booth.objects["Roof"], 2)
        # Walls run into the back wall and up into the roof, so the corners are closed.
        if side_y[1] < back_front - 0.001:
            raise SystemExit(f"{side_name} does not meet the back wall")
        if side_z[1] < roof_z[0] - 0.001:
            raise SystemExit(f"{side_name} does not meet the roof")

    curtains = [
        o for o in booth.objects
        if o.name.startswith("Curtain left") or o.name.startswith("Curtain right") or o.name.startswith("Curtain lining")
    ]
    if len(curtains) < 2:
        raise SystemExit("curtains missing")
    for curtain in curtains:
        if len(curtain.data.vertices) < 80:
            raise SystemExit(f"{curtain.name} is too simple to read as cloth")
    # Positive-X cloth is the left wall side (world +X). Split by the mesh centre.
    pos = [o for o in curtains if (axis_span(o, 0)[0] + axis_span(o, 0)[1]) > 0]
    neg = [o for o in curtains if (axis_span(o, 0)[0] + axis_span(o, 0)[1]) < 0]
    opening = min(axis_span(o, 0)[0] for o in pos) - max(axis_span(o, 0)[1] for o in neg)
    hem = min(axis_span(o, 2)[0] for o in curtains)
    print(f"OPENING {opening:.3f} HEM {hem:.4f} INNER {inner:.3f}")
    assert_close(opening, OPENING, 0.009, "curtain opening")
    for curtain in curtains:
        if axis_span(curtain, 1)[1] >= WALL_FRONT or axis_span(curtain, 1)[0] <= -HALF_D:
            raise SystemExit("curtain outside the jamb recess")
    if opening <= 2 * (0.614 * CAST_SCALE + 0.03):
        raise SystemExit(f"opening {opening:.3f} does not clear Boo’s hands")
    if inner <= FIGURE_W:
        raise SystemExit(f"interior {inner:.3f} does not fit a {FIGURE_W:.2f} figure")
    if hem < -0.005 or hem > 0.015:
        raise SystemExit(f"curtain bottom {hem:.4f} is not on the floor")

    seat = booth.objects["Stool seat"]
    seat_top = seat.location.z + seat.dimensions.z * 0.5
    print(f"SEAT TOP {seat_top:.3f} VERTS {len(seat.data.vertices)}")
    assert_close(seat_top, SEAT_TOP, 0.01, "seat top")
    if len(seat.data.vertices) < 60:
        raise SystemExit("stool seat is still faceted")

    roof = booth.objects["Roof"]
    roof_under = roof.location.z - roof.dimensions.z * 0.5
    print(f"ROOF UNDER {roof_under:.3f}")
    if roof_under <= FIGURE_SEATED:
        raise SystemExit(f"roof underside {roof_under:.3f} does not clear a {FIGURE_SEATED:.2f} seated figure")
    assert_close(roof_under, ROOF_UNDER, 0.03, "roof underside")

    hush = booth.objects["Hush"]
    rod = booth.objects["Curtain rod"]
    if hush.location.y >= -0.4:
        raise SystemExit("HUSH sign is not on the front")
    if hush.location.z <= rod.location.z:
        raise SystemExit("HUSH sign is not above the curtains")
    if "Lamp bracket left" not in booth.objects or booth.objects["Lamp tube"].type != "MESH":
        raise SystemExit("lamp is not mounted")
    if "Bracket left" not in booth.objects or "Bracket right" not in booth.objects:
        raise SystemExit("curtain rod has no brackets")

    glass_obj = snack.objects["Snack pane"]
    glass_mat = glass_obj.data.materials[0]
    if glass_mat.surface_render_method != "BLENDED":
        raise SystemExit("snack pane is not blended")
    if bsdf_of(glass_mat).inputs["Alpha"].default_value >= 0.08:
        raise SystemExit("snack pane is opaque")
    food_names = ("Bag ", "Cookie ", "Bar ", "Bottle ", "Can ")
    foods = [o for o in snack.objects if o.name.startswith(food_names)]
    if len(foods) < 8:
        raise SystemExit(f"expected several foods, found {len(foods)}")
    for food in foods:
        if axis_span(food, 1)[0] <= glass_obj.location.y:
            raise SystemExit(f"{food.name} is not behind the pane")
    assert_close(snack_span.x, 1.60, 0.06, "snack width")
    assert_close(snack_span.y, 1.02, 0.10, "snack depth")
    assert_close(snack_hi.z, 2.30, 0.06, "snack height")
    if snack_span.z < 2.20:
        raise SystemExit("snack machine is too short")

    key_data = bpy.data.lights.new("Key", "SUN")
    key_data.energy = 4.2
    key_data.color = (1, 0.86, 0.76)
    key = bpy.data.objects.new("Key", key_data)
    key.rotation_euler = (math.radians(62), math.radians(-18), math.radians(8))
    scene.collection.objects.link(key)

    hide(snack.objects, True)
    front_pitch, _ = shoot(scene, PREVIEWS / "booth-front.png", (0, -6.6, 1.47), (0, 0, 1.47), 32)
    shoot(scene, PREVIEWS / "booth-close.png", (0.17, -1.43, 1.23), (0.96, -0.68, 1.15), 36)
    game_loc = game_position((0, -0.05, 1.40), 6.4)
    game_pitch, game_fov = shoot(scene, PREVIEWS / "booth-game.png", game_loc, (0, -0.05, 1.40), 30)
    if abs(front_pitch) > 1.5:
        raise SystemExit(f"booth front pitch {front_pitch:.2f}")
    if abs(game_pitch - 42) > 1.5 or abs(game_fov - 30) > 0.5:
        raise SystemExit(f"booth game camera pitch {game_pitch:.2f} fov {game_fov:.2f}")

    boo, boo_root, boo_span, boo_lo, boo_hi = import_cast("Boo", directory)
    seat_on(boo_root, boo_lo, boo_hi)
    _, _, boo_top = size_of([o for o in boo if o.type == "MESH"])
    print(f"BOO SEATED top {boo_top.z:.3f}")
    if boo_top.z >= roof_under - 0.04:
        raise SystemExit("Boo does not clear the roof")
    if boo_span.x >= opening:
        raise SystemExit("Boo does not fit the opening")
    boo_pitch, _ = shoot(scene, PREVIEWS / "booth-boo.png", (0.24, -3.55, 1.85), (0, SEAT_Y, 1.97), 29)
    print(f"BOO SHOT pitch {boo_pitch:.2f}")
    shoot(scene, PREVIEWS / "booth-fit.png", (0, -6.6, 1.47), (0, 0, 1.47), 32)
    drop(boo)

    dot, dot_root, dot_span, dot_lo, dot_hi = import_cast("Dot", directory)
    seat_on(dot_root, dot_lo, dot_hi)
    _, _, dot_top = size_of([o for o in dot if o.type == "MESH"])
    print(f"DOT SEATED top {dot_top.z:.3f} hat width {dot_span.x:.3f}")
    if dot_top.z >= roof_under - 0.04:
        raise SystemExit("Dot does not clear the roof")
    shoot(scene, PREVIEWS / "booth-dot.png", (0.24, -3.55, 1.85), (0, SEAT_Y, 1.97), 29)
    drop(dot)

    for stem in ("Pip", "Mona", "Peel"):
        cast, root, span, lo, hi = import_cast(stem, directory)
        if span.x >= opening or SEAT_TOP + span.z >= roof_under:
            raise SystemExit(f"{stem} does not fit the booth")
        drop(cast)

    hide(booth.objects, True)
    hide(snack.objects, False)
    snack_front_pitch, _ = shoot(scene, PREVIEWS / "snack-front.png", (0, -5.4, 1.15), (0, 0, 1.15), 32)
    shoot(scene, PREVIEWS / "snack-angle.png", (0.42, -3.3, 1.6), (0, -0.33, 1.29), 28)
    snack_game_loc = game_position((0, -0.05, 1.15), 5.5)
    snack_game_pitch, snack_game_fov = shoot(scene, PREVIEWS / "snack-game.png", snack_game_loc, (0, -0.05, 1.15), 30)
    if abs(snack_front_pitch) > 1.5:
        raise SystemExit(f"snack front pitch {snack_front_pitch:.2f}")
    if abs(snack_game_pitch - 42) > 1.5 or abs(snack_game_fov - 30) > 0.5:
        raise SystemExit(f"snack game camera pitch {snack_game_pitch:.2f} fov {snack_game_fov:.2f}")
    for shot in (PREVIEWS / "snack-front.png", PREVIEWS / "snack-game.png"):
        std, peak, colorful = window_stats(shot)
        if std < 0.04 or peak < 0.25 or colorful < 30:
            raise SystemExit(f"{shot.name} does not show the snacks through the pane")

    drop([key])
    for obj in list(scene.objects):
        if obj.type == "LIGHT":
            bpy.data.objects.remove(obj, do_unlink=True)
    hide(booth.objects, False)
    hide(snack.objects, False)

    blend = ROOT / "ArcadeProps.blend"

    def export(collection, filename):
        for obj in scene.objects:
            obj.select_set(False)
        for obj in collection.objects:
            if obj.type == "LIGHT":
                continue
            obj.select_set(True)
        bpy.ops.export_scene.gltf(
            filepath=str(EXPORT / filename),
            export_format="GLB",
            use_selection=True,
            export_apply=True,
            export_lights=False,
            export_cameras=False,
        )

    # Keep the renderer names used by the booth visibility and fit tests.
    for obj in booth.objects:
        part = obj.name.lower()
        if part.startswith("side "):
            part = part.split()[1] + " wall"
        if part.startswith("tie "):
            part = "drape " + part
        obj.name = "Photo booth " + part
    export(booth, "PhotoBooth.glb")
    export(snack, "SnackMachine.glb")
    # The exported assets each have a floor-centred origin. Open the
    # editable file with both models visible side by side.
    for obj in snack.objects:
        obj.location.x += 2.4
        obj.select_set(False)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(blend))
    print("WROTE", blend)
    print(
        f"SUMMARY booth {booth_span.x:.3f} {booth_span.y:.3f} {booth_hi.z:.3f} "
        f"seat {seat_top:.3f} opening {opening:.3f} hem {hem:.4f} roof {roof_under:.3f} "
        f"boo {boo_span.x:.3f} {boo_span.y:.3f} {boo_span.z:.3f} "
        f"dot {dot_span.x:.3f} {dot_span.y:.3f} {dot_span.z:.3f}"
    )


def game_position(target, distance):
    pitch = math.radians(42)
    return (
        target[0],
        target[1] - distance * math.cos(pitch),
        target[2] + distance * math.sin(pitch),
    )


if __name__ == "__main__":
    sys.exit(main() or 0)
