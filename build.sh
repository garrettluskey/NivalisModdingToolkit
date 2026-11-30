#!/usr/bin/env bash
# Builds, deploys and packages Nivalis Modding Toolkit. Runs in Git Bash on Windows and in bash on Linux (CI).
set -euo pipefail

readonly ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
readonly NAME=NivalisModdingToolkit
# Runtime is last, so a deploy publishes the features before the coordinator, which then reloads with the full set.
readonly PROJECT_KEYS=(NpcInspector ClickToHello LocalApi SceneObjectEditor NoClip Runtime)
declare -rA PROJECTS=(
    [NpcInspector]=Modules/NpcInspector/NpcInspector.Feature.csproj
    [ClickToHello]=Modules/ClickToHello/ClickToHello.Feature.csproj
    [LocalApi]=Modules/LocalApi/LocalApi.Feature.csproj
    [SceneObjectEditor]=Modules/SceneObjectEditor/SceneObjectEditor.Feature.csproj
    [NoClip]=Modules/NoClip/NoClip.Feature.csproj
    [Runtime]=Base/Runtime/NivalisModdingToolkit.Runtime.csproj
)
# Shipped in the release zip; ClickToHello (quest playback) stays a development feature.
readonly RELEASE_KEYS=(NpcInspector LocalApi SceneObjectEditor NoClip Runtime)
# Thunderstore package metadata (manifest.json); the namespace is the uploading team, not part of the manifest.
# Names allow only letters, digits and "_"; Thunderstore shows "_" as a space ("Nivalis Modding Toolkit").
readonly TS_NAME=Nivalis_Modding_Toolkit
readonly TS_DESCRIPTION='In-game tools for Nivalis Nights modders: NPC inspector, local HTTP API for automation and debug actions, session-only scene object editor and no-clip flight. Toggle each in Settings > Modules.'
readonly TS_WEBSITE=https://github.com/garrettluskey/NivalisModdingToolkit
readonly TS_DEPENDENCY=BepInEx-BepInExPack_IL2CPP-6.0.788
# Every project references the host, so any build also produces it.
readonly HOST_BUILD="$ROOT/Base/Host/bin/Release/net6.0/$NAME.dll"

game_dir='G:/SteamLibrary/steamapps/common/Nivalis Nights'
deploy=false install_host=false verify_menu=false verify_editor=false package=false
module=All version='' quests=()

