# Four looks in five rooms

Each row uses a single paused room. Click through to the native captures below to inspect the smallest faces.

![Studio, Velvet, Arcade, Pool and Story room in Night, Paper, Noir and Pixel](looks.jpg)

## Faces

The cast stands across the front of the Arcade for the close-up. The models and their scale are the same as in play. From left to right are Boo, Dot, Pip, Mona and Peel.

| Night | Paper |
| --- | --- |
| ![Night](cast-Night.png) | ![Paper](cast-Paper.png) |
| **Noir** | **Pixel** |
| ![Noir](cast-Noir.png) | ![Pixel](cast-Pixel.png) |

## Reproducing the frames

Run the Play Mode test `Aphae.Tests.LookPictures.SameFrame` with `APHAE_SHOTS` pointing to an output folder and the command-line argument `--seed=7`. The baseline uses main at `9d012d5` with the same picture test added. The fixture loads the Office scene, gives each set a seed of 7 and holds the cast idle. It moves Peel clear of the Studio monitor and spaces the Story room cast around the tripod on both builds. It stops game time before changing looks or resolution.

The test submits camera render requests in batch mode. For Pixel it draws the room first and the HUD at native resolution in a second pass, matching the separate overlay in play. The sheet combines the 1280 × 720 room captures. All linked PNGs are full-size.

## 1024 × 768

| Room | Before · Night | After · Night | Paper | Noir | Pixel |
| --- | --- | --- | --- | --- | --- |
| Studio | [Before](before-studio-Night-1024x768.png) | [Night](studio-Night-1024x768.png) | [Paper](studio-Paper-1024x768.png) | [Noir](studio-Noir-1024x768.png) | [Pixel](studio-Pixel-1024x768.png) |
| Velvet | [Before](before-velvet-Night-1024x768.png) | [Night](velvet-Night-1024x768.png) | [Paper](velvet-Paper-1024x768.png) | [Noir](velvet-Noir-1024x768.png) | [Pixel](velvet-Pixel-1024x768.png) |
| Arcade | [Before](before-arcade-Night-1024x768.png) | [Night](arcade-Night-1024x768.png) | [Paper](arcade-Paper-1024x768.png) | [Noir](arcade-Noir-1024x768.png) | [Pixel](arcade-Pixel-1024x768.png) |
| Pool | [Before](before-pool-Night-1024x768.png) | [Night](pool-Night-1024x768.png) | [Paper](pool-Paper-1024x768.png) | [Noir](pool-Noir-1024x768.png) | [Pixel](pool-Pixel-1024x768.png) |
| Story room | [Before](before-story_room-Night-1024x768.png) | [Night](story_room-Night-1024x768.png) | [Paper](story_room-Paper-1024x768.png) | [Noir](story_room-Noir-1024x768.png) | [Pixel](story_room-Pixel-1024x768.png) |

| Settings before | Settings after | Compare |
| --- | --- | --- |
| ![Before](before-settings-1024x768.png) | ![After](settings-1024x768.png) | ![Compare](compare-1024x768.png) |

## 1280 × 720

| Room | Before · Night | After · Night | Paper | Noir | Pixel |
| --- | --- | --- | --- | --- | --- |
| Studio | [Before](before-studio-Night-1280x720.png) | [Night](studio-Night-1280x720.png) | [Paper](studio-Paper-1280x720.png) | [Noir](studio-Noir-1280x720.png) | [Pixel](studio-Pixel-1280x720.png) |
| Velvet | [Before](before-velvet-Night-1280x720.png) | [Night](velvet-Night-1280x720.png) | [Paper](velvet-Paper-1280x720.png) | [Noir](velvet-Noir-1280x720.png) | [Pixel](velvet-Pixel-1280x720.png) |
| Arcade | [Before](before-arcade-Night-1280x720.png) | [Night](arcade-Night-1280x720.png) | [Paper](arcade-Paper-1280x720.png) | [Noir](arcade-Noir-1280x720.png) | [Pixel](arcade-Pixel-1280x720.png) |
| Pool | [Before](before-pool-Night-1280x720.png) | [Night](pool-Night-1280x720.png) | [Paper](pool-Paper-1280x720.png) | [Noir](pool-Noir-1280x720.png) | [Pixel](pool-Pixel-1280x720.png) |
| Story room | [Before](before-story_room-Night-1280x720.png) | [Night](story_room-Night-1280x720.png) | [Paper](story_room-Paper-1280x720.png) | [Noir](story_room-Noir-1280x720.png) | [Pixel](story_room-Pixel-1280x720.png) |

| Settings before | Settings after | Compare |
| --- | --- | --- |
| ![Before](before-settings-1280x720.png) | ![After](settings-1280x720.png) | ![Compare](compare-1280x720.png) |
