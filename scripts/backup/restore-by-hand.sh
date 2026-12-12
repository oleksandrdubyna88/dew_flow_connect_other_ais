#!/bin/sh
# Restores ONE restore point of a coai backup by hand (D16 of todo/PLAN_data_folder_backup.md), without coai-mcp.
#
#   restore-by-hand.sh <backup-home> <restore-point-id> <new-or-empty-folder>
#
# <backup-home> is the folder that holds coai-backup.json; <restore-point-id> is the name of a dated folder in it, like 2026-12-11T04-12-08Z.
# It reads the manifest of that restore point and copies exactly the files it names, each from <home>/<in>/data/<path>, into a staging folder (beside a target
# that does not exist yet, INSIDE one that exists and is empty, so the target itself is never renamed or removed: a folder picker, a drive root and a mount
# point all work), checks every SHA-256, unpacks coai.db.gz, and only then puts the files in the target. Nothing else is copied, so a file that was deleted before
# that backup is not restored. It refuses what the manifest rules of D19 refuse: a path with .. or an absolute path or a drive, one under keys/ or servers/, an id
# that is not a dated folder's, a link anywhere on the way to a source file, a target that is a link, and a destination whose real path is not below the staging
# folder. It needs: sh, jq, gzip, and sha256sum (or shasum).
# After it: if coai-mcp is on the path the script brings the history up to date with "coai-mcp --backup-restore --repair-rounds <folder>" (rounds of the session
# files that the database snapshot did not hold); otherwise it prints that line for you to run. Then point coai at the folder ("Change where your data lives..."),
# and press "Continue this series here".
set -eu

fail() {
    echo "restore-by-hand: $*" >&2
    exit 74
}

# jq first: the manifest cannot be read without it, so nothing else is worth checking until it is there.
command -v jq >/dev/null 2>&1 || fail "jq is needed (it reads the manifest): install jq, then run this again"
[ "$#" -eq 3 ] || { echo "usage: restore-by-hand.sh <backup-home> <restore-point-id> <new-or-empty-folder>" >&2; exit 65; }
home=$1
id=$2
target=$3

command -v gzip >/dev/null 2>&1 || fail "gzip is needed (it unpacks the database)"
if command -v sha256sum >/dev/null 2>&1; then
    sha256() { sha256sum "$1" | cut -d' ' -f1; }
elif command -v shasum >/dev/null 2>&1; then
    sha256() { shasum -a 256 "$1" | cut -d' ' -f1; }
else
    fail "sha256sum or shasum is needed"
fi

printf '%s' "$id" | grep -Eq '^[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}-[0-9]{2}-[0-9]{2}Z$' || fail "'$id' is not the name of a dated folder (like 2026-12-11T04-12-08Z)"
[ -d "$home" ] || fail "$home is not a folder"
home_real=$(cd "$home" && pwd -P)
[ -f "$home_real/coai-backup.json" ] && [ ! -L "$home_real/coai-backup.json" ] || fail "$home is not a coai backup home (no coai-backup.json)"
folder="$home_real/$id"
[ -d "$folder" ] && [ ! -L "$folder" ] || fail "$id is not a restore point folder of $home"
for name in manifest.json complete.json; do
    [ -f "$folder/$name" ] && [ ! -L "$folder/$name" ] || fail "$id has no $name, so it is not a complete restore point"
done
[ "$(jq -r '.manifestSha256' "$folder/complete.json")" = "$(sha256 "$folder/manifest.json")" ] || fail "the manifest of $id does not hash to what complete.json says"
[ "$(jq -r '.id' "$folder/manifest.json")" = "$id" ] || fail "the manifest is not the manifest of $id"

[ ! -L "$target" ] || fail "$target is a link; name the folder itself, not a link to it"
inside=0
if [ -e "$target" ]; then
    [ -d "$target" ] || fail "$target is a file"
    [ -z "$(ls -A "$target")" ] || fail "$target is not empty; restore into a new or empty folder"
    inside=1
    stage_root=$target
else
    stage_root=$(dirname "$target")
    [ -d "$stage_root" ] || fail "the folder $stage_root, beside the target, is not there"
fi

stage="$stage_root/.coai-restore-hand-$"
done_ok=0
moved=""
cleanup() {
    [ "$done_ok" -eq 1 ] && return 0
    printf '%s' "$moved" | while IFS= read -r name; do [ -z "$name" ] || rm -rf "${target:?}/$name"; done
    rm -rf "$stage"
}
trap cleanup EXIT INT TERM
mkdir "$stage" 2>/dev/null || fail "cannot make a staging folder in $stage_root; restore into an existing empty folder you can write to, or a new folder in a parent you can write to"
stage_real=$(cd "$stage" && pwd -P)

