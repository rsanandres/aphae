"""Extract the original Night cast into editable independent rigid-part actors.
Run: blender -b --python-exit-code 1 -P unity/Tools/velvet-cast/export_cast.py
Gallery sources and exports are never written.
"""
from pathlib import Path
import math
import bpy
import bmesh
from mathutils import Vector, Matrix
ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / 'Tools/design-tests/styles/Night.blend'
OUT = ROOT / 'Assets/Resources/Characters'
CAST = {'Pip': 'clara', 'Mona': 'dave', 'Dot': 'bob', 'Peel': 'emma', 'Boo': 'alice'}
# Explicit memberships preserve all authored face/accessory meshes, without a skeleton.
GROUPS = {
 'Pip': {'ArmLeft':['Tube.006','Dot'], 'ArmRight':['Tube.008','Dot.001'], 'LegLeft':['Tube.005','Loafer'], 'LegRight':['Tube.007','Loafer.001'], 'Head':['Cheeks','Blush','Blush.001','Eye','Eye.001','Dot.003','Dot.004','Dot.005','Dot.006','Tongue','Big note']},
 'Mona': {'ArmLeft':['Tube.013','Paw'], 'ArmRight':['Tube.014','Paw.001'], 'Head':['Skull','Ear','Ear.001','Eye.002','Eye.003','Pupil','Pupil.001','Frown','Frown.001','Muzzle','Muzzle.001','Dot.007']},
 'Dot': {'ArmLeft':['Wing'], 'ArmRight':['Wing.001'], 'LegLeft':['Feet'], 'LegRight':['Feet.001'], 'Head':['Head.001','Beak','Bridge','Crown','Hat','Ribbon','Shades','Shades.001','Tube.015','Tube.016']},
 'Peel': {'ArmLeft':['Tube.017','Dot.009'], 'ArmRight':['Tube.018','Dot.010'], 'LegLeft':['Boot'], 'LegRight':['Boot.001'], 'Head':['Eye.004','Eye.005','Pupil.002','Pupil.003','Gasp','Tube.019']},
 'Boo': {'ArmLeft':['Hand'], 'ArmRight':['Hand.001'], 'Head':['Eye.006','Eye.007','Mouth']},
}
def recenter_exported_origin(path, node_name):
 """The glTF export splits some vertices, and that average is no longer the origin.
 Move the drift onto the node. Every point of the surface stays where it is."""
 import json, struct
 path = Path(path)
 data = bytearray(path.read_bytes())
 off = 12
 json_len, json_type = struct.unpack_from('<II', data, off)
 doc = json.loads(data[off + 8:off + 8 + json_len])
 off = off + 8 + json_len
 bin_len, bin_type = struct.unpack_from('<II', data, off)
 blob = data[off + 8:off + 8 + bin_len]
 node = next(n for n in doc['nodes'] if n.get('name') == node_name)
 prim = doc['meshes'][node['mesh']]['primitives'][0]
 acc = doc['accessors'][prim['attributes']['POSITION']]
 view = doc['bufferViews'][acc['bufferView']]
 start = view.get('byteOffset', 0) + acc.get('byteOffset', 0)
 count = acc['count']
 sx = sy = sz = 0.0
 for i in range(count):
  x, y, z = struct.unpack_from('<fff', blob, start + i * 12)
  sx += x; sy += y; sz += z
 drift = (sx / count, sy / count, sz / count)
 if drift[0] ** 2 + drift[1] ** 2 + drift[2] ** 2 < 1e-8:
  return
 lo = [1e9, 1e9, 1e9]
 hi = [-1e9, -1e9, -1e9]
 for i in range(count):
  x, y, z = struct.unpack_from('<fff', blob, start + i * 12)
  shifted = (x - drift[0], y - drift[1], z - drift[2])
  struct.pack_into('<fff', blob, start + i * 12, *shifted)
  for axis in range(3):
   lo[axis] = min(lo[axis], shifted[axis])
   hi[axis] = max(hi[axis], shifted[axis])
 acc['min'], acc['max'] = lo, hi
 node['translation'] = [node.get('translation', [0, 0, 0])[axis] + drift[axis] for axis in range(3)]
 text = json.dumps(doc, separators=(',', ':')).encode()
 while len(text) % 4: text += b' '
 total = 12 + 8 + len(text) + 8 + len(blob)
 out = struct.pack('<III', 0x46546C67, 2, total)
 out += struct.pack('<II', len(text), json_type) + text
 out += struct.pack('<II', len(blob), bin_type) + blob
 path.write_bytes(out)
