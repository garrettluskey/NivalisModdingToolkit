# Releasing

Releases are built by [`.github/workflows/release.yml`](.github/workflows/release.yml) on GitHub-hosted
runners. The job runs inside a **private** image, `ghcr.io/garrettluskey/nivalis-modding-toolkit-refs:latest`,
which holds the reference DLLs the mod compiles against (`/refs/BepInEx/core` and `/refs/BepInEx/interop`).
Those DLLs come from the game install and must never be committed or made public.

## Refresh the refs image (after a game or BepInEx update)

1. Update BepInEx if needed, then launch the game once so BepInEx regenerates `BepInEx/interop`.
2. Start Docker Desktop. `gh` must be logged in (keyring) with `write:packages`.
3. Run:

   ```bash
   tools/publish-refs.sh            # --game-dir '<path>' if the game is not in the default Steam library
   ```

   The script stages only `BepInEx/core/*.dll` and `BepInEx/interop/*.dll`, builds the image and pushes it as
   `:latest` (what the workflow uses) and `:<yyyymmdd>-<hash>` (a record: the date of `Assembly-CSharp.dll` plus a
   hash of the DLLs and the Dockerfile). It refuses to push if the package is not private and checks again after
   the push. No workflow change is needed.

The package is linked to this repo and inherits its access, so the workflow pulls it with `GITHUB_TOKEN`
(`packages: read`). If a run fails to pull the image, open the
[package settings](https://github.com/users/garrettluskey/packages/container/nivalis-modding-toolkit-refs/settings)
and add this repo under **Manage Actions access** with the **Read** role. Keep visibility **Private**.

## Cut a release

1. Make sure the commit you want is on `main` and `dotnet test Tests/NivalisNightsMod.Tests.csproj -c Release` passes.
2. Tag that commit and push only the tag:

   ```bash
   git checkout main && git pull
   git tag v1.2.3
   git push origin v1.2.3
   ```

   Tags must match `vX.Y.Z` (a `vX.Y.Z-suffix` tag is published as a pre-release). The workflow fails if the
   tagged commit is not an ancestor of `origin/main`.
3. The workflow runs the tests, runs `build.sh --package --version X.Y.Z --game-dir /refs`, and creates the
   GitHub Release for the tag with generated notes.

To try the package locally first: `./build.sh --package --version 1.2.3` writes `artifacts/NivalisModdingToolkit-1.2.3.zip`.

## Where the zip appears

`NivalisModdingToolkit-X.Y.Z.zip` is attached to the release at
<https://github.com/garrettluskey/NivalisModdingToolkit/releases>. It is also kept for 7 days as the
`release-zip` artifact of the workflow run under **Actions → Release**.

If a run fails, fix the problem on `main`, delete the tag (`git push origin :refs/tags/v1.2.3 && git tag -d v1.2.3`)
and any partial release, then tag again.
