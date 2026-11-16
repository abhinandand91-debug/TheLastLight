<!-- showcase-header -->
<div align="center">

<h1>The Last Light</h1>

<p><b>Colony Memory: a colony sim where your decisions are recorded, come back later as consequences, and the game shows the link.</b></p>

<img src="https://img.shields.io/badge/Unity-2021.3-000000?style=flat-square&logo=unity&logoColor=white" alt="Unity: 2021.3"> <img src="https://img.shields.io/badge/genre-colony%20sim-b08800?style=flat-square" alt="genre: colony sim"> <img src="https://img.shields.io/badge/tests-EditMode%20+%20PlayMode-2ea44f?style=flat-square" alt="tests: EditMode + PlayMode">

<p><a href="https://abhinandand91-debug.github.io/">Portfolio</a></p>

<p><img src="docs/media/shot-1.jpg" width="400" alt="The colony">&nbsp;<img src="docs/media/shot-2.jpg" width="400" alt="Specialists"></p>
<p><img src="docs/media/shot-3.jpg" width="400" alt="Expedition">&nbsp;<img src="docs/media/shot-4.jpg" width="400" alt="Colony status"></p>
<sub>Captured from the game running in Unity.</sub>

</div>

## Highlights

- **Decisions that come back:** a reactor and a food-versus-water chain record your choices and return 8 to 9 minutes later as consequences, with the causal link shown.
- **Colony Memory:** a timeline of decision and consequence cards, each able to show its cause and be responded to.
- **Specialists and an expedition:** five crew with skills, traits and stamina, and a research facility whose findings change how later crises can be answered.
- **Offline-friendly:** production continues while you are away, and major consequences are queued, never auto-resolved.
- **Tested through the real UI:** slice tests play the scenario end to end; all art is generated in code and all sound is synthesised.

---

<!-- /showcase-header -->
## About this project

A playable first cut of the vertical slice from the GDD. Unity **2021.3.45f1**. Open `Assets/LastLight/Scenes/Main.unity` and press Play.
Everything is offline and local. All art is generated in code and all sound is synthesised.

### What the slice proves
**Colony Memory**: important decisions are recorded, come back later as consequences, and the game shows the causal link.

```
Decision Record -> Persistent Flag -> Delayed Event Eligibility -> Callback -> Memory Link -> Player Response
```

#### The two chains (data in `Assets/LastLight/Resources/Data/slice.json`)
| Chain | Decision | Callback (about 8-9 minutes later) |
|---|---|---|
| **Reactor (hero)** | Activate / Study / Seal | Activate -> Reactor Surge; Study -> Research Breakthrough; Seal -> Safe but Constrained |
| **Food vs Water** | Irrigate / Protect reserves | Irrigate -> The Tanks Ran Dry; Protect -> The Crops Fell Behind |
| Energy shortage (pressure) | Reduce production / Push the generator | leads into the reactor discovery |
| Expedition (facility) | Salvage / Archive / Reactor lab / Go deeper / Leave | a revisit unlocks new options; the archive data changes how the reactor surge can be answered |

The expedition really feeds the reactor chain: only if you searched the archive and decoded it can you stabilise the reactor cleanly; otherwise you investigate blind (50% success, otherwise damage).

### Colony Memory UI
`Colony Memory` button (bottom bar): a timeline of decision and consequence cards, each with the colony time, the quote, the effect, a coloured chain bar, the state (Active / Resolved / Permanent) and, for consequences, **"This was enabled by your earlier choice: ..."** with a *Show the cause* button and a *Respond* button.

### Offline rules
- Production continues offline within resource caps; nothing is destroyed while you are away.
- Major consequences are **queued**, never auto-resolved. On return an alert explains what became eligible, and Colony Memory records that it happened while you were away.
- Playtest tools in Settings: *Fast-forward 5 minutes*, *Simulate leaving for 2 hours*, *Restart the run*.

### Playtest instrumentation (local only)
`<persistentDataPath>/lastlight_telemetry.jsonl`: `decision_shown`, `option_chosen`, `decision_time`, `callback_eligible`, `callback_investigated` (Colony Memory opened after a callback), `memory_opened`, `offline_return`, `restart`, `replay_choice` (`changed_from_first_run=true|false`), `run_complete`. Nothing is uploaded.

At the end of the scenario the summary offers **Try a different decision**, which starts a second run and records whether the tester chose a different reactor option.

### Scope of this first cut
In: 6 rooms (Command, Generator, Habitat, Hydroponics, Water Recycler, Workshop), 3 visible resources plus Materials/Rare parts, 5 specialists with skill + trait + stamina, one expedition location with a revisit, two consequence chains, Colony Stability, offline queue, telemetry, tests.
Out (by design): beliefs and loyalty, ideologies, tech tree, room merging, surface, monetisation, final art.

### Provenance
This project is a **clean codebase**. It contains no Mogul / 99Games code, data or assets. The only reused code is `LastLight.UIKit` (dialog + alert systems, written from scratch in this workspace) and small UI/art helpers. `Assets/Plugins/Demigiant/DOTween` is the free DOTween library: replace it with a fresh download from the Asset Store / demigiant.com and check its licence before shipping.

### Layout
- `Assets/LastLight/UIKit` dialog and alert systems (see its README).
- `Scripts/Core`: `GameState` (save, clock, flags), `Simulation` (resources, stamina, modifiers, stability), `DecisionEngine` (Colony Memory pipeline), `Expedition`, `Telemetry`, `Data` / `slice.json` loader.
- `Scripts/World`: colony view and the reactor chamber. `Scripts/UI`: HUD and dialogs. `GameRoot`: director.
- `Assets/LastLight/Tests`: UIKit tests plus slice tests that play the scenario through the real UI.

### Run the tests
```
Unity -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults results.xml
```
