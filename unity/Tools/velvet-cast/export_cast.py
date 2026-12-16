"""Extract the original Night cast into editable independent rigid-part actors.
Run: blender -b --python-exit-code 1 -P unity/Tools/velvet-cast/export_cast.py
Gallery sources and exports are never written.
"""
from pathlib import Path
import bpy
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
 'Boo': {'ArmLeft':['Hand'], 'ArmRight':['Hand.001'], 'Head':['Dot.011','Eye.006','Eye.007','Mouth']},
}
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
