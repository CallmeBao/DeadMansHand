# README 2 — Run the redesigned game

This is the run guide for **Dead Man's Hand 2.1**, the approved solo-only desktop redesign.
The interface remains Vietnamese. This Windows version plays offline against the AI. No server or Internet connection is needed.

## 1. Play on this PC

Double-click **PLAY-GAME.cmd** in the project root.
It opens `Build/DeadMansHand/DeadMansHand.exe`.

Alternatively, open that executable directly. Keep the EXE, its `_Data` folder,
`UnityPlayer.dll`, and the other build files together.
If you extracted the player ZIP, open `DeadMansHand.exe` directly; the Unity and
build instructions below apply to the full project folder.

1. Choose **CHƠI ĐƠN** (solo).
2. Choose **KING** or **SLAVE**.
3. Select a card with the mouse or **1 / 2 / 3**.
4. Press **KHÓA BÀI** or **Enter** to lock it. You can change your choice before locking.
5. **Esc** opens the match menu. The timer and AI pause.
6. Use **LUẬT** for rules and **LỊCH SỬ** for public reveal history.
7. At the result, use **CHƠI LẠI** to play again or **VỀ MENU** to return.

## 2. What changed

- Warm amber room, brass frames, revised menus, side selection, settings,
  instructions, in-match HUD, history and result dialogs.
- The original King/Citizen/Slave card atlas is reused intact. It is not replaced by
  the approximate cards in the generated design boards.
- A smaller scale sits on the table. Newly added debt coins fall into its pans,
  collide, produce a contact sound, and disturb the damped balance.
- **Coin means debt**, not a reward. At **4/5**, the HUD warns that one more loses.
- A player reaching **5/5 debt** receives a brief local electric-chair effect,
  followed by the result screen. Other losing conditions keep their own reason.
- **Physics Room has been removed from the playable menu.** Physics remains in
  normal matches. Historical physics/demo source is retained for reference.
- **CÀI ĐẶT → GIẢM CHUYỂN ĐỘNG** stops card/scale motion and uses static local
  sparks. There is no fullscreen flash.

## 3. Solo-only scope and sharing

This version deliberately contains **no PvP mode or networking code**. The previous
network implementation and server tools are preserved in the Git-ignored archive.
They are not included in the current source, executable, or release ZIP.

To share the game, send `Release/DeadMansHand-2.1-Windows.zip`. The recipient should
extract the whole ZIP and open `DeadMansHand.exe`. They can play offline against AI.

## 4. Open and build in Unity

1. In Unity Hub, add **this project folder**, the one containing `Assets`,
   `Packages` and `ProjectSettings`.
2. Use **Unity 6000.6.0f1** with Windows Build Support.
3. Choose **Dead Man's Hand → Open Full Game**.
4. Press Play. The scene is `Assets/DeadMansHand/Scenes/FullGame.unity`.
   UI is constructed at runtime; edit mode does not show the whole menu.
5. Choose **Dead Man's Hand → Build Windows Full Game** to rebuild.

For automated verification and a Windows build, close the project's Unity Editor
and run `Tools/Verify-And-Build.ps1` in PowerShell. It runs the rule checks and the
actual player smoke test. Screenshots and reports go into `QA`.

## 5. Where things belong

| Location | Purpose |
|---|---|
| `PLAY-GAME.cmd` | Launch the current game |
| `Build/DeadMansHand/` | Current Windows build only |
| `Release/` | Windows player ZIP and clean Unity source ZIP |
| `Assets/DeadMansHand/` | Current game source, main scene and original art |
| `docs/` | Design notes, project map and art provenance |
| `QA/FullGame/` | Build logs and rule-check reports |
| `Build/DeadMansHand/QA/` | Player smoke report and captured screens |
| `Archive/` | Previous builds, old completion copies and pre-change backups |
| `Library/`, `Logs/`, `UserSettings/` | Unity-generated local files |

Start from this folder and **PLAY-GAME.cmd**. Files under `Archive` are not the
current release. This repository now contains the current project transferred from `D:/HCMUT 261/Game DEV/DeadMansHand`. The previous repository files are preserved in `Archive/Before-Transfer-20261203-233840`. Historical archives from the source folder remain there.

## 6. If something does not start

- Missing EXE: rebuild in Unity or extract the whole release ZIP first.
- Missing data/DLL: restore the complete build folder; do not move only the EXE.
- Use `QA/FullGame/build.log` and `QA/FullGame/player.log` when reporting a problem.

Actual verification results for this revision are recorded in `docs/VALIDATION.md`.

## 7. What to put on GitHub

The active project is solo-only. Commit `Assets/`, `Packages/`, `ProjectSettings/`,
`Tools/`, `docs/`, `.gitignore`, `README.md`, `README-2-RUN.md` and `PLAY-GAME.cmd`.
Commit Unity `.meta` files alongside their assets.

Do not force-add `Archive`, `Build`, `Release`, `Library`, `Logs`, `QA` or
`UserSettings`. They are excluded by `.gitignore`. A clean source-only ZIP is in
`Release/DeadMansHand-2.1-Source.zip`; it contains no old PvP files or server keys.
No GitHub push has been performed by this redesign task.
