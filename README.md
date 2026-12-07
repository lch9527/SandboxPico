# SnapCar — Sandbox-only build

This copy of the MetaHackthone project contains only the **Sandbox (Workbench Build)** mode:
build a car on the compact bench, then run the downhill / factory course campaign.

- Boot scene: `Assets/MetaHackthone/Scenes/MainMenu.unity`. The menu shows only **WORKBENCH BUILD** and
  **Place / Move Play Area**.
- Build list: `MainMenu` → `DownhillSandbox`. Nothing else is shipped.
- Removed: HandFleet, Cloud Garden (garden game), Shadow Workshop / Shape of Memory, FireRescue / Emberdeep,
  `_Recovery`, sample scenes.
- Still present, because the shared `PhysicalAssembly.Runtime` assembly compiles them together with the sandbox:
  Car Workshop and Narrow Gap code, and their scenes (`Workshop.unity`, `NarrowGap.unity`). These scenes are
  **not** in the build. Several play-mode tests use `Workshop` as a test harness (CarLoadTests, DesktopTests,
  PhysicsTests, MenuPinchTests, BuildingScene*Tests, NarrowGapTests, DesignModeTests). To run them, temporarily
  add those scenes to Build Settings.
- Copied without a Plastic workspace (`.plastic`), so it is not connected to source control.
- Product name **Sandbox**, Android id `com.metahackathon2026.snapcarsandbox`: it installs next to the full game.
- Hands only: the Android manifest, Oculus and PICO project configs, `PicoBuild` and `ProjectBuilder` all keep
  hand tracking required (the main project allows controllers too).

## Resync with the main project (2026-12-07)

Sandbox code, scenes, tests and tools were brought up to date with the main MetaHackathon2026 project. This copy's
own trims were kept: the Workbench-only main menu (`MainMenu.unity`, `MainMenuBootstrap`, `MainMenuTests`), project
settings and build list, package manifest (local `PICO XR SDK`), OpenXR settings and hands-only configs. The Cloud
Garden garden game stays out.

New from the main project:
- **Background music** in the sandbox only: `Audio/Music/NikkiDreamsOfPete.wav` (Soundsnap, see `Sources.txt`),
  played by `SandboxAudioController` through the Ambience bus; volume on `Resources/SandboxSoundBank`.
- **Build and Run** (`Editor/Deploy`): one window/toolbar to build and install on Quest or PICO. Configs:
  *Sandbox (menu + workbench)* = this project's build list under its own id, and *SnapCar* = `DownhillSandbox`
  alone as `com.metahackathon2026.snapcar` (`Builds/SnapCar-Pico.apk`). Batch mode:
  `-executeMethod PhysicalAssembly.Editor.BuildRunner.BuildFromCommandLine -deployConfig SnapCar -devicePlatform Pico -release`
- Two-hand grip, level curtain transitions, PICO hand fit, motion-controller input, launch arguments, and their tests.
- The editor menu is now **MetaHackathon** (was MetaHackthone): Build and Run, Design Mode and Level Factory. Other
  authoring tools lost their menu entries upstream; run them from code (e.g. `SandboxAudioAuthoring.Build()`).

The original full-project README is kept as `README.FullProject.md`.
