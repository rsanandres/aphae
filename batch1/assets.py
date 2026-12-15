import bpy as b, math, sys, csv
from pathlib import Path
from mathutils import Vector

root = Path(__file__).resolve().parent
tmp = root / "proof"
tmp.mkdir(exist_ok=True)
ops = b.ops
cast = "Pip Mona Dot Peel Boo Fern Rusk Sola Inky".split()
moods = "Happy Angry Sad Shocked Smug InLove".split()
props = "Booth Camera Softbox Workdesk Monitor Kettle Fridge Sofa CoffeeTable Lectern MicStand Stool Speaker Island Mixer Mug Spotlight Toaster Lamp Chair Bookshelf Plant Slate DirectorChair Curtain".split()
ink, cream, gold, red, teal, blue, wood, pink = (
    "202037 fff4d6 ffb638 ed4951 228784 558adc ad5940 ff92a1".split()
)


def reset():
    ops.wm.read_factory_settings(use_empty=True)


def part(c, x, y, z, w, d, h, t="box", angle=0):
    if t == "ball":
        ops.mesh.primitive_uv_sphere_add(
            segments=10 if w < 0.3 else 20, ring_count=6 if w < 0.3 else 12, radius=0.5
        )
    elif t == "round":
        ops.mesh.primitive_cylinder_add(vertices=24, radius=0.5, depth=1)
    elif t == "tip":
        ops.mesh.primitive_cone_add(vertices=24, radius1=0.5, depth=1)
    else:
        ops.mesh.primitive_cube_add(size=1)
    a = b.context.object
    a.scale = (w, d, h)
    ops.object.transform_apply(location=False, rotation=False, scale=True)
    if t == "ball":
        ops.object.shade_smooth()
    else:
        mod = a.modifiers.new("Edge", "BEVEL")
        mod.width = min(0.065, min(w, d, h) * 0.21)
        mod.segments = 3
        ops.object.modifier_apply(modifier=mod.name)
    a.location = x, y, z
    a.rotation_euler.y = angle
    m = b.data.materials.get(c) or b.data.materials.new(c)
    m.diffuse_color = [(x / 255) ** 2.2 for x in bytes.fromhex(c)] + [1]
    m.use_nodes = True
    shader = m.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = m.diffuse_color
    shader.inputs["Roughness"].default_value = 0.43
    a.data.materials.append(m)
    return a


def ball(c, x, z, w, h=None, y=0, d=None, r=0):
    return part(c, x, y, z, w, d or w, h or w, "ball", r)


def group(name):
    ops.object.select_all(action="DESELECT")
    for a in b.context.scene.objects:
        if a.name.startswith(("Cube", "Sphere", "Cylinder", "Cone", "Torus")):
            a.select_set(True)
    ops.object.join()
    # The active part supplies the joined axes. Bake them before centering the pivot.
    ops.object.transform_apply(location=False, rotation=True, scale=False)
    ops.object.origin_set(type="ORIGIN_CURSOR")
    b.context.object.name = name
    return b.context.object


