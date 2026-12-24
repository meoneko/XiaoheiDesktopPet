---
status: accepted
---

# Eureka-Style Inner Optimizer with Two-Tier Metrics and Style-Weighted Objective

Rather than having an LLM tune 8–14 continuous gait parameters directly across dozens of turns, the LLM translates artistic intent into a style-weighted `Optimization Objective` (including a `Fidelity Penalty` to prevent degenerate stillness), and an in-process optimizer searches the parameter space autonomously. Evaluation runs in two tiers—microsecond analytic trajectory metrics to filter thousands of candidates, followed by millisecond pixel-based metrics and Contact Sheet rendering on top-K finalists—so the LLM spends only a few high-leverage vision turns steering the creative trade-off between physical foot-lock and Ghibli softness.

## Considered Options

- **Direct LLM parameter tuning via tool calls**: Rejected because continuous multi-dimensional tuning takes too many LLM turns and vision models struggle to detect 2–3px loop seams or velocity-profile foot slide directly from frames.
- **Single fixed smoothness formula**: Rejected because physical accuracy (zero foot slide) and expressive Ghibli motion (soft squash, bounce, laziness) form a Pareto frontier rather than a single universal optimum.

## Consequences

- Underlying Baker defects (sin-curve stance velocity, contact acceleration kink, and bounding-box frame centering) must be fixed first so the optimizer searches a physically sound parameter space.
- Both `WalkSheetPlayback` in `XiaoheiDesktopPet` and `anim.json` gain optional stride-to-speed metadata so taskbar movement speed stays locked to the baked gait without breaking legacy Character Packs.
