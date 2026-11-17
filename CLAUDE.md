# Landlord Ascension: Idle Rise Empire

Satirical idle tycoon about real estate. Android first (Unity), iOS later. Solo dev + AI, zero budget.
The user communicates in Russian; design docs are in Russian, code and identifiers in English.

## Where things are
- `Docs/` — living GDD (source of truth for mechanics). Start with `Docs/README.md`.
  - `Docs/11_Implementation_Plan.md` — engineering plan: tasks, order, done-criteria.
  - `Docs/10_Decisions_OpenQuestions.md` — decision log (D-xxx) and open questions (Q-xx). Check open questions before implementing a related system.
- `Tools/BalanceSim/` — Python balance simulator (reference implementation of the economy).
- Unity project lives in the repo root: `Assets/`, `Packages/`, `ProjectSettings/`.
- Editor: **Unity 6000.6.1f1**, URP 2D, Input System, uGUI + TextMeshPro.

## Architecture rules (Docs/08_Tech_Unity.md §2)
- `Assets/_Project/Scripts/Core` → asmdef `Landlord.Core`, `noEngineReferences: true`. Pure C#, no `UnityEngine`. All game rules live here.
- `Services` (`Landlord.Services`) — interfaces + implementations for save, ads, IAP, analytics, time, remote config. Every service has a Mock.
- `Presentation` (`Landlord.UI`) — MonoBehaviour views/presenters. UI **reads** state and **sends commands**; it never mutates `GameState` directly.
- `Bootstrap` (`Landlord.Bootstrap`) — `GameRoot`, the composition root (manual DI) and the only `Update()` loop.
- `Editor` (`Landlord.Editor`) — editor tools (setup, balance importer, simulator window).
- `Tests/EditMode` (`Landlord.Core.Tests`) — NUnit tests for Core.
- `GameState` changes only inside Commands/Systems. Time advances only through `Simulation.Advance(state, dt)` — online, offline and the simulator share it.
- No magic numbers in code: balance values come from `BalanceData` (→ `BalanceConfig` asset → Remote Config later).
- Big numbers are `double`.

## Workflow
- One system = one task: code + EditMode tests + doc update.
- When a mechanic changes: edit the relevant `Docs/` file and add a row to the Decision Log in `Docs/10`.
- After finishing a task from `Docs/11_Implementation_Plan.md`, tick it there.

## Commands (Git Bash; `UNITY` = "/c/Program Files/Unity/Hub/Editor/6000.6.1f1/Editor/Unity.exe")
- EditMode tests: `"$UNITY" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults Logs/editmode.xml -logFile Logs/tests.log`
  (fails if the project is open in the Editor — then run tests from Window ▸ General ▸ Test Runner).
- PlayMode tests (+ renders `Logs/ui_v0.png`): same command with `-testPlatform PlayMode -testResults Logs/playmode.xml`
- Re-apply project settings: `"$UNITY" -batchmode -quit -projectPath . -executeMethod Landlord.EditorTools.ProjectSetup.Configure -logFile Logs/setup.log`
- Balance sim: `python Tools/BalanceSim/sim.py --preset tuned --days 42`
- C# parity reference: `cd Tools/BalanceSim && python parity.py` → `parity/core_active.csv` (regenerate when a system lands in both sims; `ParityTests` must stay within 5%). C# sim UI: Landlord ▸ Balance ▸ Simulator.
