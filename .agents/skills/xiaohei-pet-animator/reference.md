# XiaoheiPetStudio Host Reference

Detailed CLI/MCP command reference, Roslyn Code Mode handle APIs, and MCP client configuration for the `xiaohei-pet-animator` skill.

## MCP Client Configuration

Copy [`docs/mcp/xiaohei-studio-host.mcp.example.json`](../../../docs/mcp/xiaohei-studio-host.mcp.example.json) into your MCP client configuration and replace `<REPO_ROOT>` with the absolute repository path.

- **Development (`dotnet run`)**: builds and launches `XiaoheiPetStudio.Host` in `mcp` stdio mode directly from source.
- **Prebuilt binary (faster startup)**: build once with `dotnet build src/XiaoheiPetStudio.Host/XiaoheiPetStudio.Host.csproj -c Release` and point `command` to `src/XiaoheiPetStudio.Host/bin/Release/net10.0/XiaoheiPetStudio.Host.exe` with `"args": ["mcp"]`.

## Structured Commands (1-to-1 CLI & MCP)

CLI calls automatically reuse a warm local Named Pipe **Studio Host** (~15-minute idle timeout). Pass `--no-daemon` for one-shot CI execution.

| Command / MCP Tool | Key Parameters | Purpose |
| --- | --- | --- |
| `project` | `action` (`create\|open\|status\|import-raw\|import-walk\|import-part\|save\|close\|list-runs`), `projectPath`, `characterId`, `displayName`, `badgeColorHex`, `rawImagePath`, `imagePath`, `part` | Manage persisted **Studio Project** bundles and emit **Calibration Grid** + silhouette guesses. `create` refuses a folder that already holds a project; use `open`. A project saved in the Studio is read again on the next call, and `open` with `reload` drops unsaved script changes |
| `cleanup_split` | `projectPath`, `backgroundColorTolerance`, `antiHaloPasses`, `alphaCutoff`, `skipBackgroundRemoval`, `earBottomY`, `headBottomY`, `leftEarRightX`, `rightEarLeftX`, `tailSplitX`, `jointOverlapRatio`, `jointFeatherRatio`, `autoEstimate`, `includeImage` | Clean backgrounds, tune **Articulated Puppet** split margins, and measure `seamGap` / `haloPixelCount` |
| `rig` | `projectPath`, neck/ear/tail pivots, main/mini eye sockets, palette hexes, `fillEyeSocketsSclera` (default `true`), `scleraColorHex`, `miniBaseImagePath`, pose paths, `includeImage` | Calibrate pivots, eye sockets, sclera fill, and special poses |
| `walk_bake` | `projectPath`, `mode` (`mesh\|grid`), `frames`, `fps`, `width`, `height`, `dutyFactor`, limb phase/stride/lift/bob/sway/sigma params, `anchorX`/`anchorY`, 6 bone pins, `gridColumns`, `gridRows`, `sourceFrames`, `targetFrames`, `interpolator` (`LandmarkMeshWarp\|FlowMeshWarp`), `autoFallbackToSource`, quality thresholds | Bake a C2 mesh **Walk Cycle** or 3-step pre-normalized Grid Sheet with **In-Between Synthesis** |
| `walk_optimize` | `projectPath`, `style` (`balanced\|grounded\|ghibli`), `seed`, `lhsSamples`, `generations`, `populationSize`, `topK`, `persist`, `includeImage`, `label`, objective weight overrides, `fidelityPenaltyWeight`, `minimumMotionRatio` | Run deterministic pure-C# LHS + CMA-ES inner optimization and emit comparative top-K **Run Artifact** |
| `preview` | `projectPath`, `state` (`Idle\|Walk\|Happy\|Sleep\|Fly\|MiniCompanion`), `frames`, `fps`, `width`, `height`, `label`, `pin`, `includeImage` | Render Dark + Light **Contact Sheet**, **Diagnostic Overlay**, animated GIF, and `metrics.json` |
| `export` | `projectPath`, `outputRoot`, optional `characterId`, `displayName`, `badgeColorHex` | Atomically write **Character Pack** (`rig.json`, `anim.json`, transparent PNGs) and protect latest run |
| `execute_code` | `code`, `timeoutSeconds` (default `60`, max `300`) | Run Roslyn C# script against warm workspace handles with fresh local scope |

## Optimization Objective Presets

- `balanced`: general smooth quadruped stroll balancing `footSlide`, `jerk`, `contactKink`, `bodyAnchorJitter`, and `loopSeam`.
- `grounded`: higher weight on `footSlide`, `contactKink`, and `baselineJitter` for crisp paw-locked contact on the taskbar.
- `ghibli`: emphasizes organic low-jerk head/tail flow (`jerk`, `ldlj`) and clean painted silhouette stability (`flickerScore`, `maskIoU`) while preserving lively amplitude via **Fidelity Penalty**.

## Roslyn Code Mode (`execute_code`) Globals

- `Studio`: `Create(...)`, `Open(path, reload)`, `GetWorkspace(handle)`, `GetSummary(handle)`, `ListHandles()`, `ImportRaw(...)`, `ImportWalk(...)`, `ImportPart(...)`, `BakeWalk(...)`, `GetBake(bakeId)`, `ListBakes()`, `Save(handle)`, `Export(handle, outputRoot, ...)`, `Close(handle)`
- `Metrics`: `ComputeTier1(handle, profile, samples)`, `EvaluateObjective(tier1, profile, baseline, objective)`, `ComputeTier2(handle)`, `ComputeBakeTier2(bakeId, handle)`, `EvaluateSplitRig(handle)`
- `Optimizer`: `CreateObjective(style)`, `OptimizeWalk(handle, objective, seed, lhsSamples, generations, populationSize, topK, persist, label)`, `SweepObjectives(handle, objectives, seed, lhsSamples, generations, topK, persistBest)`
- `Preview`: `RenderContactSheet(handle, state, frames, fps, width, height, label, pin)`, `RenderDiagnosticOverlay(handle, state, label)`, `ListRuns(handle)`
- `CancellationToken`: pass or poll inside loops to honor `timeoutSeconds`.
- `Log(message)`: capture structured log lines in the JSON response.
