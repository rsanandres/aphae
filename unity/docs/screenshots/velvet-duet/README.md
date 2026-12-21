# Velvet in free play

Both sides use seed 7 and the same camera, resolution and light preset.
The test uses the original room data for the solo. With the new data it
requests a duet through the HUD. Peel leads and Pip accepts. Dot has
negative affinity for Peel, so he heckles while Mona and Boo clap.
The test holds the rest of the cast idle and pauses on the chorus.
The room, stage and bar use the same positions in both passes.
The red marks beside names reflect a low hunger need in the test fixture.

## Night at 1024 × 768

| View | Before | After |
|---|---|---|
| Room | ![room before](before-Night-1024x768-room.png) | ![room after](after-Night-1024x768-room.png) |
| Stage | ![stage before](before-Night-1024x768-stage.png) | ![stage after](after-Night-1024x768-stage.png) |
| Bar | ![bar before](before-Night-1024x768-bar.png) | ![bar after](after-Night-1024x768-bar.png) |

## Night at 1280 × 720

| View | Before | After |
|---|---|---|
| Room | ![room before](before-Night-1280x720-room.png) | ![room after](after-Night-1280x720-room.png) |
| Stage | ![stage before](before-Night-1280x720-stage.png) | ![stage after](after-Night-1280x720-stage.png) |
| Bar | ![bar before](before-Night-1280x720-bar.png) | ![bar after](after-Night-1280x720-bar.png) |

## Paper at 1024 × 768

| View | Before | After |
|---|---|---|
| Room | ![room before](before-Paper-1024x768-room.png) | ![room after](after-Paper-1024x768-room.png) |
| Stage | ![stage before](before-Paper-1024x768-stage.png) | ![stage after](after-Paper-1024x768-stage.png) |
| Bar | ![bar before](before-Paper-1024x768-bar.png) | ![bar after](after-Paper-1024x768-bar.png) |

## Paper at 1280 × 720

| View | Before | After |
|---|---|---|
| Room | ![room before](before-Paper-1280x720-room.png) | ![room after](after-Paper-1280x720-room.png) |
| Stage | ![stage before](before-Paper-1280x720-stage.png) | ![stage after](after-Paper-1280x720-stage.png) |
| Bar | ![bar before](before-Paper-1280x720-bar.png) | ![bar after](after-Paper-1280x720-bar.png) |

## Refusal

Pip is too tired to join. Peel keeps the solo.

![Pip declines](declined.png)

## Heckle attachments

Pip and Mona sing while Peel and Boo heckle. At beat 10.6 the Play Mode
test pauses and lines up their animated views for the same front-on
close-up in both runs. The simulation positions stay unchanged.
The left column uses the pose order from `cc188c5` on the sound rebase.
In the right column the stem follows the banana and the eyes and mouth
turn with the sheet. Both lower hands stay clear of the eyes.

| Resolution | Before | After |
|---|---|---|
| 1024 × 768 | ![Original heckle at 4:3](heckle-before-1024x768.png) | ![Corrected heckle at 4:3](heckle-after-1024x768.png) |
| 1280 × 720 | ![Original heckle at 16:9](heckle-before-1280x720.png) | ![Corrected heckle at 16:9](heckle-after-1280x720.png) |

The attachment tests sample each frame at 60 Hz on the imported rigs.
During the heckle, maximum displacement of Peel's stem relative to the
banana fell from 0.153 to 0.023 model units. Maximum displacement of
Boo's eyes and mouth relative to the sheet fell from 0.056 to below
0.000001. The same checks cover clapping, declining and singing at
both microphones.