# Prints the command-line help.
usage() {
    cat <<'EOF'
Usage: ./build.sh [options]
  (no mode)                 Build all projects (or --module NAME).
  --deploy                  Also publish to the game: host (see --install-host) and modules/*.module.
  --install-host            Allow replacing a changed host (all modules, game closed).
  --module NAME             All (default), NpcInspector, ClickToHello, LocalApi, SceneObjectEditor, NoClip or Runtime.
  --verify-menu             Compile the opt-in in-game Modules menu check into the runtime.
  --verify-editor           Compile the opt-in in-game Scene Object Editor check into that feature.
  --quest SLUG              Validate quest specs (QuestSpec tests); with --deploy publish Quests/SLUG/A4-spec.json. Repeatable.
  --package --version X.Y.Z Build the release features stamped X.Y.Z into artifacts/NivalisModdingToolkit-X.Y.Z.zip
                            (manual install) and, for X.Y.Z without a suffix, ...-X.Y.Z-thunderstore.zip.
  --game-dir DIR            Game folder, or any folder with BepInEx/core and BepInEx/interop (default: Steam library).
EOF
}

# Prints an error and exits.
die() { echo "build.sh: $*" >&2; exit 1; }

# Reads the command line into the option variables.
parse_args() {
    while (($#)); do
        case "$1" in
            --deploy) deploy=true ;;
            --install-host) install_host=true ;;
            --verify-menu) verify_menu=true ;;
            --verify-editor) verify_editor=true ;;
            --package) package=true ;;
            --module) module="${2:?--module needs a name}"; shift ;;
            --version) version="${2:?--version needs X.Y.Z}"; shift ;;
            --quest) quests+=("${2:?--quest needs a slug}"); shift ;;
            --game-dir) game_dir="${2:?--game-dir needs a path}"; shift ;;
            -h|--help) usage; exit 0 ;;
            *) usage >&2; die "unknown option '$1'" ;;
        esac
        shift
    done
    [[ "$module" == All || -v "PROJECTS[$module]" ]] || die "unknown module '$module'"
    [[ -f "$game_dir/BepInEx/interop/Assembly-CSharp.dll" ]] \
        || die "no BepInEx interop under '$game_dir'. Install BepInEx 6 IL2CPP, launch the game once, or pass --game-dir."
}

# Compiles one project in Release with the Verify flags; extra MSBuild arguments are appended.
build_project() {
    local key="$1"; shift
    dotnet build "$ROOT/${PROJECTS[$key]}" -c Release --nologo "-p:GameDir=$game_dir" \
        "-p:VerifyMenu=$verify_menu" "-p:VerifyEditor=$verify_editor" "$@" || die "$key build failed"
}

# The built DLL of a project.
module_source() {
    local project="$ROOT/${PROJECTS[$1]}"
    local assembly; assembly="$(basename "$project" .csproj)"
    echo "$(dirname "$project")/bin/Release/net6.0/$assembly.dll"
}

# The name a project is installed under: modules ship as *.module beside the host, so BepInEx never loads them.
module_name() { echo "$(basename "${PROJECTS[$1]}" .csproj).module"; }

# Replaces target with source only when the content changed, keeping the previous copy; the swap is a rename.
publish_file() {
    local source="$1" target="$2"
    if [[ -f "$target" ]] && cmp -s "$source" "$target"; then return; fi
    mkdir -p "$(dirname "$target")"
    cp -f "$source" "$target.tmp"
    if [[ -f "$target" ]]; then cp -f "$target" "$target.previous"; fi
    mv -f "$target.tmp" "$target"
    echo "Published $(basename "$target")."
}

# True while Nivalis Nights is running (Windows only; deploys target a Windows install). "-FI" works whether or not
# Git Bash path conversion is enabled; a failing tasklist stops the deploy rather than reading as "not running".
game_running() {
    command -v tasklist >/dev/null || return 1
    local processes; processes="$(tasklist -FI "IMAGENAME eq Nivalis Nights.exe" -NH)" || die 'tasklist failed; cannot tell whether the game is running'
    grep -qi 'Nivalis Nights.exe' <<<"$processes"
}

# Installs a changed permanent host, only with --install-host for all modules and while the game is closed.
install_host() {
    local target="$1"
    if [[ -f "$target" ]] && cmp -s "$HOST_BUILD" "$target"; then return; fi
    [[ "$install_host" == true && "$module" == All ]] \
        || die 'host missing or changed. Close the game and run --deploy --install-host (all modules), then launch it again.'
    ! game_running || die 'save and close Nivalis Nights before installing the changed permanent host. Nothing was deployed.'
    publish_file "$HOST_BUILD" "$target"
}

# Zips every top-level entry of a staged folder (so files sit at the zip root) with '/' separators:
# zip where available (CI), else Windows' bsdtar.
make_zip() {
    local stage="$1" zip="$2" tar_exe=/c/Windows/System32/tar.exe entries
    rm -f "$zip"
    mapfile -t entries < <(cd "$stage" && ls -A)
    if command -v zip >/dev/null; then (cd "$stage" && zip -qrX "$zip" "${entries[@]}"); return; fi
    [[ -x "$tar_exe" ]] || die 'packaging needs zip (Linux) or Windows tar.exe'
    "$tar_exe" -a -c -f "$(cygpath -w "$zip")" -C "$(cygpath -w "$stage")" "${entries[@]}"
}

# Copies the built host and release modules into a plugin folder: <dir>/NivalisModdingToolkit.dll and <dir>/modules/.
stage_plugin() {
    local dir="$1" key
    mkdir -p "$dir/modules"
    cp "$HOST_BUILD" "$dir/$NAME.dll"
    for key in "${RELEASE_KEYS[@]}"; do cp "$(module_source "$key")" "$dir/modules/$(module_name "$key")"; done
}

# Writes the Thunderstore manifest.json for the given version.
write_thunderstore_manifest() {
    cat > "$1" <<EOF
{
  "name": "$TS_NAME",
  "version_number": "$version",
  "website_url": "$TS_WEBSITE",
  "description": "$TS_DESCRIPTION",
  "dependencies": ["$TS_DEPENDENCY"]
}
EOF
}

# Builds the Thunderstore package: manifest, icon and README at the root, files under plugins/ (mod managers install
# that into BepInEx/plugins/<Team>-Nivalis_Modding_Toolkit/, keeping modules/ beside the host).
package_thunderstore() {
    local stage="$ROOT/artifacts/stage-thunderstore"
    rm -rf "$stage"
    stage_plugin "$stage/plugins"
    write_thunderstore_manifest "$stage/manifest.json"
    cp "$ROOT/Package/icon.png" "$ROOT/Package/README.md" "$stage/"
    make_zip "$stage" "$ROOT/artifacts/$NAME-$version-thunderstore.zip"
    rm -rf "$stage"
    echo "Packaged $ROOT/artifacts/$NAME-$version-thunderstore.zip"
}

# Quest mode: validate every spec, then publish only the named ones with --deploy.
run_quests() {
    local slug
    for slug in "${quests[@]}"; do
        [[ "$slug" =~ ^[a-z0-9]+(-[a-z0-9]+)*$ && -f "$ROOT/Quests/$slug/A4-spec.json" ]] || die "no spec at Quests/$slug/A4-spec.json"
    done
    dotnet test "$ROOT/Tests/NivalisNightsMod.Tests.csproj" -c Release --nologo --filter 'FullyQualifiedName~QuestSpec' \
        || die 'quest spec validation failed. Nothing was deployed.'
    if [[ "$deploy" == true ]]; then
        for slug in "${quests[@]}"; do
            publish_file "$ROOT/Quests/$slug/A4-spec.json" "$game_dir/BepInEx/$NAME/quests/$slug.json"
        done
    fi
    echo 'Quest specs validated. Check GET /mod-quests for live role resolution.'
}

# Package mode: build the release projects stamped with --version and zip them in the game-folder layout.
run_package() {
    [[ "$deploy" == false && "$verify_menu" == false && "$verify_editor" == false ]] \
        || die '--package builds a clean release; do not combine it with --deploy or --verify-*'
    # Strict semver: BepInEx parses the plugin version, so suffixes like "-01" or "-a..b" are refused.
    [[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-(0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*)(\.(0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*))*)?$ ]] || die "--package needs a semver --version X.Y.Z[-suffix] (got '$version')"
    local key
    for key in "${RELEASE_KEYS[@]}"; do build_project "$key" "-p:Version=$version" "-p:InformationalVersion=$version"; done
    mkdir -p "$ROOT/artifacts"
    local stage="$ROOT/artifacts/stage"
    rm -rf "$stage"
    stage_plugin "$stage/BepInEx/plugins/$NAME"
    cp "$ROOT/Package/README.md" "$stage/BepInEx/plugins/$NAME/README.md"
    make_zip "$stage" "$ROOT/artifacts/$NAME-$version.zip"
    rm -rf "$stage"
    echo "Packaged $ROOT/artifacts/$NAME-$version.zip"
    # Thunderstore versions are strictly X.Y.Z, so pre-release versions get only the manual-install zip.
    if [[ "$version" == *-* ]]; then echo "Skipped the Thunderstore package: '$version' is a pre-release."; return; fi
    package_thunderstore
}

# Build mode: build the selected projects; with --deploy, publish the host (if allowed) and then the modules.
run_build() {
    local selected=("${PROJECT_KEYS[@]}") key
    [[ "$module" == All ]] || selected=("$module")
    for key in "${selected[@]}"; do build_project "$key"; done
    [[ "$deploy" == true ]] || return 0
    local plugin_dir="$game_dir/BepInEx/plugins/$NAME"
    install_host "$plugin_dir/$NAME.dll"
    for key in "${selected[@]}"; do publish_file "$(module_source "$key")" "$plugin_dir/modules/$(module_name "$key")"; done
    echo 'Published selected modules. Changed features reload independently; F7 reloads the complete runtime.'
}

# Dispatches to the mode the options select.
main() {
    parse_args "$@"
    if ((${#quests[@]})); then run_quests; return; fi
    if [[ "$package" == true ]]; then run_package; return; fi
    run_build
}

main "$@"
