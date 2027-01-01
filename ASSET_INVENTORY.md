# Asset inventory

Everything the pet ships has a row here, and a test fails when it does not. Notices of other people's
work are in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

## Files of the repository

| Files | What | Origin | License |
|---|---|---|---|
| `src/DeskStage.Web/index.html`, `src/DeskStage.Web/src/*.ts`, `src/DeskStage.Web/src/activities/*.ts`, `src/DeskStage.Web/src/*.css`, `src/DeskStage.Web/src/activities/*.css` | The Desk Stage page, the Host Bridge and the 3D cats | This project | This project's |
| `src/DeskStage.Web/kurocat/src/*.ts`, `src/DeskStage.Web/kurocat/src/handoverLite/*.ts`, `src/DeskStage.Web/kurocat/src/handoverLite/yowl.json` | 3D cat, keyboards and wardrobe, with their procedural models and textures | KuroCat at `b83b31b`, patched and in part stubbed (`src/DeskStage.Web/kurocat/PATCHES.md`) | MIT |
| `src/DeskStage.Web/kurocat/src/catCafe*.ts` | The cat café: counter, cups, latte art and sounds, all made in code | KuroCat at `b83b31b`, patched (`src/DeskStage.Web/kurocat/PATCHES.md`) | MIT |
| `src/DeskStage.Web/kurocat/src/aquariumStudio/*.ts` | The 3D aquarium: tank, water, plants, castle and twelve fish, all built in code | KuroCat at `b83b31b`, patched (`src/DeskStage.Web/kurocat/PATCHES.md`) | MIT |
| `src/DeskStage.Web/kurocat/src/piano/*.ts` | The 3D concert grand and its sound engine | KuroCat at `b83b31b`, patched (`src/DeskStage.Web/kurocat/PATCHES.md`) | MIT |
| `src/DeskStage.Web/kurocat/src/piano/piano*Scores.ts` | Scores of 18 classical pieces; each source is named at the top of its file | KuroCat at `b83b31b`, trimmed (`src/DeskStage.Web/kurocat/PATCHES.md`) | Public domain, CC0, CC BY (credits in `THIRD_PARTY_NOTICES.md`) |
| `src/DeskStage.Web/kurocat/src/assets/audio/piano/*.mp3` | 19 piano samples: Salamander Grand Piano V3 by Alexander Holm, retuning by Markus Fiedler, adapted by KuroCat | KuroCat at `b83b31b`; see `ATTRIBUTION.txt` beside them | CC BY 3.0 |
| `src/DeskStage.Web/kurocat/src/assets/audio/piano/ATTRIBUTION.txt` | Credit of the piano samples | KuroCat at `b83b31b` | CC BY 3.0 |
| `Assets/Characters/*/rig.json` | Where the parts of a 2D character join | This project | This project's |
| `Assets/Characters/*/*.png`, `Assets/Characters/*/*.json` | Character Pack pictures | The user's own; not in the repository | Not distributed by this project |

The 3D cat Tiểu Hắc, like the 2D one, is a likeness of a character of *The Legend of Luo Xiaohei* by
MTJJ: fan work for personal use. The repository holds no picture of the character and no packaged
build is published. Get permission before any public release or commercial use.

## Wardrobe items of the 3D cat

| Item | What | Origin | License |
|---|---|---|---|
| `wardrobe:witch-hat`, `wardrobe:beret`, `wardrobe:sprout`, `wardrobe:halo`, `wardrobe:straw-hat`, `wardrobe:chef-hat`, `wardrobe:bucket-hat` | Hats, built in code | `wardrobeAccessories.ts` of KuroCat | MIT |
| `wardrobe:pixel-shades`, `wardrobe:round-glasses` | Glasses, built in code | `wardrobeAccessories.ts` of KuroCat | MIT |
| `wardrobe:red-bowtie` | Bow tie, built in code | `wardrobeAccessories.ts` of KuroCat | MIT |
| `wardrobe:headphones` | Gaming headphones, built in code | `catEngine3d.ts` of KuroCat | MIT |
| `wardrobe:santa-hat`, `wardrobe:christmas-scarf` | Knitted hat and scarf, earned by knitting | `catEngine3d.ts` and `christmasScarf3d.ts` of KuroCat | MIT |
| `wardrobe:gold-crown`, `wardrobe:diamond-crown` | Crowns, built in code, earned by fishing | `fishingCatches3d.ts` of KuroCat | MIT |

## Built files of the Desk Stage

| Files | What | Origin | License |
|---|---|---|---|
| `src/DeskStage.Web/dist/index.html` | The page | `src/DeskStage.Web/index.html` | This project's |
| `src/DeskStage.Web/dist/assets/*.css` | Its style | `src/DeskStage.Web/src/desk.css`, `src/DeskStage.Web/src/activities/fishing.css`, `src/DeskStage.Web/src/activities/aquarium.css`, `src/DeskStage.Web/src/activities/cafe.css`, `src/DeskStage.Web/src/activities/wand.css`, `src/DeskStage.Web/src/activities/piano.css` | This project's |
| `src/DeskStage.Web/dist/assets/*.js` | Its code | `src/DeskStage.Web/src`, `src/DeskStage.Web/kurocat/src`, three.js and Vite's chunk loader | This project's and MIT |

| `src/DeskStage.Web/dist/assets/*.mp3` | The piano samples | `src/DeskStage.Web/kurocat/src/assets/audio/piano` | CC BY 3.0 |

The page bundles no picture, model or font file, and no sound file but the piano samples.

## Packages

| Package | What | License |
|---|---|---|
| `npm:three` | three.js 0.187.0, including its meshoptimizer decoder | MIT |
| `npm:vite` | The small loader Vite adds for lazy chunks | MIT |
| `nuget:Microsoft.Web.WebView2` | WebView2 SDK assemblies and loader, 1.0.4443.33 | BSD 3-Clause |
| `nuget:SkiaSharp` | Drawing in the Studio, with the native Skia library, 2.88.9 | MIT, Skia BSD 3-Clause |
| `nuget:SkiaSharp.Views.WPF` | The Studio's Skia surface, 2.88.9 | MIT |
| `nuget:Microsoft.CodeAnalysis.CSharp.Scripting` | Roslyn, for scripts in the Studio Host, 4.8.0 | MIT |
| `dotnet:runtime` | .NET 10 runtime and desktop libraries, only in a self-contained build | MIT |