def weld_boo(parts):
 """One sheet: the straight body, the round dome, and no rim where they used to cross."""
 sheet = next(o for o in parts if o.name == 'Sheet')
 dome = next(o for o in parts if o.name == 'Dot.011')
 def world(o):
  return [o.matrix_world @ v.co for v in o.data.vertices]
 dome_vs, sheet_vs = world(dome), world(sheet)
 center = sum(dome_vs, Vector()) / len(dome_vs)
 radius = sum((v - center).length for v in dome_vs) / len(dome_vs)
 bottom = [v for v in sheet_vs if v.z < 0.05]
 top = [v for v in sheet_vs if v.z > 0.7]
 z_bottom = sum(v.z for v in bottom) / len(bottom)
 r_bottom = sum(math.hypot(v.x, v.y) for v in bottom) / len(bottom)
 z_top = sum(v.z for v in top) / len(top)
 r_top = sum(math.hypot(v.x, v.y) for v in top) / len(top)
 z_crown = max(v.z for v in dome_vs)
 def r_line(z):
  return r_bottom + (r_top - r_bottom) * ((z - z_bottom) / (z_top - z_bottom))
 def r_sphere(z):
  inside = radius * radius - (z - center.z) ** 2
  return math.sqrt(inside) if inside > 0 else 0.0
 def slope_sphere(z):
  r = r_sphere(z)
  return 0.0 if r < 1e-6 else -(z - center.z) / r
 cross = z_top
 z = z_bottom
 while z < z_top:
  if r_sphere(z) >= r_line(z) - 1e-4:
   cross = z
   break
  z += (z_crown - z_bottom) / 80
 z0, z1 = cross - 0.09, min(z_crown - 0.02, cross + 0.11)
 r0, s0 = r_line(z0), (r_top - r_bottom) / (z_top - z_bottom)
 r1, s1 = r_sphere(z1), slope_sphere(z1)
 a1 = -(radius * radius) / (r1 ** 3)
 span = z1 - z0
 def radius_at(z):
  if z <= z0: return r_line(z)
  if z >= z1: return r_sphere(z)
  t = (z - z0) / span
  t2, t3, t4, t5 = t*t, t**3, t**4, t**5
  return ((1 - 10*t3 + 15*t4 - 6*t5) * r0
   + (t - 6*t3 + 8*t4 - 3*t5) * span * s0
   + (10*t3 - 15*t4 + 6*t5) * r1
   + (-4*t3 + 7*t4 - 3*t5) * span * s1
   + (0.5*t3 - t4 + 0.5*t5) * span*span * a1)
 steps, segs, count = 48, 64, 36
 pts = [(z_bottom + (z_crown - z_bottom) * i / steps, max(radius_at(z_bottom + (z_crown - z_bottom) * i / steps), 0.0)) for i in range(steps + 1)]
 lengths = [0.0]
 for i in range(1, len(pts)):
  lengths.append(lengths[-1] + math.hypot(pts[i][0] - pts[i-1][0], pts[i][1] - pts[i-1][1]))
 rings = []
 for i in range(count):
  dist = lengths[-1] * i / count
  for j in range(1, len(lengths)):
   if lengths[j] >= dist or j == len(lengths) - 1:
    t = 0.0 if lengths[j] == lengths[j-1] else (dist - lengths[j-1]) / (lengths[j] - lengths[j-1])
    rings.append((pts[j-1][0] + (pts[j][0] - pts[j-1][0]) * t, pts[j-1][1] + (pts[j][1] - pts[j-1][1]) * t))
    break
 mesh = bpy.data.meshes.new('Sheet')
 bm = bmesh.new()
 cols = []
 for z, r in rings:
  cols.append([bm.verts.new((r * math.cos(2 * math.pi * s / segs), r * math.sin(2 * math.pi * s / segs), z)) for s in range(segs)])
 pole, hub = bm.verts.new((0.0, 0.0, z_crown)), bm.verts.new((0.0, 0.0, z_bottom))
 for s in range(segs):
  bm.faces.new((hub, cols[0][(s + 1) % segs], cols[0][s]))
 for i in range(len(cols) - 1):
  for s in range(segs):
   n = (s + 1) % segs
   bm.faces.new((cols[i][s], cols[i][n], cols[i+1][n], cols[i+1][s]))
 for s in range(segs):
  bm.faces.new((cols[-1][s], cols[-1][(s + 1) % segs], pole))
 bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
 for face in bm.faces: face.smooth = True
 bm.to_mesh(mesh)
 bm.free()
 centroid = sum((Vector(v.co) for v in mesh.vertices), Vector()) / len(mesh.vertices)
 mesh.transform(Matrix.Translation(-centroid))
 mesh.materials.append(sheet.data.materials[0])
 old = sheet.data
 sheet.data = mesh
 sheet.matrix_world = Matrix.Translation(centroid)
 if old.users == 0: bpy.data.meshes.remove(old)
 parts = [o for o in parts if o is not dome]
 bpy.data.objects.remove(dome, do_unlink=True)
 return parts