def actor(i):
    skin = [
        "90cf47",
        "f48232",
        "89b9eb",
        "ffcf35",
        cream,
        "65cfad",
        "bb6036",
        gold,
        "a78de4",
    ][i]
    coat = ["533883", teal, blue, gold, cream, red, cream, teal, ink][i]
    for j in [-1, 1]:
        ball(ink if i != 4 else cream, j * 0.2, 0.104, 0.32, 0.208, -0.06, 0.43)
        part(coat, j * 0.2, 0, 0.27, 0.16, 0.16, 0.32, "round")
        ball(coat, j * 0.398, 0.63, 0.22, 0.48, 0, 0.27, -j * 0.28)
        ball(cream, j * 0.46, 0.44, 0.205)
    part(coat, 0, 0, 0.61, 0.79, 0.62, 0.69, "round" if i != 4 else "box")
    if i in [0, 1, 2]:
        for j in [-1, 1]:
            ball(red, j * 0.104, 0.83, 0.24, 0.155, -0.32, 0.12, j * 0.3)
        ball(gold, 0, 0.83, 0.11, y=-0.389)
    else:
        for z in [0.52, 0.69]:
            ball(ink, 0, z, 0.072, y=-0.315)
    if i in [3, 6]:
        part(skin, 0, 0, 1.34, 0.94, 0.73, 1.03 if i == 3 else 0.88)
    else:
        ball(skin, 0, 1.31, 1.17, 1.02, 0, 0.82)
    for j in [-1, 1]:
        if i == 0:
            ball(skin, j * 0.36, 1.61, 0.49)
        if i == 1:
            part(skin, j * 0.39, 0, 1.76, 0.44, 0.36, 0.56, "tip", j * 0.26)
            part(pink, j * 0.39, -0.09, 1.76, 0.28, 0.24, 0.39, "tip", j * 0.26)
        if i == 5:
            ball(teal, j * 0.19, 1.91, 0.29, 0.69, 0, 0.21, j * 0.68)
        if i == 6:
            ball(wood, j * 0.44, 1.72, 0.42)
        if i == 7:
            for z in [1.12, 1.46, 1.79]:
                ball(
                    red,
                    j * (0.52 if z < 1.7 else 0.31),
                    z,
                    0.33,
                    0.48,
                    0.07,
                    0.23,
                    j * 0.8,
                )
        if i == 8:
            for x in [0.19, 0.46]:
                ball(skin, j * x, 0.26, 0.32, 0.52, -0.21, 0.35, j * 0.45)
    if i == 2:
        for z, w, h, c in [
            (1.75, 1.33, 0.09, ink),
            (1.91, 0.85, 0.33, ink),
            (1.85, 0.87, 0.09, red),
        ]:
            part(c, 0, 0, z, w, w, h, "round")
        ball(gold, 0, 1.29, 0.26, 0.115, -0.46, 0.23)
    if i == 3:
        part(wood, 0.12, 0, 2.04, 0.17, 0.17, 0.29, "round", 0.4)
    if i == 4:
        part(cream, 0, 0, 0.68, 1.12, 0.82, 1.15, "round")
        for j in range(-2, 3):
            ball(cream, j * 0.199, 0.16, 0.266, 0.32, -0.19, 0.34)
    if i == 3:
        ball(gold, 0, 1.77, 0.92, 0.46, 0, 0.68)
        ball(gold, 0.33, 1.85, 0.22, 0.39, 0, 0.29, 0.65)
    if i == 6:
        part(red, 0, 0, 0.86, 0.91, 0.77, 0.15)
    if i == 7:
        ball(red, 0, 1.88, 0.32, 0.48)
    if i == 8:
        ball(teal, 0, 1.74, 1, 0.45, 0, 0.83)
        ball(gold, 0.09, 1.97, 0.15)
    part(skin, 0, -0.297, 1.302, 0.852, 0.249, 0.662)
    group("Body")
    for e, name in enumerate(moods):

        def mark(c, x, z, w, h, r=0, y=-0.438):
            ball(c, x, z, w, h, y, 0.083, r)

        for j in [-1, 1]:
            x = j * 0.207
            if i == 2:
                mark(ink, x, 1.43, 0.392, 0.287, y=-0.413)
            eye = cream if i == 2 else ink
            if e == 5:
                for a in [-1, 1]:
                    mark("e61e49", x + a * 0.047, 1.42, 0.14, 0.24, a * 0.59)
            else:
                mark(
                    eye,
                    x + (0.033 if e == 4 else 0),
                    1.416,
                    0.115,
                    [0.16, 0.123, 0.125, 0.219, 0.055, 0.1][e],
                    j * 0.15,
                )
                if e in [1, 2, 4]:
                    mark(
                        eye,
                        x,
                        1.527 + (0.054 * j if e == 4 else 0),
                        0.245,
                        0.059,
                        j * [-0.0, -0.46, 0.44, 0, 0.16, 0][e],
                    )
            mark(pink, j * 0.343, 1.22, 0.14, 0.067, y=-0.423)
        if e == 3:
            mark(ink, 0, 1.105, 0.189, 0.229)
        else:
            for a in range(-6, 7):
                u = a / 6
                mark(
                    ink,
                    u * 0.163,
                    1.114
                    + (
                        0.083 * u * u
                        if e in [0, 5]
                        else -0.055 * u * u
                        if e in [1, 2]
                        else 0.056 * u
                    ),
                    0.061,
                    0.061,
                )
        group(name).scale = (1,) * 3 if not e else (0,) * 3


