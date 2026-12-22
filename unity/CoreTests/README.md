# Core tests without Unity

Builds the sim (`Assets/Aphae/Core`) and the EditMode tests that use only
the sim with plain .NET, so CI can run them on every pull request
(`.github/workflows/unity-core.yml`). With the .NET 10 SDK installed:

    dotnet test unity/CoreTests/Aphae.Tests

CI adds `-c Release`, which runs the same tests over three times as fast.

- `UnityEngine/` is a stand-in for the few engine types the sim uses,
  written to behave as Unity does where it matters (rounding, rectangle
  edges, `==` on vectors, JSON fields). If the sim starts using another
  one, the build fails until it is added here.
- A test file with `using Aphae.Game` or `using Aphae.EditorTools` is left
  out by default. The project explicitly includes `CornerSaveTests` and
  the production `Game/CornerSave.cs`. They only need file IO, JSON and
  warning output. New sim test files are picked up automatically.

The Ubuntu corner job requires passing save, rhythm and drop suites.
The macOS job builds the watchdog and runs `Tools/Corner/input-test.m` against
the panel with an invisible window at each size. This checks AppKit
event routing up to the commands sent to the player. The socket, Unity
rendering, physical Escape key and focus in another app still need a
local Mac check with a built player.

Passing here does not mean the project compiles in Unity: the view, the
editor tools and their tests are only checked by the Test Runner there.
Unity ignores this folder, since it is outside `Assets/`.
