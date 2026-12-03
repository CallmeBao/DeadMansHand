# Project map

The active Unity project stays in its existing D: folder. The redesign does not
create another competing game project.

## Current source

- `Runtime/MatchRules.cs`: rules and AI, independent of rendering.
- `Runtime/MatchTable.cs`: player menus, HUD, tutorial, settings and result sequence.
- `Runtime/ApprovedDesign.cs`: original atlas regions, brass UI geometry, scale
  drawing and local electric-chair effect.
- `Runtime/MatchPresentation.cs`: art lookup, sounds and private coin physics world.
- `Editor/FullBuild.cs`: main scene and build entry points.
- `Editor/MatchChecks.cs`, `PresentationChecks.cs`: automated rule/presentation checks.
- `Resources/ApprovedArt`: unchanged original card atlas and room PNGs.

The earlier three-turn demo files (`DemoTable`, `CardRules`, `SparePhysics`, demo
scenes and their checks) are historical source. They are not the current release
scene. `CardSpring` remains shared with the current game.

## Archives

The installation records a dated pre-change backup and moves old `Completion`,
`DemoBuild`, and the previous desktop build under `Archive`.
The older `Build/OnlineDemo-20261203-164633` copy is retained because its server
log was held open; it is not the current game. No originals are deleted.
`Build/DeadMansHand` is the current build.

Unity-generated `Library`, `Logs` and `UserSettings` stay where Unity expects them.
Do not move `Assets`, `Packages` or `ProjectSettings` away from the project root.

The old networking sources, server tools and server launcher are preserved under
`Archive/Excluded-Networking-*`. They are excluded from Unity compilation and Git.
The unused Tailscale installer and its install log were moved there as well;
`Tools` now contains only the current build/verification script.
