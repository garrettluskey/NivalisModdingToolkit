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

## Where the zips appear

Each release at <https://github.com/garrettluskey/NivalisModdingToolkit/releases> carries:

- `NivalisModdingToolkit-X.Y.Z.zip`: manual install (extract into the game folder); also for Nexus.
- `NivalisModdingToolkit-X.Y.Z-thunderstore.zip`: the ready Thunderstore package (`manifest.json`, `icon.png`,
  `README.md` at the root, mod files under `plugins/`; depends on `BepInEx-BepInExPack_IL2CPP-6.0.788`).
  Pre-release tags (`vX.Y.Z-suffix`) skip it, because Thunderstore versions are strictly `X.Y.Z`.

Both are also kept for 7 days as the `release-zip` artifact of the workflow run under **Actions → Release**.

## Publish to Thunderstore

The package metadata lives in `Package/` and is edited there: `manifest.json` (name, the description shown under the
title, website, BepInEx dependency), `icon.png` and `README.md` (the package page). `version_number` is stamped from the
tag at build time. The name and description are fixed per uploaded version; the README can also be edited on the site.

1. Before the first public upload, import the `-thunderstore` zip into r2modman or Gale (import local mod) and launch
   the game once, to check the mod-manager install and BepInExPack IL2CPP 6.0.788.
2. On <https://thunderstore.io/c/nivalis-nights/create/>, sign in, choose your team (its name is the package
   namespace; create one under Settings → Teams if needed), upload the `-thunderstore` zip, and pick the
   categories **Tools** and **AI Generated**.
3. Later versions: upload the new `-thunderstore` zip under the same team. Versions are immutable, so a fix needs a
   new tag.

If a run fails, fix the problem on `main`, delete the tag (`git push origin :refs/tags/v1.2.3 && git tag -d v1.2.3`)
and any partial release, then tag again.