def prop(i):
    p = part

    def stand(h):
        p(ink, 0, 0, 0.045, 0.66, 0.66, 0.09, "round")
        p(gold, 0, 0, h / 2, 0.068, 0.068, h, "round")

    def legs(w, d, h):
        for x in [-w, w]:
            for y in [-d, d]:
                p(wood, x, y, h / 2, 0.09, 0.09, h)

    if i in (0, 24):
        w = 2.3 if i == 0 else 3.4
        p(ink, 0, 0, 0.07, w, 2.78 if not i else 0.6, 0.14)
        for j in range(17):
            p(
                red if j % 2 else "aa2449",
                (j - 8) * w / 18,
                1.12 if not i else 0,
                1.35,
                w / 13,
                0.32,
                2.5,
                "round",
            )
        p(gold, 0, 1.08 if not i else 0, 2.56, w, 0.44, 0.12)
        if not i:
            # Leave 1.64 units of clear standing room ahead of the bench.
            p(red, 0, 0.65, 0.42, 1.59, 0.8, 0.59)
            p(pink, 0, 0.92, 1, 1.56, 0.36, 0.83)
            for j in [-1, 1]:
                p(ink, j * 0.99, 0, 1.35, 0.26, 2.72, 2.55)
            p(ink, 0, 0, 2.58, w, 2.8, 0.2)
            p(red, 0, -1.41, 2.58, 0.57, 0.07, 0.12)
    if i in (1, 2, 16):
        stand(1.55)
        if i == 2:
            p(ink, 0, 0, 1.65, 1, 0.34, 1.22)
            p(cream, 0, -0.18, 1.65, 0.91, 0.08, 1.13)
        else:
            p(ink, 0, 0, 1.56, 0.59, 0.71, 0.51, "round" if i == 16 else "box")
            for y, w, c in [
                (-0.36, 0.41, wood),
                (-0.44, 0.34, ink),
                (-0.49, 0.26, blue if i == 1 else gold),
            ]:
                p(c, 0, y, 1.56, w, w, 0.13, "round").rotation_euler.x = 1.571
            if i == 1:
                p(red, 0.2, -0.2, 1.83, 0.13, 0.13, 0.1)
    if i in (3, 8, 13):
        h = [0.78, 0.45, 0.66][(3, 8, 13).index(i)]
        legs(0.79, 0.32, h)
        p(cream, 0, 0, h, 1.84, 0.87, 0.12)
        if i == 3:
            p(teal, -0.55, 0, 0.42, 0.59, 0.68, 0.64)
        if i == 13:
            p(teal, 0, 0, 0.33, 1.62, 0.67, 0.66)
        if i != 8:
            for z in [0.25, 0.49]:
                p(gold, -0.55, -0.35, z, 0.23, 0.07, 0.06)
    if i == 4:
        stand(0.55)
        p(ink, 0, 0, 0.53, 1.03, 0.09, 0.61)
        p(blue, 0, -0.05, 0.53, 0.95, 0.03, 0.53)
    if i in (5, 15):
        p(teal, 0, 0, 0.16, 0.37, 0.37, 0.32, "round")
        if i == 5:
            p(cream, 0, 0, 0.319, 0.33, 0.33, 0.025, "round")
        else:
            p("341d18", 0, 0, 0.322, 0.342, 0.342, 0.012, "round")
            ops.mesh.primitive_torus_add(
                major_radius=0.16,
                minor_radius=0.025,
                major_segments=32,
                minor_segments=10,
                location=(0, 0, 0.337),
            )
            b.context.object.data.materials.append(b.data.materials[teal])
            ops.object.shade_smooth()
        for z in [0.09, 0.26]:
            p(teal, 0.205, 0, z, 0.17, 0.05, 0.05)
        p(teal, 0.28, 0, 0.175, 0.05, 0.061, 0.2)
        if i == 5:
            p(gold, -0.19, 0, 0.24, 0.1, 0.11, 0.24, "round", -0.67)
            ball(ink, 0, 0.36, 0.09)
    if i == 6:
        p(cream, 0, 0, 1, 0.94, 0.86, 2)
        for z, h in [(0.69, 1.35), (1.69, 0.59)]:
            p(teal, 0, -0.46, z, 0.94, 0.18, h)
            p(gold, -0.34, -0.56, z, 0.065, 0.1, 0.38)
    if i in (7, 19, 23):
        w = 2.25 if i == 7 else 0.78
        legs(w / 2 - 0.09, 0.29, 0.43)
        p(teal, 0, 0, 0.44, w - 0.02 if i == 7 else w, 0.83, 0.22)
        p(teal, 0, 0.33, 0.8, w - 0.04, 0.15, 0.77)
        if i == 7:
            for x in [-1, 1]:
                p(teal, x, 0, 0.6, 0.25, 0.87, 0.47)
                p(gold, x * 0.62, 0, 0.74, 0.51, 0.24, 0.51, "box", x * 0.22)
        if i == 23:
            for x in [-0.34, 0.34]:
                p(gold, x, 0, 0.58, 0.07, 0.69, 0.33)
            p(cream, 0, 0.23, 0.97, 0.52, 0.04, 0.11)
    if i in (9, 10, 11, 18):
        stand(1 if i == 9 else {10: 1.55, 11: 0.66, 18: 1.38}[i])
        if i == 9:
            p(wood, 0, 0, 0.54, 0.57, 0.4, 1.08)
            p(ink, 0, 0, 1.08, 0.82, 0.59, 0.1)
            ball(gold, 0, 0.75, 0.27, y=-0.2)
        if i == 10:
            # Suspended grille with a two-sided yoke and three grille bars.
            p(ink, 0, 0, 1.53, 0.42, 0.11, 0.085)
            for side in (-1, 1):
                p(ink, side * 0.18, 0, 1.63, 0.065, 0.095, 0.26)
                p(gold, side * 0.15, 0, 1.71, 0.12, 0.09, 0.085)
            p(ink, 0, 0, 1.73, 0.25, 0.2, 0.32)
            for z in (1.66, 1.73, 1.80):
                p(cream, 0, -0.1, z, 0.17, 0.018, 0.023)
        if i == 11:
            p(red, 0, 0, 0.69, 0.65, 0.65, 0.19, "round")
        if i == 18:
            p(gold, 0, 0, 1.51, 0.79, 0.79, 0.54, "round")
    if i == 12:
        p(ink, 0, 0, 0.59, 0.68, 0.56, 1.18)
        for z, w in [(0.36, 0.53), (0.91, 0.31)]:
            for y, c, t in [(-0.29, blue, 1), (-0.33, ink, 0.78), (-0.36, gold, 0.34)]:
                p(c, 0, y, z, w * t, w * t, 0.06, "round").rotation_euler.x = 1.571
    if i == 14:
        p(ink, 0, 0, 0.08, 1.1, 0.69, 0.16)
        for j in range(8):
            x = (j - 3.5) * 0.124
            p(cream, x, 0, 0.16, 0.018, 0.46, 0.015)
            p(red if j < 2 else gold, x, 0.11 * math.sin(j), 0.191, 0.08, 0.11, 0.06)
    if i == 17:
        p(red, 0, 0, 0.16, 0.53, 0.39, 0.32)
        for y in [-0.08, 0.08]:
            p(ink, 0, y, 0.32, 0.39, 0.045, 0.01)
        ball(gold, 0.26, 0.16, 0.09)
    if i == 20:
        for x in [-0.65, 0.65]:
            p(wood, x, 0, 0.9, 0.1, 0.48, 1.8)
        for z in [0.08, 0.61, 1.14, 1.67]:
            p(wood, 0, 0, z, 1.3, 0.47, 0.09)
            if z < 1.6:
                for j, c in enumerate([ink, gold, red, teal, blue, cream, red]):
                    h = 0.34 + 0.06 * math.cos(j + z)
                    p(c, -0.52 + j * 0.15, 0, z + 0.045 + h / 2, 0.141, 0.33, h)
    if i == 21:
        p(wood, 0, 0, 0.235, 0.56, 0.56, 0.47, "round")
        for j in range(-3, 4):
            ball(
                teal if j % 2 else "76b842",
                j * 0.073,
                0.78 - abs(j) * 0.05,
                0.22,
                1,
                j * 0.045,
                0.23,
                j * 0.31,
            )
    if i == 22:
        p(ink, 0, 0, 0.29, 0.83, 0.09, 0.58)
        for j in range(5):
            p(cream, (j - 2) * 0.155, -0.05, 0.51, 0.08, 0.02, 0.11, "box", 0.42)
        for z in [0.13, 0.29]:
            p(cream, 0, -0.05, z, 0.67, 0.02, 0.019)
    obj = group(props[i])
    if i == 15:
        obj.scale = (0.55,) * 3
        ops.object.transform_apply(location=False, rotation=False, scale=True)


