"""Build the Arcade photo booth and snack machine. Blender 5.3, Z up, front is -Y.

Columns 67 to 73 on the arcade grid are 1.75 wide, so a closed 2.0 box does not
fit there. The photo_booth block is columns 65 to 73 (2.25) and rows 2 to 8
(1.75). The cabinet ends at column 64 (world X 6.875). This booth is an open
alcove: short rear returns, curtains forward of the body, 2.08 by 1.60 by 2.95.
Centered on that block it stays clear of the cabinet and the right-hand wall.
"""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parent
EXPORT = ROOT / "export"
PREVIEWS = ROOT / "previews"
REFERENCE = ROOT / "reference"

# Colours taken from unity/Tools/design-tests/Arcade.blend. Roughness stays 0.5.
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

BLOCK_MIN_X = -9.375 + 65 * 0.25
BLOCK_MAX_X = -9.375 + 74 * 0.25
CABINET_MAX_X = -9.375 + 65 * 0.25
WALL_MIN_X = -9.375 + 74 * 0.25
BLOCK_CENTER_X = (BLOCK_MIN_X + BLOCK_MAX_X) * 0.5


def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    world = bpy.data.worlds.new("Night")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.14, 0.10, 0.22, 1)
    bg.inputs[1].default_value = 0.9
    for engine in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try:
            scene.render.engine = engine
            break
        except TypeError:
            continue
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.film_transparent = False
    return scene


def material(name, color, emission=0.0, alpha=1.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    rgba = (color[0], color[1], color[2], alpha)
    bsdf.inputs["Base Color"].default_value = rgba
    bsdf.inputs["Roughness"].default_value = 0.5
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


def box(name, size, loc, mat, collection, bevel=0.015):
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, 0))
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.location = loc
    if bevel:
        mod = obj.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel
        mod.segments = 1
        mod.affect = "EDGES"
        bpy.ops.object.modifier_apply(modifier=mod.name)
    obj.data.materials.append(mat)
    return link(obj, collection)


def cylinder(name, radius, depth, loc, mat, collection, vertices=20):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=depth, location=(0, 0, 0))
    obj = bpy.context.active_object
    obj.name = name
    obj.location = loc
    obj.data.materials.append(mat)
    return link(obj, collection)


def sphere(name, radius, loc, mat, collection):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=radius, location=(0, 0, 0), segments=16, ring_count=8)
    obj = bpy.context.active_object
    obj.name = name
    obj.location = loc
    obj.data.materials.append(mat)
    return link(obj, collection)


def letters(name, text, size, loc, mat, collection, extrude=0.006):
    bpy.ops.object.text_add(location=(0, 0, 0))
    obj = bpy.context.active_object
    obj.name = name
    obj.location = loc
    obj.data.body = text
    obj.data.size = size
    obj.data.extrude = extrude
    obj.data.align_x = "CENTER"
    obj.data.align_y = "CENTER"
    obj.data.bevel_depth = 0.002
    bpy.ops.object.convert(target="MESH")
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


def shoot(scene, path, location, look, lens=40):
    cam_data = bpy.data.cameras.new("Shot")
    cam_data.lens = lens
    cam = bpy.data.objects.new("Shot", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.location = location
    direction = Vector(look) - Vector(location)
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam, do_unlink=True)
    bpy.data.cameras.remove(cam_data)


def hide(objects, hidden):
    for obj in objects:
        obj.hide_render = hidden
        obj.hide_set(hidden)


