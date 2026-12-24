# XiaoheiDesktopPet Studio & AI Connector

Authoring, optimizing, and packaging hand-painted desktop pet characters so an AI agent or human creator can produce smooth, expressive animations while keeping the desktop pet runtime lightweight.

## Language

### Assets & Packages

**Studio Project**:
A persisted authoring source bundle on disk holding raw character artwork and editable cleanup, split, rig, gait, and optimization settings used to produce a Character Pack.
_Avoid_: Session, draft, recipe, character folder

**Character Pack**:
A baked, self-contained runtime artifact containing optimized transparent sprites, a baked walk sprite sheet, and normalized rig and animation metadata consumed by the desktop pet.
_Avoid_: Skin bundle, project, export folder

**Articulated Puppet**:
A layered character representation—head core, ears, body, tail, and live eye sockets—animated procedurally in real time for idle and expressive states.
_Avoid_: Idle sprite, static rig

### Walk & Optimization

**Walk Cycle**:
A looping horizontal sequence of aligned locomotion frames and its playback metadata, produced either by deforming a single side-view image or by aligning an imported multi-frame grid sheet.
_Avoid_: Walk animation, stride strip

**Gait Profile**:
The tunable set of locomotion parameters—bone pins, stride and lift curves, phase offsets, body and tail motion, and mesh influence radii—that govern how a Walk Cycle moves.
_Avoid_: Walk settings, deform config, bone config

**Anchor Point**:
The fixed anatomical reference on the character used to align walk frames horizontally and vertically so the torso does not sway when limbs or tail extend.
_Avoid_: Bounding-box center, crop center

**Stride Calibration**:
The scale-invariant ratio of horizontal travel distance to rendered sprite width for one complete Walk Cycle, letting the runtime derive a natural walking speed and lock frame playback to real movement at any display scale.
_Avoid_: Stride pixels, walk speed factor, phase multiplier

**In-Between Synthesis**:
The generation of intermediate frames between adjacent frames of an imported multi-frame walk sheet to raise frame rate and smooth transitions.
_Avoid_: Morphing, tweening, upsampling

**Optimization Objective**:
A style-weighted combination of smoothness metrics, physical constraints, and artistic fidelity penalties that translates creative intent into a numeric score for the inner optimizer.
_Avoid_: Reward function, fitness preset

**Fidelity Penalty**:
A constraint inside an Optimization Objective that penalizes drifting too far from the artist's baseline gait or collapsing motion to zero just to maximize smoothness.
_Avoid_: Regularizer, stillness guard

### AI Inspection & Execution

**Studio Host**:
A long-lived local process that keeps open Studio Projects and decoded bitmaps warm in memory and executes both structured commands and inline C# scripts from an AI agent.
_Avoid_: Daemon, backend server, bridge

**Contact Sheet**:
A composite diagnostic image arranging sampled animation frames, backdrop variants, and optional rig or bone overlays so an AI or creator can inspect motion quality at a glance.
_Avoid_: Filmstrip, preview grid, sprite sheet

**Diagnostic Overlay**:
An annotation layer drawn over sprites or walk frames depicting bone pins, anchor points, split boundaries, eye sockets, foot trajectories, or flicker zones.
_Avoid_: Debug view, wireframe

**Calibration Grid**:
A normalized coordinate ruler overlay drawn onto source artwork so an AI agent or creator can read exact bone-pin, pivot, split, and eye-socket positions accurately on the first pass.
_Avoid_: Debug grid, ruler image

**Run Artifact**:
The saved output bundle of a single preview or optimization run within a Studio Project, holding its Contact Sheet, Diagnostic Overlay, animated preview, and metrics report.
_Avoid_: Temp output, preview cache