def light(loc, power):
    ops.object.light_add(type="AREA", location=loc)
    l = b.context.object
    l.data.energy = power
    l.data.size = 4
    l.rotation_euler = (-Vector(loc)).to_track_quat("-Z", "Y").to_euler()


def proof(name, f, human):
    reset()
    ops.import_scene.gltf(filepath=str(f))
    s = b.context.scene
    meshes = list(s.objects)
    tris = sum(len(o.data.loop_triangles) for o in meshes)
    if human:
        assert b.data.objects["Happy"].scale.x > 0.99
    s.render.engine = "CYCLES"
    s.cycles.samples = 5
    s.cycles.use_denoising = True
    s.render.film_transparent = True
    s.render.resolution_x = s.render.resolution_y = 360
    s.render.resolution_percentage = 100
    s.world = b.data.worlds.new("Studio")
    s.world.color = (0.56,) * 3
    light((-3, -4, 5), 420)
    light((2, 2, 4), 490)
    ops.object.camera_add()
    cam = s.camera = b.context.object
    cam.data.type = "ORTHO"
    for mood in moods if human else [""]:
        if human:
            for key in moods:
                b.data.objects[key].scale = (int(key == mood),) * 3
            b.context.view_layer.update()
            assert sum(o.scale.x for o in meshes) == 2
        pts = [
            o.matrix_world @ v.co for o in meshes if o.scale.x for v in o.data.vertices
        ]
        low = Vector(map(min, zip(*pts)))
        high = Vector(map(max, zip(*pts)))
        size = high - low
        assert abs(low.z) < 0.002 and max(size) < 4 and min(size) > 0.03, (
            name,
            low,
            size,
        )
        axis = Vector((0.55, -8, 1.12) if human else (4, -8, 4))
        cam.rotation_euler = (-axis).to_track_quat("-Z", "Y").to_euler()
        inv = cam.rotation_euler.to_matrix().inverted()
        uv = [inv @ v for v in pts]
        a = Vector(map(min, zip(*uv)))
        d = Vector(map(max, zip(*uv)))
        cam.location = axis + inv.inverted() @ ((a + d) / 2)
        cam.data.ortho_scale = max((d - a)[:2]) * 1.085
        s.render.filepath = str(tmp / (name + mood + ".png"))
        ops.render.render(write_still=True)
    return [name, tris, *[round(x, 3) for x in size], f.stat().st_size]


with (root / "inventory.csv").open("w") as out:
    report = csv.writer(out, lineterminator="\n")
    report.writerow(["asset", "triangles", "width", "depth", "height", "bytes"])
    for name in cast + props:
        reset()
        f = root / (name + ".glb")
        if name in cast:
            actor(cast.index(name))
        else:
            prop(props.index(name))
        ops.export_scene.gltf(filepath=str(f), export_format="GLB")
        report.writerow(proof(name, f, name in cast))
        out.flush()