def build_booth(collection):
    navy = material("Enclosure", NAVY)
    plum = material("Back", PLUM)
    plum_lt = material("Cushion", PLUM_LT)
    pink = material("Curtain", PINK)
    peach = material("Seat", PEACH)
    deck = material("Sofa frame", DECK)
    cream = material("Backdrop", CREAM)
    warm = material("Warm bulb", WARM, emission=6)
    sign = material("Header", PINK_LIT, emission=3)
    gold = material("Rod", GOLD)

    # Back shell sits in the rear of the alcove. Sides are short returns, not walls.
    box("Back", (1.72, 0.08, 2.88), (0, 0.74, 1.47), navy, collection, 0.02)
    box("Roof", (1.76, 0.78, 0.12), (0, 0.39, 2.89), navy, collection, 0.015)
    box("Return left", (0.08, 0.42, 2.76), (-0.96, 0.55, 1.44), navy, collection, 0.012)
    box("Return right", (0.08, 0.42, 2.76), (0.96, 0.55, 1.44), navy, collection, 0.012)
    box("Floor", (2.08, 1.60, 0.06), (0, 0, 0.03), deck, collection, 0.01)
    # A plain field behind a close face. Cream inside plum, no picture and no lettering.
    box("Backdrop", (1.28, 0.04, 1.55), (0, 0.68, 1.62), plum, collection, 0.01)
    box("Backdrop field", (1.02, 0.03, 1.22), (0, 0.655, 1.64), cream, collection, 0.008)
    box("Stool post", (0.14, 0.14, 0.78), (0, 0.18, 0.45), navy, collection, 0.004)
    cylinder("Stool seat", 0.30, 0.10, (0, 0.18, 0.91), peach, collection)
    # Curtains hang forward of the shell, gathered to each side. The middle stays open.
    cylinder("Curtain rod", 0.028, 1.96, (0, -0.62, 2.70), gold, collection)
    bpy.context.active_object.rotation_euler[1] = math.pi / 2
    for side, x0 in (("left", -1), ("right", 1)):
        for i, (x, y, tall) in enumerate(((0.91, -0.66, 2.42), (0.96, -0.58, 2.50), (0.99, -0.64, 2.36))):
            colour = pink if i % 2 == 0 else plum_lt
            box(f"Curtain {side} {i}", (0.09, 0.06, tall), (x0 * x, y, 2.62 - tall * 0.5), colour, collection, 0.004)
    sphere("Warm bulb", 0.08, (-0.52, 0.48, 2.38), warm, collection)
    letters("Hush", "HUSH", 0.16, (0, 0.66, 2.55), sign, collection)
    # The sign sits on the back, just under the roof, facing the camera.
    hush = collection.objects["Hush"]
    hush.rotation_euler = (math.pi / 2, 0, 0)

    light_data = bpy.data.lights.new("Warm light", "POINT")
    light_data.color = WARM[:3]
    light_data.energy = 80
    light = bpy.data.objects.new("Warm light", light_data)
    light.location = (-0.52, 0.48, 2.32)
    light_data.energy = 150
    collection.objects.link(light)
    return collection.objects["Warm light"]


def build_snack(collection):
    navy = material("Snack enclosure", NAVY)
    pink = material("Snack header", PINK)
    deck = material("Snack deck", DECK)
    cream = material("Snack tray", CREAM)
    warm = material("Snack slot glow", WARM, emission=3)
    sign = material("Snack sign", PINK_LIT, emission=3)
    gold = material("Snack button gold", GOLD)
    peach = material("Snack button peach", PEACH)
    teal = material("Snack button teal", TEAL)
    snacks = [
        material("Snack pink", PINK),
        material("Snack cyan", CYAN),
        material("Snack orange", ORANGE),
        material("Snack gold", GOLD),
        material("Snack peach", PEACH),
        material("Snack teal", TEAL),
        material("Snack plum", PLUM_LT),
        material("Snack cream", CREAM),
    ]

    # A shell, not a solid box, so the rows sit in the window instead of inside the mesh.
    box("Back", (1.56, 0.08, 2.08), (0, 0.43, 1.04), navy, collection, 0.012)
    box("Side left", (0.08, 0.70, 2.08), (-0.74, 0.04, 1.04), navy, collection, 0.008)
    box("Side right", (0.08, 0.70, 2.08), (0.74, 0.04, 1.04), navy, collection, 0.008)
    box("Top", (1.40, 0.70, 0.08), (0, 0.04, 2.04), navy, collection, 0.008)
    box("Bottom", (1.40, 0.70, 0.10), (0, 0.04, 0.05), navy, collection, 0.008)
    box("Header", (1.60, 0.10, 0.22), (0, -0.36, 2.19), pink, collection, 0.012)
    box("Case", (1.20, 0.04, 1.24), (0, 0.28, 1.28), material("Snack case", WALL), collection, 0.004)
    # The pane is a frame only. A solid pane hid the snacks in Eevee.
    box("Glass frame top", (1.28, 0.05, 0.05), (0, -0.37, 1.88), deck, collection, 0.004)
    box("Glass frame lower", (1.28, 0.05, 0.05), (0, -0.37, 0.68), deck, collection, 0.004)
    box("Glass frame left", (0.05, 0.05, 1.20), (-0.62, -0.37, 1.28), deck, collection, 0.004)
    box("Glass frame right", (0.05, 0.05, 1.20), (0.62, -0.37, 1.28), deck, collection, 0.004)
    for row, z in enumerate((1.62, 1.26, 0.90)):
        box(f"Shelf {row}", (1.10, 0.22, 0.03), (0, -0.22, z - 0.10), deck, collection, 0.003)
        for col in range(4):
            x = -0.40 + col * 0.27
            w = 0.18 + (col % 2) * 0.03
            h = 0.16 + (row % 2) * 0.04
            mat = snacks[(row * 4 + col) % len(snacks)]
            box(f"Snack {row} {col}", (w, 0.10, h), (x, -0.24, z), mat, collection, 0.004)
    box("Slot", (0.05, 0.03, 0.26), (0.74, -0.36, 1.22), deck, collection, 0.0)
    box("Slot mouth", (0.02, 0.02, 0.14), (0.74, -0.38, 1.22), warm, collection, 0.0)
    for i, (z, mat) in enumerate(((0.98, gold), (0.84, peach), (0.70, teal))):
        cylinder(f"Button {i}", 0.04, 0.03, (0.74, -0.38, z), mat, collection, 16)
        bpy.context.active_object.rotation_euler[0] = math.pi / 2
    # The tray sticks out of the front, under the glass. The whole machine stays about 1 deep.
    box("Tray floor", (1.02, 0.22, 0.04), (0, -0.42, 0.24), cream, collection, 0.006)
    box("Tray lip", (1.02, 0.04, 0.08), (0, -0.53, 0.28), peach, collection, 0.004)
    box("Tray side left", (0.04, 0.20, 0.08), (-0.50, -0.42, 0.28), navy, collection, 0.003)
    box("Tray side right", (0.04, 0.20, 0.08), (0.50, -0.42, 0.28), navy, collection, 0.003)
    letters("Nib", "NIB", 0.13, (0, -0.43, 2.19), sign, collection)
    nib = collection.objects["Nib"]
    nib.rotation_euler = (math.pi / 2, 0, 0)
    return None


