#!/usr/bin/env bash
# Builds and pushes the PRIVATE CI reference image (BepInEx core + interop DLLs) to GHCR.
# Run after a game or BepInEx update (launch the game once first); the release workflow always uses :latest.
set -euo pipefail

readonly ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
readonly IMAGE=ghcr.io/garrettluskey/nivalis-modding-toolkit-refs
readonly PACKAGE="${IMAGE##*/}"

game_dir='G:/SteamLibrary/steamapps/common/Nivalis Nights'
staging_root='G:/.tmp'
push=true
context=''

# Prints the command-line help.
usage() {
    cat <<'EOF'
Usage: tools/publish-refs.sh [--game-dir DIR] [--staging-root DIR] [--no-push]
Needs Docker running and gh logged in (keyring) with write:packages. --no-push only builds the image.
EOF
}

# Prints an error and exits.
die() { echo "publish-refs.sh: $*" >&2; exit 1; }

# Runs gh on the keyring login (which has write:packages) instead of a GH_TOKEN/GITHUB_TOKEN from the environment.
gh_keyring() { env -u GH_TOKEN -u GITHUB_TOKEN gh "$@"; }

# Reads the command line into the option variables.
parse_args() {
    while (($#)); do
        case "$1" in
            --game-dir) game_dir="${2:?--game-dir needs a path}"; shift ;;
            --staging-root) staging_root="${2:?--staging-root needs a path}"; shift ;;
            --no-push) push=false ;;
            -h|--help) usage; exit 0 ;;
            *) usage >&2; die "unknown option '$1'" ;;
        esac
        shift
    done
}

# Fails fast unless BepInEx interop exists under the game folder and the Docker daemon answers.
check_prerequisites() {
    [[ -f "$game_dir/BepInEx/interop/Assembly-CSharp.dll" ]] \
        || die "no BepInEx interop under '$game_dir'. Install BepInEx 6 IL2CPP and launch the game once."
    docker info --format '{{.ServerVersion}}' >/dev/null 2>&1 || die 'Docker daemon is not running. Start Docker Desktop and retry.'
}

# Copies the Dockerfile and only the top-level core/interop DLLs into a fresh build context (removed on exit).
stage_context() {
    mkdir -p "$staging_root"
    context="$(mktemp -d "$staging_root/nivalis-refs-XXXXXX")"
    trap 'rm -rf "$context"' EXIT
    local folder
    for folder in core interop; do
        mkdir -p "$context/BepInEx/$folder"
        cp "$game_dir/BepInEx/$folder/"*.dll "$context/BepInEx/$folder/"
    done
    cp "$ROOT/docker/refs/Dockerfile" "$ROOT/docker/refs/.dockerignore" "$context/"
}

# Writes refs-manifest.txt: one "sha256  path" line per DLL, sorted by path.
write_manifest() {
    (cd "$context" && sha256sum BepInEx/core/*.dll BepInEx/interop/*.dll | sed 's/ \*/  /' | sort -k2) > "$context/refs-manifest.txt"
}

# The image tag: Assembly-CSharp.dll's date plus a hash of the DLL manifest AND the Dockerfile,
# so a changed image recipe never reuses (overwrites) an existing tag.
refs_version() {
    local date hash
    date="$(date -u -r "$game_dir/BepInEx/interop/Assembly-CSharp.dll" +%Y%m%d)"
    hash="$(cat "$context/refs-manifest.txt" "$context/Dockerfile" | sha256sum | cut -c1-8)"
    echo "$date-$hash"
}

# The GHCR package's visibility, or "missing" before the first push; any other API failure stops the script.
# Endpoints have no leading slash: Git Bash would rewrite "/user/..." into a Windows path.
package_visibility() {
    local output
    if output="$(gh_keyring api "user/packages/container/$PACKAGE" --jq .visibility 2>&1)"; then echo "$output"; return; fi
    [[ "$output" == *"HTTP 404"* ]] || die "cannot read package $PACKAGE: $output"
    echo missing
}

# Refuses to push game-derived DLLs into a package that is not private.
assert_not_public() {
    local visibility; visibility="$(package_visibility)"
    [[ "$visibility" == private || "$visibility" == missing ]] \
        || die "package $PACKAGE is '$visibility'. Make it private before pushing (game-derived content)."
}

# Logs Docker in to ghcr.io with the gh keyring token.
login_ghcr() {
    local user; user="$(gh_keyring api user --jq .login)"
    gh_keyring auth token | docker login ghcr.io -u "$user" --password-stdin >/dev/null
}

# Checks after the push that the package is private and linked to the repository (new packages inherit both).
assert_private_and_linked() {
    local state; state="$(gh_keyring api "user/packages/container/$PACKAGE" --jq '.visibility + " " + (.repository.full_name // "")')"
    [[ "$state" == "private "?* ]] || die "package $PACKAGE is '$state'. Make it private immediately and link it to the repository."
    echo "Package $PACKAGE: ${state% *}, linked to ${state#* }."
}

# Stages, builds and (unless --no-push) pushes the image as :<date>-<hash> (a record) and :latest (what CI uses).
main() {
    parse_args "$@"
    check_prerequisites
    stage_context
    write_manifest
    local version; version="$(refs_version)"
    echo "Building $IMAGE:$version"
    docker build --platform linux/amd64 --provenance=false --sbom=false --build-arg "REFS_VERSION=$version" \
        -t "$IMAGE:$version" -t "$IMAGE:latest" "$context"
    if [[ "$push" == false ]]; then echo "Built $IMAGE:$version (not pushed)."; return; fi
    assert_not_public
    login_ghcr
    docker push "$IMAGE:$version"
    docker push "$IMAGE:latest"
    assert_private_and_linked
    echo "Pushed $IMAGE:$version and :latest ($(docker inspect --format '{{index .RepoDigests 0}}' "$IMAGE:$version"))."
}

main "$@"
