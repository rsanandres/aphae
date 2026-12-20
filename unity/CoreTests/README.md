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
  out, because it needs the engine. The build prints both lists. New test
  files are picked up without any change here.

Passing here does not mean the project compiles in Unity: the view, the
editor tools and their tests are only checked by the Test Runner there.
Unity ignores this folder, since it is outside `Assets/`.