def measure_cast():
    widest = ("", 0.0)
    print("CAST at scale 1.45")
    for path in sorted(REFERENCE.glob("*.glb")):
        bpy.ops.import_scene.gltf(filepath=str(path))
        meshes = [o for o in bpy.context.selected_objects if o.type == "MESH"]
        # Import selects the new nodes. Scale the root empty named like the file.
        root = next(o for o in bpy.data.objects if o.type == "EMPTY" and o.name == path.stem and o.parent is None)
        root.scale = (1.45, 1.45, 1.45)
        bpy.context.view_layer.update()
        span, lo, hi = size_of([o for o in bpy.data.objects if o.type == "MESH"])
        print(f"  {path.stem} {span.x:.3f} wide, {span.y:.3f} deep, {span.z:.3f} tall")
        if span.x > widest[1]:
            widest = (path.stem, span.x)
        bpy.data.objects.remove(root, do_unlink=True)
        for obj in list(bpy.data.objects):
            bpy.data.objects.remove(obj, do_unlink=True)
    return widest


def place_boo(seat):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=str(REFERENCE / "Boo.glb"))
    fresh_objs = [o for o in bpy.data.objects if o not in before]
    root = next(o for o in fresh_objs if o.type == "EMPTY" and o.name == "Boo" and o.parent is None)
    root.scale = (1.45, 1.45, 1.45)
    for obj in fresh_objs:
        if obj.name.startswith("Dot.011"):
            obj.hide_render = True
    bpy.context.view_layer.update()
    _, lo, _ = size_of([o for o in fresh_objs if o.type == "MESH" and not o.hide_render])
    root.location = Vector((0, 0.18, seat)) - Vector((0, 0, lo.z))
    # Keep him centered on the stool. The import origin is already centered in X.
    bpy.context.view_layer.update()
    span, lo, hi = size_of([o for o in fresh_objs if o.type == "MESH" and not o.hide_render])
    return fresh_objs, span, lo, hi