list=$(jq -r '.files[] | [.path, .in, .sha256, (.encoding // "-"), (.plainSha256 // "-")] | @tsv' "$folder/manifest.json") || fail "the manifest could not be read"
tab=$(printf '\t')
count=0
# The loop reads from a here-document so that a failure inside it ends the script, not a subshell.
while IFS="$tab" read -r path from sum encoding plain; do
    [ -n "$path" ] || continue
    printf '%s' "$path" | grep -Eq '(^|/)(\.{0,2})(/|$)' && fail "refused: the path '$path' has an empty, . or .. part"
    printf '%s' "$path" | grep -Eq '[\\:]' && fail "refused: the path '$path' has a backslash or a colon"
    printf '%s' "$path" | grep -Eq '^(keys|servers)(/|$)' && fail "refused: the path '$path' is under keys/ or servers/, which a backup never holds"
    printf '%s' "$path" | LC_ALL=C grep -q '[[:cntrl:]]' && fail "refused: the path has a control character"
    printf '%s' "$from" | grep -Eq '^[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}-[0-9]{2}-[0-9]{2}Z$' || fail "refused: '$path' names a folder '$from' that is not a dated folder"
    printf '%s' "$sum" | grep -Eq '^[0-9a-f]{64}$' || fail "refused: '$path' has a hash that is not a SHA-256"
    stored=$path
    case "$encoding" in
        -) ;;
        gzip) [ "$path" = "coai.db" ] || fail "refused: only coai.db may be gzip"; stored="$path.gz"; printf '%s' "$plain" | grep -Eq '^[0-9a-f]{64}$' || fail "refused: coai.db has no plain hash" ;;
        *) fail "refused: '$path' has an encoding '$encoding' this script does not know" ;;
    esac

    source_dir="$home_real/$from/data"
    expected="$source_dir"
    [ "$(dirname "$stored")" = "." ] || expected="$source_dir/$(dirname "$stored")"
    [ -d "$expected" ] || fail "the backup has no $path: $from/data/$stored is not there"
    [ "$(cd "$expected" && pwd -P)" = "$expected" ] || fail "refused: a link stands in the way of $path in the backup"
    source="$expected/$(basename "$stored")"
    [ -f "$source" ] || fail "the backup has no $path: $from/data/$stored is not there"
    [ ! -L "$source" ] || fail "refused: the backup's copy of $path is a link"

    destination="$stage/$path"
    mkdir -p "$(dirname "$destination")"
    destination_dir=$(cd "$(dirname "$destination")" && pwd -P)
    case "$destination_dir/" in "$stage_real"/*) ;; *) fail "refused: the destination of $path is not below the staging folder" ;; esac
    [ ! -L "$destination" ] || fail "refused: the destination of $path is a link"
    if [ "$encoding" = "-" ]; then
        cp "$source" "$destination"
        [ "$(sha256 "$destination")" = "$sum" ] || fail "$path in the backup is damaged: its hash is not the one that was stored"
    else
        [ "$(sha256 "$source")" = "$sum" ] || fail "$path in the backup is damaged: its hash is not the one that was stored"
        gzip -dc "$source" > "$destination" || fail "$path in the backup does not unpack"
        [ "$(sha256 "$destination")" = "$plain" ] || fail "$path in the backup is damaged: it unpacks to bytes that are not the ones that were packed"
    fi
    count=$((count + 1))
done <<LIST
$list
LIST

[ "$count" -gt 0 ] || fail "the manifest names no file"
if [ "$inside" -eq 1 ]; then
    for entry in "$stage"/* "$stage"/.[!.]* "$stage"/..?*; do
        [ -e "$entry" ] || [ -L "$entry" ] || continue
        name=$(basename "$entry")
        mv "$entry" "$target/$name" || fail "$name could not be moved into $target"
        moved="$moved$name
"
    done
    rmdir "$stage"
else
    mv "$stage" "$target"
fi
done_ok=1
echo "restored $count files of $id into $target"
if command -v coai-mcp >/dev/null 2>&1; then
    coai-mcp --backup-restore --repair-rounds "$target" || fail "the files are restored, but the history could not be brought up to date; run: coai-mcp --backup-restore --repair-rounds \"$target\""
else
    echo "Next, bring the history up to date (rounds the database snapshot did not hold): coai-mcp --backup-restore --repair-rounds \"$target\""
fi
