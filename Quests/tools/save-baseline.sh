#!/usr/bin/env bash
# Records a hashed manifest (and by default backup copies) of Nivalis Nights saves, or compares the save folder to one.
# Read-only towards the Steam-cloud-synced save folder; differences are never attributed (autosaves and manual saves write there too).
set -euo pipefail

save_dir="$(cygpath -u "${USERPROFILE:-}" 2>/dev/null || echo "$HOME")/AppData/LocalLow/ION LANDS/Nivalis Nights"
out_dir="G:/.tmp/nivalis-saves/$(date +%Y%m%d-%H%M%S)"
compare='' copy=true

# Prints the command-line help.
usage() {
    cat <<'EOF'
Usage: Quests/tools/save-baseline.sh [--save-dir DIR] [--out-dir DIR] [--no-copy]   record manifest.tsv (+ backups)
       Quests/tools/save-baseline.sh --compare MANIFEST [--save-dir DIR]            list added/changed/removed files
EOF
}

# Prints an error and exits.
die() { echo "save-baseline.sh: $*" >&2; exit 1; }

# Reads the command line into the option variables.
parse_args() {
    while (($#)); do
        case "$1" in
            --save-dir) save_dir="${2:?--save-dir needs a path}"; shift ;;
            --out-dir) out_dir="${2:?--out-dir needs a path}"; shift ;;
            --compare) compare="${2:?--compare needs a manifest}"; shift ;;
            --no-copy) copy=false ;;
            -h|--help) usage; exit 0 ;;
            *) usage >&2; die "unknown option '$1'" ;;
        esac
        shift
    done
    [[ -d "$save_dir" ]] || die "save folder not found: $save_dir"
}

# One "sha256<TAB>bytes<TAB>modified-UTC<TAB>name" line per top-level .sav/.png file, sorted by name.
manifest_lines() {
    local file
    for file in "$save_dir"/*.sav "$save_dir"/*.png; do
        [[ -f "$file" ]] || continue
        printf '%s\t%s\t%s\t%s\n' "$(sha256sum < "$file" | cut -c1-64)" "$(stat -c %s "$file")" \
            "$(date -u -r "$file" +%Y-%m-%dT%H:%M:%SZ)" "$(basename "$file")"
    done | sort -t $'\t' -k4
}

# A path in one canonical spelling: Git Bash mixes /g/..., G:/... and G:\..., so compare only after cygpath -u.
canonical() {
    local path; path="$(realpath -m "$1")"
    if command -v cygpath >/dev/null; then path="$(cygpath -u "$path")"; fi
    echo "${path,,}"
}

# Labels a save file name as an autosave where the game wrote it on its own.
kind() { [[ "$1" == AUTOSAVE_* ]] && echo ' (autosave)' || true; }

# Prints every file added, changed or removed since the manifest, then the attribution caveat.
compare_manifest() {
    [[ -f "$compare" ]] || die "manifest not found: $compare"
    declare -A before=() now=()
    local hash size modified name unchanged=0
    while IFS=$'\t' read -r hash size modified name; do [[ -n "$name" ]] && before[$name]="$hash"; done < <(grep -v '^#' "$compare")
    while IFS=$'\t' read -r hash size modified name; do
        [[ -n "$name" ]] || continue
        now[$name]=1
        if [[ ! -v "before[$name]" ]]; then echo "added    $name$(kind "$name")  $modified"
        elif [[ "${before[$name]}" != "$hash" ]]; then echo "changed  $name$(kind "$name")  $modified"
        else unchanged=$((unchanged + 1)); fi
    done < <(manifest_lines)
    for name in "${!before[@]}"; do [[ -v "now[$name]" ]] || echo "removed  $name$(kind "$name")"; done
    echo "$unchanged unchanged. Differences are not attributed: autosaves and manual saves also write here (Quests/PHASE0.md G2)."
}

# Writes manifest.tsv (and backup copies unless --no-copy) to a folder that must be outside the save folder.
record_manifest() {
    # Checked before anything is created: nothing may be written into the save folder, not even an empty directory.
    [[ "$(canonical "$out_dir")/" != "$(canonical "$save_dir")/"* ]] || die 'the output folder must be outside the (Steam-cloud synced) save folder.'
    local out_real; out_real="$(realpath -m "$out_dir")"
    mkdir -p "$out_real"
    local lines; lines="$(manifest_lines)"
    { echo "# captured $(date -u +%Y-%m-%dT%H:%M:%SZ)"; echo "# save-dir $save_dir"; echo "# copied $copy"; [[ -z "$lines" ]] || echo "$lines"; } > "$out_real/manifest.tsv"
    if [[ "$copy" == true && -n "$lines" ]]; then cut -f4 <<<"$lines" | while IFS= read -r name; do cp "$save_dir/$name" "$out_real/"; done; fi
    local count=0; [[ -z "$lines" ]] || count="$(grep -c . <<<"$lines")"
    echo "Recorded $count files$([[ "$copy" == true && "$count" != 0 ]] && echo ' with backup copies') in $out_real"
}

# Dispatches to compare or record mode.
main() {
    parse_args "$@"
    if [[ -n "$compare" ]]; then compare_manifest; return; fi
    record_manifest
}

main "$@"