for name, agent in CAST.items():
 bpy.ops.wm.open_mainfile(filepath=str(SOURCE))
 actor = next(o for o in bpy.context.scene.objects if o.type=='EMPTY' and o.name.startswith(name+' '))
 parts = list(actor.children)
 if name == 'Pip':
  notes = ['Note','Note.001','Tube.009','Tube.010','Tube.011','Tube.012']
  parts = [o for o in parts if o.name not in notes]
 # Bake into actor-local coordinates; no scenery offset survives extraction.
 for o in parts:
  matrix = actor.matrix_world.inverted() @ o.matrix_world
  o.parent = None
  o.matrix_world = matrix
 for o in list(bpy.data.objects):
  if o not in parts: bpy.data.objects.remove(o, do_unlink=True)
 bpy.context.view_layer.update()
 low = min((o.matrix_world @ Vector(v)).z for o in parts for v in o.bound_box)
 high = max((o.matrix_world @ Vector(v)).z for o in parts for v in o.bound_box)
 scale = 1.15/(high-low)
 # Blender -Y face exports to Unity +Z. Transform mesh data, not object scales.
 for o in parts:
  o.data = o.data.copy()
  o.data.transform(Matrix.Scale(scale,4) @ Matrix.Translation((0,0,-low)) @ o.matrix_world)
  center = sum((v.co for v in o.data.vertices), Vector()) / len(o.data.vertices)
  o.data.transform(Matrix.Translation(-center))
  o.matrix_world = Matrix.Translation(center)
 if name == 'Boo':
  parts = weld_boo(parts)
 def empty(n, parent=None, at=(0,0,0)):
  o=bpy.data.objects.new(n,None); bpy.context.scene.collection.objects.link(o)
  o.parent=parent; o.location=at
  return o
 root=empty(name)
 body=empty('Body',root)
 def bounds(objects):
  return [o.matrix_world @ v.co for o in objects for v in o.data.vertices]
 # Mona's skull mesh is already named Head. Rename it before the pivot, or glTF
 # keeps the mesh as Head and exports the pivot as Head.001. A look then turns
 # the skull and leaves the eyes, ears and brows behind.
 for o in parts:
  if o.name == 'Head':
   o.name = 'Skull'
 for group, members in GROUPS[name].items():
  selected=[o for o in parts if o.name in members]
  points=bounds(selected)
  x=sum(p.x for p in points)/len(points)
  z=max(p.z for p in points) if group.startswith(('Arm','Leg')) else min(p.z for p in points)
  if group.startswith('Arm'):
   shoulder_x, shoulder_z = {'Pip':(.44,1.92),'Mona':(.45,1.87),'Dot':(.5,2.35),'Peel':(.33,1.8),'Boo':(.5,2.0)}[name]
   x = shoulder_x * scale * (-1 if group.endswith('Left') else 1)
   z = (shoulder_z-low) * scale
  pivot=empty(group,body,(x,0,z))
  for o in selected:
   o.parent=pivot; o.matrix_parent_inverse=Matrix.Translation((-x,0,-z))
 for o in parts:
  if o.parent is None: o.parent=body
 empty('BubbleAnchor',body,(0,0,1.25))
 torso_name = {'Pip':'Tux','Mona':'Apron','Dot':'Coat','Peel':'Banana','Boo':'Sheet'}[name]
 bpy.context.view_layer.update()
 torso = bpy.data.objects[torso_name]
 hip = min((torso.matrix_world @ v.co).z for v in torso.data.vertices) + .02
 empty('HipAnchor',root,(0,0,hip))
 root['agent_id']=agent
 root['source']='Tools/design-tests/styles/Night.blend'
 bpy.context.view_layer.update()
 bpy.context.preferences.filepaths.save_version = 0
 bpy.ops.wm.save_as_mainfile(filepath=str(Path(__file__).parent/(name+'.blend')))
 bpy.ops.export_scene.gltf(filepath=str(OUT/(name+'.glb')), export_apply=True, export_cameras=False, export_lights=False)
 if name == 'Boo':
  recenter_exported_origin(OUT / (name + '.glb'), 'Sheet')
