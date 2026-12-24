---
status: accepted
---

# Scale-Invariant Root-Motion Walk Sync and Render-Side Walk Tilt

`anim.json` expresses `Stride Calibration` as a dimensionless `strideWidthRatio` (travel per cycle divided by rendered sprite width) rather than raw source pixels, allowing `XiaoheiDesktopPet` to stay foot-locked across any bake resolution, DPI, or `VisualScale` (such as MegaMerge). `PetWorld` derives its autonomous walking speed around the gait's natural speed while tracking pure physical `WalkDistance` for clamped distance-driven frame selection, and all decorative walk-rocking tilt is moved out of `PetWorld` into `PetRenderer` (driven by optional `walkTiltDegrees`, defaulting to `0` for baked walk sheets and `4.5` for legacy/vector rendering).

## Considered Options

- **Raw pixel stride (`stridePixelsPerCycle`) with fixed random `Vx`**: Rejected because raw pixels break whenever `FrameWidth` or `VisualScale` changes, and fixed random `58–93 DIP/s` velocities force short-legged gaits into unnaturally fast or slow playback cadences.
- **Keeping walk wobble on `PetEntity.RotationDeg`**: Rejected because it couples `PetWorld` physics to sprite-pack metadata and collides with real physics rotation during transitions to idle or flight.

## Consequences

- `PetWorld` remains decoupled from sprite decoding while gaining smooth start/stop/turn transitions (brief velocity ease, contact-frame walk start, and subtle squash-and-stretch).
- Legacy `Character Pack` directories without `strideWidthRatio` or `walkTiltDegrees` retain exact existing playback and tilt behavior.
