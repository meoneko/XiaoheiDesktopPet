---
status: accepted
---

# Pluggable Pure-.NET In-Between Synthesis for Grid Sheet Import

`In-Between Synthesis` for imported multi-frame walk sheets is abstracted behind a pluggable `IFrameInterpolator` strategy in `XiaoheiPetStudio.Core`, shipping v1 with two pure-C#/SkiaSharp engines—`LandmarkMeshWarp` (semantic landmark-guided bidirectional mesh warp for sparse 4–6 frame sheets where legs cross and flat watercolor fur defeats block matching) and `FlowMeshWarp` (coarse-to-fine flow warp for denser 6–8+ frame sheets)—preceded by content-aware cell isolation, per-frame scale normalization, and RGBA ink-preserving occlusion masking. Neural VFI backends such as `RIFE Anime` via ONNX Runtime are intentionally deferred to a future plugin implementation so v1 stays zero-native-ML-dependency and deterministic in CI while leaving the extension seam clean.

## Considered Options

- **Ship ONNX `RIFE v4.25 Anime` in v1**: Deferred because it introduces native `Microsoft.ML.OnnxRuntime` dependencies and external 25–60 MB model files while still failing on large 90° pose jumps in 2×2 AI grids without semantic landmarks.
- **Simple alpha crossfade**: Rejected because blending ink-outlined hand-painted frames causes double outlines and limb ghosting.

## Consequences

- Every synthesized pair reports `perPairDiagnostics` (`ghostingScore`, `edgeSharpnessDrop`, `occlusionRatio`) and highlights problem regions on the `Diagnostic Overlay` so the AI can refine landmarks, switch strategies, or fall back cleanly without introducing uneven frame timing.
