---
status: accepted
---

# Separate Persisted Studio Project from Baked Character Pack

We separate editable authoring state into a persisted `Studio Project` on disk distinct from the baked `Character Pack` consumed by `XiaoheiDesktopPet`. Previously, raw artwork, split guides, bone pins, and cleanup settings lived only in RAM during a Studio session and were lost on exit; keeping them in a `Studio Project` enables lossless multi-round AI refinement, versionable recipes, and seamless handoff to the `XiaoheiPetStudio` WPF GUI while keeping runtime `Character Pack` directories minimal and low-RAM.

## Considered Options

- **Store raw assets and authoring metadata inside the Character Pack**: Rejected because it bloats runtime character directories and mixes high-resolution raw artwork with Taskbar-optimized assets.
- **Keep authoring state ephemeral in RAM or CLI-only recipes**: Rejected because humans could not reopen an AI-tuned character in the Studio GUI to make manual tweaks from the same raw inputs.
