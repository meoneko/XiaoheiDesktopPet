# Dual-Stage 3D Desk Companion, AI Session Tracker & OS Safeguards (KuroCat Migration)

Revised 2026-12-24 from the [gap report](../research/kurocat-dual-stage-migration-gaps.md) and the WebView2 prototype. Decisions live in ADR-0007 to ADR-0010; ADR-0011 says where the code lives. Story numbers 1–35 are unchanged; 36–43 are new. What is built and what is open is under [Delivery](#delivery).

## Problem Statement

XiaoheiDesktopPet currently offers a lightweight 2D taskbar roaming pet with physics toys, but lacks three capabilities that power users rely on during daily coding and gaming sessions:

1. **No 3D desk typing companion or offline desk activities**: Users who enjoy a seated 3D typing cat with a reactive 3D keyboard, trackpad, mouse, wardrobe accessories, and cozy offline activities have to install a separate Rust/Tauri application (KuroCat), duplicating system hooks, tray icons, and memory overhead.
2. **No live AI coding session visibility**: Developers running AI coding agents (Claude Code, Cursor, Antigravity, Codex, Windsurf) outside the active editor window have no ambient desktop indicator for coding, thinking, approval-needed, completion, or error states.
3. **No OS-level privacy or gaming safeguards**: The global keyboard hook reacts uniformly even when typing into password fields or playing fullscreen/anti-cheat games. The pet currently shows the typed letter or digit in a bubble, so a password can appear on screen. The UI also relies on Unicode emoji characters that give it an inconsistent, generic appearance.

## Solution

Extend XiaoheiDesktopPet into a unified **C# (.NET 10 LTS)** desktop pet platform supporting two composable visual stages backed by one shared runtime core:

- Keep the native 2D **Desktop Stage** as the lightweight default (**Desktop Only**).
- Add a lazy-loaded, compact floating **Desk Stage** powered by Three.js inside a transparent native window hosting WebView2 (**Desk Only** or **Dual Stage**), communicating directly with C# over a typed **Host Bridge** with no Rust or Tauri dependencies.
- Bring over KuroCat's offline 3D typing cat, 3D keyboards/trackpad/mouse, 3D wardrobe, and offline **Desk Activities** (sailboat fishing + aquarium, cat café, 3D piano, teaser wand) as lazy-loaded modules, plus knitting as an optional idle behavior.
- Add a local **Companion Session** server fed by a **Hook Relay** and later by Streamable HTTP MCP, alongside a best-effort **Privacy Shield**, an automatic **Game Guard**, and a manual **Anti-Cheat Safe Mode**.
- Centralize configuration and activity save data in C#-owned portable **Settings Store** and **Progress Store** files, and unify all UI surfaces with minimalist vector icons and typography, removing all Unicode emoji characters.

## User Stories

### Stage Modes & Window Management

1. As a desktop user, I want the application to launch in Desktop Only Stage Mode by default without initializing WebView2, so that startup stays fast and memory usage remains low when I only want the 2D taskbar pet.
2. As a desktop user, I want to switch between Desktop Only, Desk Only, and Dual Stage from the system tray or settings, so that I can use either pet independently or both at the same time.
3. As a desktop user, I want leaving Desk Only / Dual Stage to dispose the Desk Stage window and WebView2 instance, so that its GPU and RAM are released within 5 seconds and no browser process is left behind.
4. As a desktop user, I want the Desk Stage to open as a compact floating transparent widget sized to its keyboard layout (420x440 px for 65% and MacBook, 480x450 for 98-key, 540x456 for 108-key, at 100% zoom) rather than a full-screen overlay, so that it sits unobtrusively on my workspace.
5. As a desktop user, I want to drag the Desk Stage freely across single or multiple monitors and adjust its zoom scale, so that I can place the 3D pet exactly where I want on any screen.
6. As a desktop user, I want the Desk Stage to remember its last position, monitor, and zoom scale across restarts, and to return to a visible monitor when the remembered one is gone, so that I never lose the pet off-screen.
7. As a desktop user, I want the Desk Stage window to expand its transparent bounds when I launch a Desk Activity and shrink back when the activity closes, so that mini-games have enough room without wasting screen space during idle typing.
8. As a desktop user, I want a lock / click-through toggle on the Desk Stage, and a way to unlock it from the tray menu and a keyboard shortcut, so that clicks pass through while I work and I can always get control back.
9. As a portable-app user, I want the application to ship as a portable folder with its executable, assets, and data directory side by side, so that I can move or back up the entire setup without losing custom skins, Character Packs, or progress.
36. As a desktop user, I want opening the Desk Stage and clicking the cat to leave keyboard focus in the app I am using, so that the pet never interrupts my typing.
37. As a desktop user, I want a clear message with a download link when the WebView2 Runtime is missing, and an automatic recovery when it crashes, so that the 2D pet keeps working either way.
42. As a Desk Stage user, I want a right-click menu on the 3D cat to lock it, switch the skin of both cats, open the wardrobe, or close it, so that everyday actions do not need the tray.

### 3D Desk Stage & Typing Companion

10. As a typing-pet user, I want the Desk Stage to render the skin I chose for the Desktop Stage as a 3D cat in real time, with Tiểu Hắc (Xiaohei) and Tam Thể (calico) styled after *The Legend of Luo Xiaohei* and the app's own 2D artwork, with fur shading, collar bell, and fish name tag, so that the 3D pet is the same character I already know from the Desktop Stage.
11. As a typing-pet user, I want to switch between 65%, 98-key, 108-key, and MacBook desk layouts with glass trackpad and mouse support, so that the 3D desk matches my real hardware setup.
12. As a typing-pet user, I want key presses, key releases, mouse button clicks, and pointer movement to animate the 3D pet's paws, eyes, and keycaps with low latency, so that the pet feels responsive to my real typing rhythm.
13. As a typing-pet user, I want to equip and combine 3D wardrobe accessories (hats, glasses, headphones, neckwear) remembered per breed, so that I can personalize each 3D pet.
43. As a Desk Stage user, I want the 3D cat to react when I click it, and to move the window by dragging the keyboard or desk, so that petting and moving never get in each other's way.
14. As a Dual Stage user, I want typing sound effects to come from a single audio source, the C# core, so that I never hear doubled keystroke audio when both stages are open.
15. As a user, I want separate volume and mute controls for typing sounds, effects, and alerts, and alerts that are never cut off by another sound, so that muting keystrokes does not make me miss an approval chime.

### Offline Desk Activities

16. As a Desk Stage user, I want 500 key and mouse inputs to earn one fishing cast in Focus mode (the default) and unlimited casts in Casual mode, with both auto-cast and manual reel-bar control, so that typing rewards me with a relaxing desk break.
17. As a Desk Stage user, I want caught fish to be stored in my Progress Store and viewable in the offline 3D Aquarium or fed as fish treats for luck buffs, so that fishing progress feels persistent and rewarding.
18. As a Desk Stage user, I want to open the offline 3D Piano activity to play the cleared built-in scores or free-play using my keyboard, with saved score history, so that I can play music without my notes being typed into another app.
19. As a Desk Stage user, I want to launch the offline 3D Cat Café activity to brew drinks and create latte art with the pet, so that I have a cozy interactive break activity.
20. As a Desk Stage user, I want to play with the 3D cat using a Teaser Wand, and to let the cat knit when idle if I turn that on, so that I can enjoy the pet directly without extra battery drain by default.
21. As a Desk Stage user, I want all Desk Activities to be lazy-loaded on demand rather than loaded at startup, so that opening the Desk Stage stays fast and lightweight.

### AI Coding Companion (Companion Session)

22. As a developer using AI coding agents, I want to turn on a local Companion Session server bound strictly to `127.0.0.1` and protected from web pages and other callers, so that my tools can report live agent status without exposing anything to the network or the browser.
23. As a developer using Claude Code, Cursor, Antigravity, Codex, or Windsurf, I want hooks that update pet status without consuming LLM tokens and without ever slowing or blocking my agent, so that monitoring is free and safe.
24. As a developer using MCP-capable agents, I want a Streamable HTTP MCP endpoint on the same local server so agents can actively set pet moods, report milestones, or display brief status notes.
25. As a developer running multiple parallel agent tasks, I want up to four concurrent Companion Sessions displayed as a clean vertical stack above the pet without obstructing the character, showing distinct states (Coding, Thinking, Waiting Approval, Done, Error) by icon and label as well as color.
26. As a developer who switches out of the IDE while an agent runs, I want the pet to animate typing while coding, and play a subtle chime and highlight the badge when an agent finishes or, for agents that report it, needs approval, so that I notice sooner.
27. As a Dual Stage user, I want Companion Session indicators to render on a single priority stage (defaulting to the Desk Stage when open, falling back to the Desktop Stage when closed), so that my screen is never cluttered with duplicate status stacks.
28. As a developer, I want settings to install, copy, and remove hook/MCP snippets for each supported AI tool, with a backup of my config and a clear list of what each tool can report, so that connecting my agents is easy and reversible.

### OS-Level Safeguards (Privacy Shield, Game Guard & Anti-Cheat Safe Mode)

29. As a security-conscious user, I want Privacy Shield to detect a focused password field, or a protected app such as a password manager, so that the pet covers its eyes and stops forwarding or displaying keystroke reactions.
30. As a security-conscious user, I want Privacy Shield to work identically across both stages and never log or persist keystroke text, so that my credentials stay private.
31. As a gamer, I want Game Guard to detect fullscreen apps and lower pet animation to 30 FPS (or pause stages that are fully covered), without adding a global mouse hook, so that high-polling-rate gaming mice are not slowed by the pet.
32. As a competitive gamer playing titles with strict kernel anti-cheat, I want a one-click Anti-Cheat Safe Mode that I turn on and off myself, which hides the pet and stops all keyboard and mouse observation, so that the pet has as little contact with the game as possible.
38. As a user, I want the pet never to show which letter or digit I typed, so that nothing I type is readable from my screen or a screen share.
39. As a developer who types secrets in a terminal, I want Anonymous Typing in terminals and a manual Privacy Shield switch, so that prompts Windows cannot recognize as passwords (such as `sudo` or `ssh`) do not reveal my keys.

### Unified Settings, Persistence & Clean UI

33. As a user, I want all application settings managed in one unified C# Settings Store and reflected immediately across active stages, so that configuration never drifts out of sync.
34. As a user, I want all Desk Activity progress (fishing inventory, aquarium fish, piano history, wardrobe unlocks, daily typing counts) stored in a C#-owned portable Progress Store rather than browser cache, so that clearing WebView2 cache or moving the folder never erases my progress.
35. As a user who values a clean native desktop aesthetic, I want zero Unicode emoji characters across the entire application, replaced by crisp minimalist vector icons and clean typography. The Bubble Menu already uses vector icons; the remaining work is the System Tray, `MainWindow`, `PetWorld`, key symbols, and vendored Desk Stage code.
40. As a user, I want a damaged or outdated save file to be recovered from a backup and never silently replaced, so that a crash or a downgrade does not cost me my progress.
41. As a Vietnamese-speaking user, I want every new surface, including the 3D stage and its activities, in Vietnamese like the rest of the app, so that no Chinese or English text from KuroCat leaks through.

## Implementation Decisions

### Runtime core

- **Platform**: Move all projects from .NET 8 to .NET 10 LTS first; .NET 8 support ended on 2026-11-10. `ArchitectureBoundaryTests` asserts `net8.0` target frameworks and changes with it.
- **Shared Runtime Coordinator**: A single C# coordinator, extracted from `MainWindow`, owns Stage Mode, the global keyboard hook, the tray icon, the runtime loop, typing-audio arbitration, Privacy Shield, Game Guard, Anti-Cheat Safe Mode, and Companion Session routing. Desk Only depends on this extraction, so it is the first ticket.
- **Single instance**: One running instance per data root. A second launch brings the first forward and exits. `--hook` runs are exempt and branch off before any WPF initialization.
- **Window order**: One component owns topmost order for both stages, replacing the `EnsureAboveTaskbar` call `MainWindow` makes every 150 ms. It stops raising windows while a fullscreen app is in front.
- **Audio**: Typing, effects, and alerts are three channels with their own volume and mute. Playback must allow overlapping sounds; the current `SoundPlayer` cannot, because each new sound stops the previous one.

### Input and safeguards

- **Input Hook**: The keyboard hook runs on its own thread and only queues events, because Windows silently removes slow hooks. It emits key down/up with a key code, never text. Pointer position is polled as today; mouse buttons and wheel use Raw Input. No low-level mouse hook is added.
- **No typed characters on screen**: The 2D letter/digit bubbles are replaced by neutral icons, and `showKeyBubbles` is off in the 3D engine.
- **Input levels**: The host decides, per focused element, what the stages receive:

  | Level | When | What stages receive |
  |---|---|---|
  | Normal | Default | Key codes |
  | Anonymous Typing | Terminals (editable list), and any newly focused element until it has been checked | Every key replaced by one neutral key code |
  | Privacy Shield | Password field, protected apps (password managers by default, editable list), or manual switch | Nothing, plus the eye-cover pose |
  | Off | Anti-Cheat Safe Mode | Nothing is read at all |

- **Privacy Shield Module**: Uses Windows UI Automation (`IsPassword`) on focus changes, plus the Win32 `ES_PASSWORD` style. Office and graphics apps, where UI Automation is known to hang, use the Win32 check only. Once raised, the shield stays until focus leaves the element, so "show password" does not lower it. If a check fails or times out, the element stays at Anonymous Typing. The UI describes this as best effort, not a guarantee.
- **Game Guard**: Triggers when the foreground window covers a whole monitor, excluding the Windows shell. It does not try to tell games from videos or slideshows; 30 FPS is harmless for those. It never detaches hooks by itself.
- **Anti-Cheat Safe Mode**: Manual only, toggled from the tray or settings. It unregisters the keyboard hook and Raw Input, stops cursor polling and `GetAsyncKeyState`, hides the Desktop Stage, and disposes the Desk Stage. Turning it off restores the previous Stage Mode. The UI makes no promise about any specific anti-cheat product. Companion Sessions read no input, so in this mode the server keeps receiving (also after a launch in the mode) and the chimes still play; only the session stack is hidden, with the rest of the pet.
- **Input reset**: Whenever input stops or resumes (shield, safe mode, hook reinstall, session lock), the host sends `input_reset` so no 3D key stays pressed.

### Desk Stage

- **Host window (ADR-0007)**: A native WinForms `Form` hosting a `CoreWebView2Controller`, in its own project that alone references the WebView2 package. The pet project keeps zero package references. The window is created only in Desk Only or Dual Stage.
- **Window behavior**: Transparent through DWM blur-behind with an empty region. It has a locked state (everything clicks through) and an unlocked state where only the pet and controls take clicks, using a cursor poll every 30 ms and a page hit test. Dragging uses `app-region: drag` on the keyboard and desk only, because a drag region receives no clicks; clicking the cat pets it. Opening it returns focus to the previous window. It is never left cut off by a screen edge: after a drag, a restore, a zoom change or a display change it is pushed back inside the work areas.
- **Lock**: Unlocked by default. The tray, the right-click menu, and `Ctrl+Alt+Shift+K` toggle the lock. The shortcut is registered only while the Desk Stage is open. If another application holds it, Settings says so and the tray still unlocks.
- **First-run defaults**: 65% layout with a mouse, bottom right of the primary monitor just above the taskbar, 100% zoom. Zoom runs from 50% to 200% and is changed in Settings.
- **Controls**: The tray switches Stage Mode and the lock. A native right-click menu on the cat offers lock, switch skin, open wardrobe, and close. Everything else, including the wardrobe, is in the C# Settings window. The page has no control panel of its own.
- **Dual Stage roles**: Both stages always wear the same skin: there is one skin setting, and changing it changes both at once. The Desk Stage cat types along, and the Desktop Stage cat roams and does not use its typing pose.
- **Startup**: The last Stage Mode is restored. The Desktop Stage appears first when it is part of that mode, and the Desk Stage loads after it. New users start in Desktop Only.
- **WebView2 lifecycle**: A missing runtime keeps Desktop Only running and shows the guidance message. After a browser or render process crash the stage is recreated once; a second crash within a minute returns to Desktop Only with a message. Disposal waits for `BrowserProcessExited` with a timeout.
- **Web security**: Local assets are served through a virtual host. The page may not navigate or open windows outside it, and the host accepts bridge messages only from that origin. Content Security Policy: `default-src 'none'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; connect-src 'self' data: blob:; media-src 'self' blob:; font-src 'self'`.
- **Sound**: The page is silent except inside an open Desk Activity, whose sounds upstream generates in code, with no sound file. The page plays those at the volume and mute of the effects channel, which the host sends with `sound_changed`, and starts them without a click. The C# core plays every other Desk Stage sound, typing included, so nothing is heard twice.
- **Wardrobe**: Four slots (head, face, neck, headset), one item each, remembered per cat in the Settings Store. Items keep their upstream colors. Items earned by knitting or fishing are shown dimmed with how to earn them, or "Sắp có" while that activity is not built.
- **Companion Sessions**: While the Desk Stage is open, the session stack, notes, and moods move to it, and return to the Desktop Stage when it closes. The existing native views draw the stack and notes in a small click-through window that follows the Desk Stage, so their look exists once. The page receives only the pose. The cat types along while an agent is coding, and the user's own keys take priority.
- **Vendored engine (ADR-0008)**: KuroCat is vendored as one cluster at commit `b83b31b`, with a listed patch set: remove GLB skin import (the only Tauri import in the core cluster), BigFish, Naiwa, hard-coded emoji, and `localStorage` use; add Vietnamese strings.
- **3D cats**: Every 2D skin has a 3D cat. `xiaohei` and `calico` have hand-tuned configurations; any other skin, the user's own included, is built from the fur, ear, pupil, blush, stripe, and patch colors of its 2D version, which the host sends with `settings_sync`. All are plain KuroCat skin configurations, with no new model and no engine change. Xiaohei is black with tall ears, green inner ears, and large white eyes with round black pupils. Tam Thể is cream with one orange and one black side, a banded tail, and dark round eyes. KuroCat's own `black` and `ragdoll` are not offered. First render: [Tam Thể](../research/images/desk-calico.png). Pictures of Xiaohei are not kept in this public repository.
- **Knitting**: Off by default and exposed as a setting. It keeps the cat awake, which prevents the engine from lowering its frame rate, and costs about 9 times the CPU of a sleeping cat. Knitting time still counts toward its unlocks when on.

### Host Bridge

- **Envelope**: Every message is JSON with a protocol `version`, a `type`, and a payload. An unknown type or version is ignored and answered with `bridge_error`; it never crashes either side.

  | Direction | Messages |
  |---|---|
  | Page to host | `desk_ready`, `load_progress`, `save_progress`, `request_resize`, `request_place`, `activity_changed`, `request_keyboard`, `hit_test_result`, `cat_petted`, `menu_requested`, `bridge_error` |
  | Host to page | `settings_sync`, `progress_section`, `save_result`, `input_event`, `input_reset`, `privacy_changed`, `game_guard_changed`, `companion_pose`, `hit_test`, `open_activity`, `close_activity`, `casts_changed`, `sound_changed`, `typed`, `wand_view`, `bridge_error` |

`load_progress`, `save_progress`, `progress_section`, and `save_result` carry the sections the page owns; `progress_section` is also sent unasked when the user clears them. `open_activity` (`activity`) and `close_activity` carry the choice made in a menu. The page answers with `activity_changed` (`activity`, `open`) once the chunk is open, or with `open` false when it could not open it, and then asks for its size with `request_resize` (`width`, `height`, in pixels at 100% zoom and scale). The host accepts a size only for an activity the page reported open, and holds it between the size of the keyboard layout and 640x520. `typed`, with an empty payload, says that one key of the typing count was pressed. The page hears of Game Guard through `game_guard_changed`, and pauses the activity while it is on. `casts_changed` (`earned`) and `sound_changed` (`effects`, 0 to 1) answer the load of the `fishing` section (the `cafe` section: `sound_changed` alone) and follow every change.

- **Teaser wand messages**: While the wand is the open activity the host sends `wand_view` when it changes: `areaWidth`, `areaHeight` (the work area of the screen the game opened on), `left`, `top`, `width`, `height` (the window of the cat) and `pointer` (`x`, `y`, or null on another screen and while the scene stands still), all in pixels at 100% scale from the corner of the work area. The page asks with `request_place` (`x`, `y`, the corner of the window), at most once a frame. The host takes it only while the wand is open and both numbers are finite, holds the whole window inside the work area, and never saves the place.
- **`input_event`** covers key down/up, mouse button down/up, wheel, and pointer move. Pointer positions are absolute and normalized to the monitor, not deltas.

### Desk Activities

- **Lazy loading**: Each activity is its own chunk loaded when opened. One arbiter allows a single active activity and resizes the window to fit.
- **Opening and closing**: "Hoạt động" in the right-click menu of the 3D cat and in the tray menu opens and closes them. Choosing another closes the first. A change of zoom or keyboard layout, a page reload or crash, and turning the stage off close the open one. While one is open the window cannot be dragged, and the cat does not knit. Chosen from the tray while the Desk Stage is off, it turns the stage on. Knitting is a switch in Settings, not an entry there.
- **Window size**: Each activity has its own size, at most about 640x520 at 100% zoom, and follows the chosen zoom. The window grows around the middle of its bottom edge, stays inside the work areas, and returns to where it was when the activity closes. The exact sizes come from a trial the user has seen.
- **While the user does something else**: An activity stays open while the user types elsewhere, and while the stage is locked it runs on without taking clicks. A fullscreen app in front pauses it, and no cast is lost.
- **Companion Sessions**: The cat acts out no session while an activity is open. The overlay and the alerts are as before.
- **Clearing**: "Xóa tiến trình hoạt động" in Settings, after a confirmation, empties every activity section and so locks earned items again. "Đặt lại số đếm" resets only the typing counts and leaves casts, fish and earned items alone.
- **Fishing + aquarium**: The host owns casts earned from typing; the fishing section owns casts spent. The aquarium, a separate window upstream, opens inside the Desk Stage in place of the fishing scene. Only the 3D tank is bundled. The cat fishes by itself unless the user takes the rod. "Bể cá" in the fishing bar opens the tank and "Về câu cá" goes back; on the way in the cast on the line is given back, and the desk is not drawn while the tank is shown.
- **Aquarium**: The tank holds one fish for each of the 12 tank species ever caught, derived from the catch counts, so it has no section of its own. Upstream's rule applies: a fish of the tank gives no treat when caught (the drumstick still does), and every duplicate can be traded for the treats of its species. The `fishing` section holds `traded`, the duplicates already traded per species, saved in one step with the treats; the catches never go down, so crowns and their casts stay. The quality star of a fish is not stored, so upstream's extra treat for a three-star fish is not given.
- **Casts**: A key counts as it does for the typing count, so Anonymous Typing earns and the Privacy Shield does not. A mouse button counts under the same rule; the wheel does not. Inputs count while the Desk Stage is off. A new player starts with 5 casts, and keys typed before milestone 4 earn none.
- **Catches**: The 15 solo catches at upstream's odds, including the gold crown (1%) and the diamond crown (0.2%), each a wardrobe item. The 10 catches of online co-op fishing are left out.
- **Cat café**: Each key typed while it is open speeds up the brew by 0.08 seconds, also at Anonymous Typing and never behind the Privacy Shield; the host says only that a key was counted (`typed`), by the rule of the typing count, so a modifier or auto-repeat brews nothing. Names and notes of the 12 drinks are in Vietnamese without emoji. A fullscreen app stops the brewing. Behind the Privacy Shield the scene stands still, as upstream. Closing drops the brew in progress; the cups on the tray, the counts and the log stay, but a tray cup drawn by hand shows the printed art afterwards. The page owns the `cafe` section: the date of the counts, cups today and in total, cups per drink, the last 24 cups of today, the three cups of the tray, the chosen drink and the ambience. The counts of today start over at local midnight. Online co-op latte art is left out.
- **Piano**: Three ways to play. "Gõ thành nhạc" is upstream's `seamless` mode: each `typed` message plays the next step of the piece, and after 1.65 seconds without one the cat plays on by itself. "Tự chơi" reads the keyboard of the page: 30 keys from C3 to F5, by physical key. "Mèo đàn" has the cat play alone. Only "Tự chơi" takes keyboard focus: the page says so with `request_keyboard` (`held`), which the host accepts only while the piano is open, and every ending gives focus back. Over a fullscreen app or behind the Privacy Shield nothing is taken, and a click takes it once that has ended. Keys are never read from the global hook, so notes are not typed into another app. Eighteen pieces whose source states public domain, CC0 or CC BY are bundled; after the end of one, another is picked at random, as upstream. A fullscreen app and the Privacy Shield stop the music, and clicks on the keys are silent then. The page owns the `piano` section: the way to play, the piece, and how often each piece was played to its end. Without one it opens in "Tự chơi" with "Für Elise". The piano draws 30 frames a second.
- **Teaser wand**: The play area is the screen the Desk Stage stands on when the game opens, as upstream: the cat's usual window, keyboard hidden, moves over its work area after the pointer, and goes back to where it was when the game ends, however it ends. The pointer of Windows is never replaced or hidden, so there is nothing to restore after a crash; the wand is a window of ours that hangs from it, takes no click, scroll or focus, and exists only during the game. A click lands on the cat only. A bar with the number of catches and "Đóng" shows at the bottom of the cat's window while the pointer is on the window, and the cat waits while the pointer is on the bar. No sulk lasts more than 12 seconds of waving. A fullscreen app or the Privacy Shield stops the scene and hides the wand.
- **Unlocks**: Upstream rules are kept: 5,400 seconds of knitting each for the Santa hat and scarf, and the crowns from fishing. The host derives them from the `knitting` and `fishing` sections, so nothing is stored twice.

### Companion Session

- **Enablement**: Off until the user connects a tool or turns it on; it then works in every Stage Mode. The port defaults to `27420` and can be changed. If it is busy (KuroCat uses the same one), settings show the error and the server stays off.
- **Deferred tools**: Cursor and Windsurf support is deferred out of milestone 2, and Codex is on hold since 2026-12-30. Their rows below record what is known, not what works today: only Claude Code and Antigravity can be connected.
- **Chimes**: The finished chime has its own switch, apart from the alert channel's volume and mute, which still apply to it.
- **Hook Relay (ADR-0009)**: `XiaoheiDesktopPet.exe --hook --source <agent>` reads stdin, sends source, session id, event, and project folder name, and drops everything else. It always exits 0 within 2 seconds with empty stdout, whether or not the pet is running; for Antigravity it answers its three events with an empty JSON object.
- **Agent support**: Each agent has its own mapping to the common states.

  | Agent | Route | Approval alert |
  |---|---|---|
  | Claude Code | Command hook | Yes (`PermissionRequest`) |
  | Codex (on hold) | Command hook; the user must approve it in Codex first | Yes (`PermissionRequest`) |
  | Windsurf (deferred) | Command hook | Yes (`PermissionRequest`); documented for the Devin CLI, to be confirmed |
  | Cursor (deferred) | Command hook | Not documented, shown as unsupported |
  | Antigravity | Command hook | Not documented, shown as unsupported |

- **Request protection**: All routes require an allowed `Host`, no `Origin` header (403 otherwise), a JSON content type, a body of at most 64 KB, and the per-install token. Text from agents is length-limited and rendered as plain text.
- **Event request**: `POST http://127.0.0.1:<port>/events` with `Authorization: Bearer <token>` and a JSON object holding `source`, `sessionId`, `event`, and `project`. The token is in the `companion-token` file under the data root. While the server listens, the named memory `Local\<pet instance key>-companion` holds the port; it vanishes with the pet, so a caller that cannot open it sends nothing. Events sent by hand use the source `manual` with `thinking`, `coding`, `waiting-approval`, `done`, `error`, or `end`.
- **Session stack**: At most four sessions are shown. When a fifth arrives, finished sessions leave first, then the least recently updated. Sessions waiting for approval are never evicted; if all four are waiting, a "+N" count shows the rest.
- **Expiry**: 180 seconds without an update while active (60 for Antigravity, which reports nothing when the user cancels a turn), 6.5 seconds after Done, 8.5 seconds after Error. Waiting Approval stays until the next event, with a 30-minute limit.
- **Config installer**: Backs up the agent's config, merges only its own entries, is safe to run twice, and removes exactly what it added.
- **MCP**: `POST http://127.0.0.1:<port>/mcp`, behind the same request protection, answered in plain JSON with no session. It supports revision 2026-07-28 and the last `initialize`-based revision before it (2025-11-25).
- **MCP tools**: `set_mood` (`happy`, `love`, `celebrate`, `sad`, `angry`, `surprised`, `sleepy`; on the 2D pet particles for 6 seconds, with a happy face for the first three; the 3D cat plays the closest reaction its engine has) and `show_note` (one plain-text note or milestone, at most 140 characters, on screen for 10 seconds, never stored). Each kind is accepted once per 2 seconds. A tool says only whether it was shown. While the pet is hidden, in Anti-Cheat Safe Mode, or covered by an application under Game Guard, nothing is shown then or later, and the Privacy Shield pose wins over a mood.

### Persistence (ADR-0010)

- **Location**: `Data/` beside the executable, falling back to `%LocalAppData%\XiaoheiDesktopPet\`. The WebView2 user data folder is set explicitly under the same root.
- **Files**: Versioned JSON, written to a temporary file and swapped in atomically, with one `.bak`. An unreadable file is set aside and the backup is loaded, with a notice to the user. A file from a newer app version is left untouched and the app runs without saving.
- **Section ownership**: Each Progress Store section has one writer. `typing` (counts and, with fishing, casts earned) belongs to the host; `fishing`, `aquarium`, `piano`, `cafe`, and `knitting` belong to the page. `save_progress` carries one section and the revision it was based on. A stale revision is refused, and the reply includes the current section. The host validates size and shape before saving, and refuses a bad save the same way. `typing`, `fishing`, `cafe` and `knitting` are in use; `piano` comes with its activity, and `aquarium` is not used.

### Visual system

- One C# Settings window, the Bubble Menu, the tray menu, and Companion Session overlays are driven by the Settings Store. Native surfaces use WPF `PathGeometry` icons and the Desk Stage uses inline SVG. State is always shown by icon or text as well as color.

## Performance Targets

Reference machine: Windows 10, Intel UHD 630, 100% scale. Measured values come from the prototype running the real KuroCat cat with simulated keys, for 14 to 20 seconds per state.

| Measure | Target | Prototype | Finished stage, 2026-12-29 |
|---|---|---|---|
| Typing, any layout | at least 55 FPS | 60 FPS | Open: 32 FPS, every frame the remote display offered |
| Key received by page to frame drawn, p95 | at most 33 ms (50 ms under Game Guard) | 17 ms (32 ms) | 32 ms at 32 FPS; Game Guard not measured |
| CPU while typing | at most 60% of one core | 44–51% | Open: 24–33% at 32 FPS; 2026-12-31, two physical screens, both cats: 57–58%, see below |
| CPU asleep, knitting off | at most 5% of one core | 3% | 4% (2–5%) |
| WebView2 private memory, no activity open | at most 300 MB | 189–221 MB | 180–208 MB |
| Open Desk Stage | at most 5 s | 3–4 s | 0.7–1.5 s |
| Release after closing | at most 5 s | 0.5–2.6 s, simple test scene | Up to 0.9 s, from three normal closes |
| Desk Activity open | at least 30 FPS, at most 60% of one core and 500 MB for WebView2 | Not measured | 2026-12-31: 17–18% and at most 377 MB; 30.7 FPS fishing and cat café; aquarium 16–23 FPS at 32 Hz before its frame limiter was changed, 30 FPS at 59 Hz, see below. 2027-01-01, piano in "Mèo đàn", Debug build, one run of a minute: 30 FPS, 34%, 190 MB private working set (302 MB private bytes), 179 MB 10 s after closing; at 60 FPS before the cap, 91%. 2027-01-01, teaser wand in a chase, one run of a minute: 59.9 FPS, 51%, 244 MB |
| After closing an activity | back under the 300 MB above within 10 s | Not measured | 2026-12-31: 229–284 MB at 10 s, 222–264 MB at 60 s; after ten openings 218–238 MB |
| Desktop Only | No WebView2 process; startup and memory no worse than before this work | Baseline to be recorded in milestone 1 | No WebView2; opens in 0.8 s, 39–49 MB; before: 0.8–1.1 s, 49 MB |

The finished stage was measured over Remote Desktop, whose display ran at 32 Hz even without the pet. Typing was Dual Stage with simulated keys for 5 minutes, both pets counted. Those keys went into the page only, so the host and the 2D pet never saw them.

The 2D pet was measured again on 2026-12-31 on two physical screens (2560x1440 and 2048x1152 at 100%, 59 Hz), on the Windows 11 machine of milestone 3: a throwaway build that types inside the host, with a fixed random seed, two runs of 30 seconds each. Before and after are the pet window drawn by the GPU and, in Dual Stage, in software; CPU is the pet and WebView2 together.

| Both screens | Before | After |
|---|---|---|
| Both cats, typing | 62–64% | 57–58% |
| Both cats, at rest | 49–54% | 46–48% |
| Pet process memory, both cats | 284–325 MB | 109–119 MB |

- The GPU copies every changed area of a transparent window back to memory. With seven 2D cats pinned far apart across both screens, the pet alone took 44–46% of a core at 32–34 FPS, against 27–30% at 59 FPS side by side; in software 38% at 59 FPS. One visual per cat made it worse.
- Desktop Only keeps the GPU: there the 2D pet reacts to keys, and in four runs across both screens typing took 38–50% in software (32–59 FPS) against 34–40% (59 FPS). Sharper or cheaper sprite scaling was not the cause. On one screen it took 26–32% against 25–26%.
- Drawing Desktop Only in software as well is open as a choice: less CPU at rest (26–28% against 30–31% across both screens), no frame drop with the pets far apart and about 200 MB less memory, for that typing cost.
- On one screen with both cats, the totals were not lower: 41–51% before, 46–54% after, the difference in WebView2.
- Reading raw mouse input with the 3D cat off showed no cost while the mouse moved (15% with it, 16% without, one run of each, mouse movement not recorded).

The activities were measured on 2026-12-31 on a Release build, on the Windows 11 machine of milestone 3 (stronger than the reference machine), again over Remote Desktop at 32 Hz: 100 to 120 seconds each, host input kept from the page, CPU of the pet and WebView2 together.

| Activity | FPS | CPU, one core | WebView2, median / max | 10 s after closing | 60 s after |
|---|---|---|---|---|---|
| Fishing, the cat by itself | 30.7 | 17% | 296 / 303 MB | 229 MB | 222 MB |
| Fishing by hand | 30.7 | 18% | 295 / 309 MB | 232 MB | 229 MB |
| Aquarium, 12 species | **22–23**, 16 in another run | 18% | 362 / 377 MB | 284 MB | 264 MB |
| Cat café, brewing | 30.7 | 18% | 284 / 343 MB | 235 MB | 228 MB |
| Knitting (a setting, not an activity) | 28–29 | 12% | 217 / 267 MB | | |

The tank waited 33 ms after each frame, which skips whole screen refreshes: 16–23 FPS at 32 Hz and, by calculation, 25 at 75 Hz. It now counts from when each frame was due, which a test holds at about 30 from 32 to 165 Hz. On the physical 59 Hz screen the tank drew 30 FPS before and after, at 24–34% of a core and at most 392 MB; ten seconds after closing it held 265–316 MB (one of four runs over 300), and 233–250 MB after sixty. The other frame rates in the table are the ones a 32 Hz display allows.

## Testing Decisions

- **What makes a good test**: Tests must assert observable external behavior at module boundaries (state transitions, persisted JSON files, HTTP/MCP responses, outbound Host Bridge payloads) rather than internal implementation details, private fields, or rendering internals.
- **Three high-level C# boundary seams**:
  1. **Runtime Core Orchestrator Seam**: Exercise the coordinator through thin fake OS ports (synthetic input, focused-element signals, fullscreen signals) and a temporary directory. Cover Stage Mode transitions, all four input levels including unchecked and timed-out elements, `input_reset`, Game Guard throttling, Safe Mode calling no input port at all, audio channel arbitration, single instance, and persistence: section revisions, atomic writes, corrupt files, newer versions, and the read-only fallback.
  2. **Local Companion Server Seam**: Boot the real server on a free loopback port chosen by the test (`HttpListener` does not support port 0). Cover hook and MCP requests, rejection of a foreign `Host`, any `Origin`, a missing token, a wrong content type and an oversized body, a busy port, stack order, eviction with waiting sessions, expiry using a fake clock, priority-stage routing, and alerts. Run the Hook Relay as a real process and assert exit code 0, empty stdout, and the 2-second limit with the server running, stopped, and hanging.
  3. **Host Bridge Contract Seam**: Feed raw inbound JSON into the dispatcher without a live WebView2 window, including `load_progress`, stale `save_progress`, unknown types, and wrong versions, and assert outbound messages and persisted updates.
- **Architecture tests**: The pet project still has zero package references, only the Desk Stage project references WebView2, and no source or bundled file contains emoji, `@tauri-apps`, BigFish, or Naiwa assets.
- **Frontend contract tests**: Lightweight Vitest unit tests in the Desk Stage sub-project for Host Bridge serialization and activity chunk routing.
- **Manual checks on Windows**: Transparency, click-through, dragging, focus, 3D fidelity, hats fitting Xiaohei's tall ears, and the performance targets, on Windows 10 and 11 at 100%, 150%, and mixed-DPI monitors.
- **Prior art**: Follow the existing xUnit boundary-testing patterns (architecture boundary tests, fake OS/process/debounce ports, temporary-directory tests).

## Delivery

Each milestone ships on its own. Later milestones do not start until the gate before them passes.

1. **Shared core**: .NET 10, coordinator extraction, Settings and Progress Stores, Privacy Shield, Game Guard, Safe Mode, audio channels, typed-character removal, emoji cleanup.
2. **AI companion**: Server, Hook Relay, config installer, status stack on the Desktop Stage. MCP follows as a separate step. Needs no 3D work. Cursor and Windsurf are not part of it.
3. **Desk Stage**: Host window, Host Bridge, 3D cat, keyboards, wardrobe.
   *Gate*: the prototype passes on Windows 10 beside the Desktop Stage and at 150% scale; the asset inventory is complete for everything bundled. The Windows 10 part passed on 2026-12-29, and Windows 11 with two monitors at 100% and 125% on 2026-12-31.
4. **First activities**: Fishing with aquarium, cat café, and the knitting setting.
   *Gate*: each builds from the vendored cluster without Tauri or `localStorage`.
5. **Later activities**: Piano and teaser wand.
   *Gate*: same as milestone 4, plus cleared piano assets and a prototype of keyboard focus.

### State on 2027-01-01

| Milestone | State | Open |
|---|---|---|
| 1. Shared core | On `main` | Password fields in Firefox were never tried |
| 2. AI companion | On `main` for Claude Code and Antigravity | Codex (hooks and MCP entry) is on hold |
| 3. Desk Stage | On `main` | Sharpness at 150% with the finished cat; typing CPU in Dual Stage across two screens with a longer run (57 to 58% in 30-second runs on 2026-12-31; 73 to 81% in an earlier 5-minute run is not explained); FPS and typing CPU on the reference machine with a physical 60 Hz screen; hours-long use; the text of the missing-page and missing-Runtime notices |
| 4. First activities | On `main`, tried by hand, measured over Remote Desktop | Frame rates and CPU of the other activities at a physical 60 Hz screen; all of them on the reference machine |
| 5. Later activities | On `main`. The teaser wand and a trial of the piano were played by hand | Real keys in "Gõ thành nhạc"; an input method swallowing notes in "Tự chơi"; the wand at 125% scale; both on the reference machine and over a long run |

Milestone 4 still has these gaps in the code:

- Upstream states no source for its fish pictures, so fishing draws its own.
- The performance targets of an open activity are proposals. The trials of 2026-12-31 met CPU and, but for one run of the aquarium ten seconds after closing, memory.

## Out of Scope

- **Online KuroCat services**: Online Visit multiplayer/co-op, remote Skins Plaza, remote Skills Plaza, community leaderboards, telemetry, and promotional banners.
- **Cross-platform builds**: macOS, Linux/Kylin, LoongArch, and Android.
- **2D Desk Typing Mode & 2D Wardrobe**: Seated 2D typing mode and 2D articulated accessories for Xiaohei (deferred).
- **OBS Transparent Browser Overlay**: Local OBS streaming endpoint and chroma-key capture window (deferred).
- **Deferred from the Desk Stage**: A control panel inside the 3D page, recoloring accessories, and choosing which stage shows Companion Sessions.
- **Rust / Tauri runtime**: No Rust toolchain, Tauri CLI, or `@tauri-apps/*` packages.
- **BigFish and Naiwa characters**: BigFish has no 3D version and its source project licenses the character's likeness as CC BY-NC-SA 4.0; Naiwa carries a similar likeness risk.
- **Other KuroCat features**: Answering approvals from the pet (`/ask` bubble), GLB skin import, gamepad and drawing tablet, MIDI import, rhythm mode, piano result posters, night lamp, screen-edge peeking, and token/cost display.

## Further Notes

- **Licensing**: KuroCat's MIT license does not cover every asset it contains. The project keeps a `THIRD_PARTY_NOTICES` file and an asset inventory, and nothing is bundled until it has a row there.

  | Asset | Status | Action |
  |---|---|---|
  | KuroCat code and own models | MIT | Keep the notice |
  | Piano samples | CC BY 3.0, Alexander Holm | Credit |
  | Chopin Op. 9 No. 2 and Liebestraum scores | CC BY 4.0 | Credit |
  | Piano packs `featured` and `time-machine` | No license found for five modern pieces | Exclude |
  | Typing and cat sounds | Origin not found | Exclude; the app's own sounds are used |
  | Xiaohei likeness (2D and 3D) | Character of *The Legend of Luo Xiaohei* by MTJJ; no public fan-work terms found | Fan work for personal use. The repository holds no pictures of the character and no packaged builds are published. Get permission before any public release or commercial use |

  This is a reading of the published licenses, not legal advice.
- **Build tooling**: Node.js is required only at build time to bundle the Desk Stage assets, with its own command. The bundle is not committed. `dotnet build` works without Node.js; the Desktop Stage then runs as usual and the Desk Stage reports that its files are missing. End users need no Node.js. The WebView2 Runtime is not present on every Windows 10 machine, hence story 37.
- **Packaging**: The README builds the portable folder; it replaced the single-file instructions in milestone 3.
- **Not yet verified**: Firefox password fields, and hours-long or in-game runs. Measured since: a password field raises the shield in 6 to 21 ms in the apps tried, and the Hook Relay adds a median of 174 ms per event (worst 206 ms), but 4.2 to 4.6 s on the first run of a new copy of the executable.
