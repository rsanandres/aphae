# Pool in Play Mode

The left frame in each pair shows the original Pool. The right shows the same camera after the change. The first two rows show the same pillow from two directions.

| Action | Before and after |
| --- | --- |
| Recline | ![Recline](clara-rest.jpg) |
| Pillow contact | ![Pillow contact](clara-side.jpg) |
| Float | ![Float](bob-float.jpg) |
| Paddle | ![Paddle](emma-swim.jpg) |
| Climb | ![Climb](clara-ladder.jpg) |
| Throw | ![Throw](throw.jpg) |
| Recoil | ![Recoil](flinch.jpg) |
| Feet in the water | ![Feet in the water](clara-edge.jpg) |
| Cabin in Night | ![Cabin in Night](Night-cabin.jpg) |
| Bottles in Night | ![Bottles in Night](Night-bar.jpg) |
| Cabin in Paper | ![Cabin in Paper](Paper-cabin.jpg) |
| Bottles in Paper | ![Bottles in Paper](Paper-bar.jpg) |

## Cast checks

Each row follows one performer. The swimming views omit Mona, who stays on deck. The two splash frames above come from the live conversation. The sheets below stage each role separately for inspection.

### Pillow, lounger and pool edge

![Pillow, lounger and pool edge](deck.jpg)

### Ladder, paddle and ring

![Ladder, paddle and ring](water.jpg)

### Throw and shield

![Throw and shield](splash.jpg)

## Room and confession framing

The same room and confession cameras from `TakePoolFrames` check the sightlines at play scale.

![Whole Pool](whole-set.jpg)

![Boo in the changing cabin](cabin-boo.jpg)

![Paper view](room-paper.jpg)

## Shielding in both rings

The left column shows [the first review revision](https://github.com/rsanandres/aphae/tree/96f4de6582305a2f90dcb3baa67cfe92bbd244f9/unity/docs/screenshots/pool-acting).
The right column shows the hand targets following the face. Each pair uses
the same camera and frame 27 of the same reaction. Pip and Peel appear in
the front ring first, then the back ring.

![Pip and Peel before and after the fix](both-rings.jpg)

### Through the recoil

Each sheet shows frames 9, 18, 27, 36, 45 and 54 at 60 fps.
The first two rows compare the front ring before and after.
The last two rows compare the back ring in the same order.

![Pip through the recoil](pip-guard.jpg)

![Peel through the recoil](peel-guard.jpg)

### Regression check

With the same Play Mode tests on `96f4de6`, Pip's `ArmLeft` hand was 0.982 m
from the eye in the front ring and 0.477 m away in the back ring at frame
17. The allowed distance at Pool scale is 0.363 m. Dot's wing width scale
fell from 1.45 to 0.856 on the first frame after leaving the lounger.
The revised rig passes the face and stretch checks for both hands in both
rings, and the width checks during all 35 sampled release frames.
