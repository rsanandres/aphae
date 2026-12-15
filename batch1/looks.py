from pathlib import Path
import bpy as b, sys

root = Path(__file__).resolve().parent
styles = root.parent / "design-tests/styles"
looks = ["Blocks", "Crystal", "Filament", "Opal", "Corduroy", "Lantern"]


def pendants(s):
    for i in [363, 364, 374, 375]:
        obj = list(s.objects)[i]
        assert obj.name.startswith(("Tube", "Globe"))
        obj.location.x += -1.18 if i < 370 else 1.12


for k, name in enumerate(looks + ["Night", "Paper", "Noir", "Pixel"]):
    if "--" in sys.argv and name not in sys.argv:
        continue
    b.ops.wm.open_mainfile(
        filepath=str(styles / ((name if k >= 6 else "Night") + ".blend"))
    )
    s = b.context.scene
    pendants(s)
    if k >= 6:
        if name != "Pixel":
            s.render.resolution_x, s.render.resolution_y = 1280, 720
        s.render.image_settings.file_format = "JPEG"
        s.render.image_settings.quality = 98
        s.render.filepath = str(root / (name + ".jpg"))
        b.ops.render.render(write_still=True)
        continue
    for i, o in enumerate(list(s.objects)):
        if o.type == "LIGHT":
            o.data.energy *= [1.45, 0.82, 1.1, 1.6, 1.65, 0.74][k]
            if k in (0, 4):
                o.data.color = (1, 0.85, 0.71)
        if o.type != "MESH":
            continue
        cast = 459 < i < 548
        shell = cast and i in [
            468,
            472,
            473,
            477,
            490,
            491,
            492,
            495,
            511,
            512,
            513,
            517,
            523,
            524,
            533,
            541,
            542,
            544,
            546,
        ]
        if not shell and (cast or i >= 548):
            continue
        if not o.active_material:
            continue
        m = o.active_material.copy()
        o.active_material = m
        n = m.node_tree.nodes
        p = next((a for a in n if a.type == "BSDF_PRINCIPLED"), None)
        if not p:
            continue
        c = p.inputs["Base Color"].default_value
        if not cast:
            gray = sum(c[:3]) / 3
            for j in range(3):
                c[j] = (
                    c[j] * (1 - [0.25, 0.68, 0.7, 0.55, 0.18, 0.85][k])
                    + gray * [0.24, 0.67, 0.61, 0.7, 0.2, 0.7][k]
                ) * [
                    (1, 0.8, 0.6),
                    (0.4, 0.72, 1),
                    (0.32, 0.55, 0.53),
                    (0.95, 1, 1),
                    (1, 0.67, 0.64),
                    (0.21, 0.2, 0.4),
                ][k][j]
            continue
        o.data = o.data.copy()
        p.inputs["Roughness"].default_value = [0.38, 0.24, 0.36, 0.12, 0.93, 0.4][k]
        if k == 0:
            o.scale.y *= 0.84
            for v in o.data.vertices:
                for j, x in enumerate(v.co):
                    r = o.dimensions[j] / 2
                    if r:
                        v.co[j] = x * (abs(x / r) + 0.001) ** (-0.64)
        if i == 491 and k in [1, 2]:
            bevel = o.modifiers[0]
            bevel.segments = 1 if k == 1 else 5
            bevel.width = 0.24
            p.inputs["Metallic"].default_value = 0.25
            continue
        if k == 1:
            for f in o.data.polygons:
                f.use_smooth = False
            if len(o.data.vertices) > 100:
                o.modifiers.clear()
                o.modifiers.new("Cut", "DECIMATE").ratio = 0.3
            p.inputs["Metallic"].default_value = 0.47
        if k == 5:
            edge = n.new("ShaderNodeLayerWeight")
            ramp = n.new("ShaderNodeValToRGB")
            ramp.color_ramp.elements[0].position = 0.16
            ramp.color_ramp.elements[1].position = 0.24
            ramp.color_ramp.elements[1].color = (*c[:3], 1)
            m.node_tree.links.new(edge.outputs["Facing"], ramp.inputs[0])
            m.node_tree.links.new(ramp.outputs[0], p.inputs["Emission Color"])
            p.inputs["Emission Strength"].default_value = 2
            for j in range(3):
                c[j] *= 0.78
        if k == 2:
            wire = o.copy()
            wire.data = o.data.copy()
            s.collection.objects.link(wire)
            wire.modifiers.clear()
            w = wire.modifiers.new("Cage", "WIREFRAME")
            w.thickness = 0.035
            w.use_even_offset = False
            o.scale *= 0.85
            p.inputs["Metallic"].default_value = 0.72
        if k == 3:
            p.inputs["Transmission Weight"].default_value = 0.63
            p.inputs["Coat Weight"].default_value = 1
            p.inputs["IOR"].default_value = 1.34
        if k == 4:
            p.inputs["Sheen Weight"].default_value = 0.55
            for v in o.data.vertices:
                v.co.x *= 1.14
            a = n.new("ShaderNodeTexWave")
            a.inputs["Scale"].default_value = 6
            d = n.new("ShaderNodeBump")
            d.inputs["Strength"].default_value = 0.65
            d.inputs["Distance"].default_value = 0.08
            m.node_tree.links.new(a.outputs[0], d.inputs["Height"])
            m.node_tree.links.new(d.outputs[0], p.inputs["Normal"])
    s.render.resolution_x, s.render.resolution_y, s.render.resolution_percentage = (
        1280,
        720,
        100,
    )
    s.cycles.samples = 9
    s.cycles.use_denoising = True
    s.render.image_settings.file_format = "JPEG"
    s.render.image_settings.quality = 94
    s.render.filepath = str(root / (name + ".jpg"))
    b.ops.render.render(write_still=True)
