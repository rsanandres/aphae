# Aphae set studies

[Compare the four Velvet cast styles](styles/)

Five static environments share the Unity office footprint of 18.75 × 10 units. Each scene includes a Blender source, a Cycles preview and a shared GLB export script. Open the Blender files to adjust lights or move furniture groups. The GLBs contain geometry and materials. Gameplay, collision and agent navigation need separate integration.

The .gdignore file keeps these studies outside Godot's normal import scan. Run these commands here with Blender 4.3 and Godot 4. The first command regenerates all five GLBs, overwriting previous exports.

```sh
blender -b --python-exit-code 1 -P export_sets.py
godot --headless --script check.gd -- Studio.glb Office.glb Velvet.glb Arcade.glb Pool.glb
```

## Import check

```
Godot Engine v4.7.2.stable.official.ed1daf0bf - https://godotengine.org

Studio.glb / meshes 487 / groups 12
Office.glb / meshes 462 / groups 10
Velvet.glb / meshes 451 / groups 7
Arcade.glb / meshes 424 / groups 14
Pool.glb / meshes 412 / groups 9

```

## Original studio

Can viewers pick out the confessional immediately?

[Studio.blend](Studio.blend)

![Original studio](Studio.jpg)

## Story room

Can the audience follow a group pitch and a private conversation at the desks at once?

[Office.blend](Office.blend)

![Story room](Office.jpg)

## Velvet piano bar

Does the stage draw attention while leaving the two-person tables visible?

[Velvet.blend](Velvet.blend)

![Velvet piano bar](Velvet.jpg)

## Playback arcade

Do the lit cabinets compete with the cast on the dance floor?

[Arcade.blend](Arcade.blend)

![Playback arcade](Arcade.jpg)

## Rooftop pool

Can the camera follow conversations across the water and around the loungers?

[Pool.blend](Pool.blend)

![Rooftop pool](Pool.jpg)
