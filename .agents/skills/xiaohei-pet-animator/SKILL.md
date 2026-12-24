---
name: xiaohei-pet-animator
description: Author, optimize, and export hand-painted desktop pet characters with XiaoheiPetStudio Host (CLI, MCP, and Roslyn Code Mode). Use when ingesting character artwork into a Studio Project, calibrating an Articulated Puppet (split, rig, eye sockets, sclera fill), optimizing a Walk Cycle via CMA-ES or Grid Sheet In-Between Synthesis, inspecting Run Artifacts, or exporting a Character Pack to XiaoheiDesktopPet.
---

Eureka workflow for authoring smooth desktop pet animations through **Studio Host** (MCP stdio, CLI, or Roslyn `execute_code`) without manual GUI clicking or blind parameter nudging.

For exact CLI flags, MCP tool schemas, Roslyn handle APIs, and MCP client setup (`docs/mcp/xiaohei-studio-host.mcp.example.json`), read [`reference.md`](reference.md).

## Workflow

Execute these steps in order. Keep all editable state inside a **Studio Project** (defaulting under `StudioProjects/<id>`) separate from the runtime **Character Pack** directory (`Assets/Characters/<id>`).

### 1. Ingest artwork and read the Calibration Grid

Create or open a **Studio Project** and import source artwork (`project create` with front-view `rawImagePath`, `project import-walk` for side-view or grid-sheet walk artwork, and `project import-part` for special poses or mini artwork).

- Inspect the generated **Calibration Grid** (`sources/calibration-grid.png` and `sources/walk-calibration-grid.png`, ruled `0.0 → 1.0` with `0.05` ticks) alongside the returned silhouette `initialGuesses` / `walkInitialGuesses`.
- **Done when**: you have verified normalized coordinates for split boundaries, pivots, eye sockets, **Anchor Point**, and walk bone pins directly against the **Calibration Grid**.

### 2. Calibrate the Articulated Puppet

1. Run `cleanup_split` with verified split boundaries (`earBottomY`, `headBottomY`, `leftEarRightX`, `rightEarLeftX`, `tailSplitX`) and tunable seam controls (`jointOverlapRatio`, `jointFeatherRatio`). Inspect `seamGap`, `haloPixelCount`, and the split **Diagnostic Overlay**.
2. Run `rig` to set neck/ear/tail pivots, main and mini eye sockets, eye palette, and special pose images (`miniBaseImagePath`, sleep/fly/happy poses). Keep `fillEyeSocketsSclera: true` whenever raw artwork has painted pupils so live cursor-tracking eyes render cleanly without double pupils.
3. Run `preview` for `Idle` and `MiniCompanion` (plus `Happy`, `Sleep`, `Fly` when supplied) and inspect the Dark + Light **Contact Sheet**.
- **Done when**: `seamGap` and `haloPixelCount` are clean across dark and light backdrops, separated ears (`MainHeadCore`, `MainEarLeft`, `MainEarRight`) align without cracks, and live eyes track cleanly over filled sclera sockets.

### 3. Build and optimize the Walk Cycle

Choose the path that matches the walk source artwork:

- **Single side-view artwork (Eureka inner optimization)**:
  1. Run an initial `walk_bake` (`mode: "mesh"`) with the verified bone pins and **Anchor Point** to establish baseline Tier-1 (`footSlide`, `jerk`, `ldlj`, `contactKink`) and Tier-2 (`bodyAnchorJitter`, `baselineJitter`, `loopSeam`, `flickerScore`) metrics.
  2. Translate the creator's style intent into an **Optimization Objective** (`style`: `"balanced"`, `"grounded"`, or `"ghibli"`, plus optional weight overrides and `fidelityPenaltyWeight` / `minimumMotionRatio` so the **Fidelity Penalty** prevents degenerate stillness).
  3. Run `walk_optimize` with a fixed `seed` so deterministic pure-C# LHS + CMA-ES searches hundreds of **Gait Profile** candidates in-process and evaluates Tier-2 pixel metrics on the top-K finalists.
- **Multi-frame grid sheet (3-step pre-normalization + In-Between Synthesis)**:
  1. Run `walk_bake` with `mode: "grid"`, `gridColumns`, `gridRows`, `sourceFrames`, `targetFrames`, and fixed `anchorX`/`anchorY`.
  2. Pick `interpolator: "LandmarkMeshWarp"` for sparse 4–6 frame sheets with crossing legs or flat watercolor fur, or `"FlowMeshWarp"` for denser 6–8+ frame sheets.
  3. Check `perPairDiagnostics` (`ghostingScore`, `edgeSharpnessDrop`, `occlusionRatio`) and the grid **Diagnostic Overlay**. Enable `autoFallbackToSource: true` to fall back whole-sheet cleanly when synthesis exceeds thresholds.
- **Done when**: Tier-1 and Tier-2 smoothness metrics improve over baseline, `strideWidthRatio` is positive and realistic, and no limb ghosting, foot sliding, or torso wobble appears in the **Run Artifact**.

### 4. Inspect Run Artifacts with context discipline

Every `preview` and `walk_optimize` call emits a **Run Artifact** under `<project>/runs/<runId>/` containing:
- `contact-sheet.png` (Dark + Light backdrops, or top-K candidate comparison)
- `diagnostic-overlay.png` (bone pins, **Anchor Point**, split guides, eye sockets, foot trajectories, flicker/ghosting heatmaps)
- `preview.gif` (animated loop)
- `metrics.json`

Read compact JSON metrics and file paths first; pass `includeImage: true` on MCP tools only when inline visual inspection is needed. Pin strong milestone runs (`pin: true`) so the 20-run automatic retention policy keeps them.

- **Done when**: both quantitative metrics and visual inspection of Dark + Light **Contact Sheet** and **Diagnostic Overlay** pass the creator's quality bar.

### 5. Run custom sweeps in Roslyn Code Mode (`execute_code`)

Reach for `execute_code` when a single structured tool call is insufficient (Pareto sweeps across multiple **Optimization Objectives**, custom **Gait Profile** grids, or batch candidate scoring):

- Reuse warm in-memory handles (`Studio`, `Metrics`, `Optimizer`, `Preview`) without reloading bitmaps from disk.
- Every call executes in a fresh local variable scope, so redeclaring local names across turns is safe.
- Keep all file I/O inside workspace handle methods (`Studio.Create`, `Studio.Open`, `Studio.Save`, `Studio.Export`); direct `System.IO` and `System.Diagnostics.Process` calls are blocked by host guardrails.
- Pass `CancellationToken` inside custom loops and set `timeoutSeconds` as needed (default 60s, max 300s).

### 6. Export atomically and verify runtime parity

Run `export` targeting the runtime characters directory (`Assets/Characters`). Atomic export writes PNGs before `rig.json` and `anim.json` so `XiaoheiDesktopPet` hot-reloads cleanly and marks the latest **Run Artifact** as exported (protected from pruning).

- **Done when**: `rig.json`, `anim.json` (with valid **Stride Calibration** `strideWidthRatio` and `walkTiltDegrees`), `walk_sheet.png`, and `main_head_core.png` / ear layers are present in the exported **Character Pack**, and `Studio Project` is saved for future handoff to the WPF GUI (`XiaoheiPetStudio --project <path>`).
