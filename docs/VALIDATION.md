# Redesign validation — 2026-12-03

Target: Dead Man's Hand 2.1.0, Windows x64, Unity 6000.6.0f1.
Scope: solo play only. No PvP/server build or Internet test is part of this release.

## Completed checks

- Unity Windows player build succeeded. Build report: 116,311,944 bytes.
- MatchChecks passed 439,345 assertions, including all eight legal card pairs,
  end-condition priority, commands, timeouts, refills, AI privacy and 5,000 seeded
  complete matches.
- PresentationChecks passed 31 assertions, including the preserved atlas regions.
- The player passed 14 isolated coin-physics assertions, including pan contacts,
  unequal-load tilt, settling and spawning only newly added coins.
- The actual Windows executable passed its automated smoke sequence: menu,
  UI raycasts, changing selection, pause, duplicate lock, timeout, complete match,
  results, replay/reset, both side choices, settings and tutorial.
- A real resolved turn changed four debt to five. The result remained hidden while
  the chair shock played, then appeared. Reduced motion stopped scale movement.
- The menu check found no Physics Room entry. Physics remains part of a match.
- Source scan found no NetworkSession, NetworkSmoke, ServerBootstrap, TcpClient,
  TcpListener, System.Net.Sockets, Tailscale, or server launcher references in the
  active Assets, Tools and ProjectSettings directories.
- The imported card atlas matches the original file byte for byte, SHA-256:
  `78ADA59F62EBB2A88E9DE2247CAD8E1F4CD8F009352F5B86DC0AF2F7090DF6FB`.

## Visual review

Captured and inspected the menu, gameplay HUD, tutorial, settings, five-debt shock
and defeat dialog at 1600 x 900. Fixed clipped debt counters, the duplicate room
background, timer text sizing and small-button borders. The original card artwork
is used in the game, side selection and tutorial.

Screenshots are in `Build/DeadMansHand/QA/`: `menu.png`, `playing.png`,
`scale-critical.png`, `shock.png`, `defeat-after-shock.png`, `result.png`,
`settings.png`, `tutorial.png`, and `side-selection.png`.

Hidden-window framebuffer captures were blank on this machine, so the automated
test renders the actual UI into an offscreen camera texture and verifies it is
nonblank. The test uses D3D11 and temporarily switches rendering pipelines for
capture; normal play retains its standard overlay UI/rendering configuration.
This is automated UI/logic verification, not a manual playthrough on every GPU.

## Reports and limits

- `QA/FullGame/build.log`, `build-StandaloneWindows64.txt`, `rules-passed.txt`
- `QA/FullGame/player.log`
- `Build/DeadMansHand/QA/full-smoke-passed.txt`

The player exits successfully. Unity emits a ComputeBuffer disposal warning at
shutdown in the capture test; no C# compilation or gameplay exception was reported.
macOS, Linux, web and multiplayer were not built or validated for this revision.
Old QA files may remain locally from previous work; only the files listed above
describe this solo redesign. QA, archives and builds are excluded from source ZIPs
and Git. Nothing has been pushed to GitHub.

Networking sources, tools and the unused Tailscale installer are preserved under
`Archive/Excluded-Networking-20261203-231456`. Earlier project outputs are backed
up under `Archive/Before-Design-20261203-230419`. The old OnlineDemo folder remains
in Build because its log was held open; use PLAY-GAME.cmd for the current game.