def main():
    EXPORT.mkdir(parents=True, exist_ok=True)
    PREVIEWS.mkdir(parents=True, exist_ok=True)
    scene = fresh()
    widest_name, widest = measure_cast()
    # measure_cast wipes objects, including the world assignment's scene state.
    scene = fresh()
    print(f"WIDEST {widest_name} {widest:.3f}")

    booth = bpy.data.collections.new("Photo booth")
    snack = bpy.data.collections.new("Snack machine")
    scene.collection.children.link(booth)
    scene.collection.children.link(snack)
    build_booth(booth)
    build_snack(snack)
    bpy.context.view_layer.update()

    booth_span, booth_lo, booth_hi = size_of(booth.objects)
    snack_span, snack_lo, snack_hi = size_of(snack.objects)
    print(f"BOOTH {booth_span.x:.3f} x {booth_span.y:.3f} x {booth_span.z:.3f}")
    print(f"SNACK {snack_span.x:.3f} x {snack_span.y:.3f} x {snack_span.z:.3f}")

    left = BLOCK_CENTER_X - booth_span.x * 0.5
    right = BLOCK_CENTER_X + booth_span.x * 0.5
    print(f"ROOM span X {left:.3f} to {right:.3f}, cabinet ends {CABINET_MAX_X:.3f}, wall at {WALL_MIN_X:.3f}")
    assert 2.00 <= booth_span.x <= 2.12, booth_span.x
    assert 1.55 <= booth_span.y <= 1.68, booth_span.y
    assert 2.90 <= booth_span.z <= 3.00, booth_span.z
    assert left > CABINET_MAX_X + 0.04, left
    assert right < WALL_MIN_X - 0.04, right
    assert 1.55 <= snack_span.x <= 1.68, snack_span.x
    assert 0.95 <= snack_span.y <= 1.12, snack_span.y
    assert 2.22 <= snack_span.z <= 2.40, snack_span.z

    folds = [o for o in booth.objects if o.type == "MESH" and (o.name.startswith("Curtain left") or o.name.startswith("Curtain right"))]
    def span_x(obj):
        xs = [(obj.matrix_world @ Vector(c)).x for c in obj.bound_box]
        return min(xs), max(xs)
    right = [span_x(o) for o in folds if o.location.x >= 0]
    left = [span_x(o) for o in folds if o.location.x < 0]
    opening = min(pair[0] for pair in right) - max(pair[1] for pair in left)
    print(f"CURTAIN OPENING {opening:.3f} widest cast {widest:.3f}")
    assert opening > widest + 0.04, (opening, widest)

    roof = booth.objects["Roof"]
    roof_underside = roof.location.z - roof.dimensions.z * 0.5
    boo_objs, boo_span, boo_lo, boo_hi = place_boo(0.96)
    print(f"BOO ON STOOL top {boo_hi.z:.3f} roof {roof_underside:.3f} wide {boo_span.x:.3f}")
    assert boo_hi.z < roof_underside - 0.05, (boo_hi.z, roof_underside)
    assert boo_span.x < opening, (boo_span.x, opening)

    # Fill light so the night background does not swallow the navy shell.
    key_data = bpy.data.lights.new("Key", "SUN")
    key_data.energy = 5.0
    key_data.color = (1, 0.84, 0.73)
    key = bpy.data.objects.new("Key", key_data)
    key.rotation_euler = (math.radians(48), math.radians(20), math.radians(32))
    scene.collection.objects.link(key)

    hide(snack.objects, True)
    hide(boo_objs, True)
    shoot(scene, PREVIEWS / "booth-front.png", (2.6, -5.2, 1.7), (0, 0.05, 1.35), 32)
    shoot(scene, PREVIEWS / "booth-close.png", (0.55, -2.4, 1.5), (0, 0.35, 1.5), 36)
    hide(boo_objs, False)
    shoot(scene, PREVIEWS / "booth-fit.png", (2.8, -5.0, 1.6), (0, 0.1, 1.3), 32)
    hide(boo_objs, True)
    hide(snack.objects, False)
    hide(booth.objects, True)
    shoot(scene, PREVIEWS / "snack-front.png", (1.8, -4.4, 1.3), (0, 0, 1.15), 34)
    shoot(scene, PREVIEWS / "snack-angle.png", (2.6, -3.6, 1.5), (0, 0, 1.1), 32)

    for obj in list(boo_objs) + [key]:
        bpy.data.objects.remove(obj, do_unlink=True)
    hide(booth.objects, False)
    hide(snack.objects, False)

    blend = ROOT / "ArcadeProps.blend"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend))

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

    export(booth, "PhotoBooth.glb")
    export(snack, "SnackMachine.glb")
    print("WROTE", blend)


if __name__ == "__main__":
    sys.exit(main() or 0)
