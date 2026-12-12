#!/bin/sh
# Restores ONE restore point of a coai backup by hand (D16 of todo/PLAN_data_folder_backup.md), without coai-mcp.
#
#   restore-by-hand.sh <backup-home> <restore-point-id> <new-or-empty-folder>
#
# <backup-home> is the folder that holds coai-backup.json; <restore-point-id> is the name of a dated folder in it, like 2026-12-11T04-12-08Z.
# It reads the manifest of that restore point and copies exactly the files it names, each from <home>/<in>/data/<path>, into a staging folder (beside a target
# that does not exist yet, INSIDE one that exists and is empty, so the target itself is never renamed or removed: a folder picker, a drive root and a mount
# point all work), checks every SHA-256, unpacks coai.db.gz, and only then puts the files in the target. Nothing else is copied, so a file that was deleted before
# that backup is not restored. It refuses what the manifest rules of D19 refuse: a path with .. or an absolute path or a drive, one under keys/ or servers/ (in any
# letter case), an id that is not a dated folder's, a link anywhere on the way to a source file, a target that is a link, and a destination whose real path is not
# below the staging folder. The staging folder is made by a mkdir that fails on a name that is already there, so a folder that was there is never taken for ours and never removed; the unpacked database may
# not grow past the size the manifest declares for it (a stream that expands further is stopped). The manifest is read in ONE jq pass, which also does every check of
# an entry's names, so a backup of tens of thousands of files does not start several programs per file. Progress goes to stderr about every 1000 files or every 10
# seconds (COAI_RESTORE_PROGRESS_SECONDS changes the seconds). It needs: sh, jq, gzip, head, wc, and sha256sum (or shasum).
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
    hash_of() { sha256sum "$1"; }
elif command -v shasum >/dev/null 2>&1; then
    hash_of() { shasum -a 256 "$1"; }
else
    fail "sha256sum or shasum is needed"
fi
# The hash alone: the first word of the tool's line, without the backslash GNU prints before a line whose file name has one.
sha256() {
    line=$(hash_of "$1")
    line=${line#\\}
    printf '%s' "${line%% *}"
}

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

# A staging folder that THIS run made: mkdir (without -p) creates it or fails, so a folder that was already there is never ours, and the next name is tried. The cleanup is set
# only now, after the folder exists, and removes only what this run made.
stage=""
attempt=0
while [ -z "$stage" ]; do
    attempt=$((attempt + 1))
    candidate="$stage_root/.coai-restore-hand.$$.$attempt"
    if mkdir "$candidate" 2>/dev/null; then
        stage=$candidate
    elif { [ ! -e "$candidate" ] && [ ! -L "$candidate" ]; } || [ "$attempt" -ge 100 ]; then
        fail "cannot make a staging folder in $stage_root; restore into an existing empty folder you can write to, or a new folder in a parent you can write to"
    fi
done
done_ok=0
moved=""
cleanup() {
    [ "$done_ok" -eq 1 ] && return 0
    printf '%s' "$moved" | while IFS= read -r name; do [ -z "$name" ] || rm -rf "${target:?}/$name"; done
    rm -rf "$stage"
}
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM
stage_real=$(cd "$stage" && pwd -P)

progress_seconds=${COAI_RESTORE_PROGRESS_SECONDS:-10}
case "$progress_seconds" in '' | *[!0-9]*) progress_seconds=10 ;; esac

# ONE jq pass: every name an entry carries is checked here, so the loop below runs no grep, dirname or basename. A line is "count", the number of entries; "err", the sentence of the
# first refusal; or "ok" with path, folder, hash, encoding, plain hash and plain size (a "-" stands for no value: a tab is whitespace to read, and empty fields would run together).
list=$(jq -r '
    def hex64: type == "string" and test("^[0-9a-f]{64}$");
    def refusal:
        if (.path | type) != "string" or .path == "" then "refused: an entry has no path"
        elif (.path | test("[\\x{0}-\\x{1f}\\x{7f}]")) then "refused: a path has a control character"
        elif (.path | split("/") | any(. == "" or . == "." or . == "..")) then "refused: the path \(.path | @json) has an empty, . or .. part"
        elif (.path | test("[\\\\:]")) then "refused: the path \(.path | @json) has a backslash or a colon"
        elif (.path | test("^(keys|servers)(/|$)"; "i")) then "refused: the path \(.path | @json) is under keys/ or servers/, which a backup never holds"
        elif ((.in | type) != "string") or (.in | test("^[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}-[0-9]{2}-[0-9]{2}Z$") | not) then "refused: \(.path | @json) names a folder \(.in | @json) that is not a dated folder"
        elif (.sha256 | hex64 | not) then "refused: \(.path | @json) has a hash that is not a SHA-256"
        elif .encoding == null then null
        elif .encoding != "gzip" then "refused: \(.path | @json) has an encoding \(.encoding | @json) this script does not know"
        elif .path != "coai.db" then "refused: only coai.db may be gzip"
        elif (.plainSha256 | hex64 | not) then "refused: coai.db has no plain hash"
        elif ((.plainSize | type) != "number") or .plainSize < 0 or (.plainSize != (.plainSize | floor)) then "refused: coai.db has no plain size"
        else null end;
    (["count", (.files | length)] | @tsv),
    (.files[] | (refusal) as $why
        | if $why != null then ["err", $why] | @tsv
          else ["ok", .path, .in, .sha256, (.encoding // "-"), (.plainSha256 // "-"), (.plainSize // 0)] | @tsv end)
' "$folder/manifest.json") || fail "the manifest could not be read"
tab=$(printf '\t')
count=0
total=0
checked_source=""
checked_destination=""
last_report=$(date +%s)
# The loop reads from a here-document so that a failure inside it ends the script, not a subshell.
while IFS="$tab" read -r kind path from sum encoding plain plain_size; do
    case "$kind" in
        count) total=$path; continue ;;
        err) fail "$path" ;;
        ok) ;;
        *) continue ;;
    esac

    stored=$path
    [ "$encoding" = "gzip" ] && stored="$path.gz"
    case "$stored" in */*) stored_dir=${stored%/*} ;; *) stored_dir="" ;; esac
    source_dir="$home_real/$from/data${stored_dir:+/$stored_dir}"
    if [ "$source_dir" != "$checked_source" ]; then
        [ -d "$source_dir" ] || fail "the backup has no $path: $from/data/$stored is not there"
        [ "$(cd "$source_dir" && pwd -P)" = "$source_dir" ] || fail "refused: a link stands in the way of $path in the backup"
        checked_source=$source_dir
    fi

    source="$source_dir/${stored##*/}"
    [ -f "$source" ] || fail "the backup has no $path: $from/data/$stored is not there"
    [ ! -L "$source" ] || fail "refused: the backup's copy of $path is a link"

    destination="$stage/$path"
    destination_dir=${destination%/*}
    if [ "$destination_dir" != "$checked_destination" ]; then
        mkdir -p "$destination_dir"
        real_dir=$(cd "$destination_dir" && pwd -P)
        case "$real_dir/" in "$stage_real"/*) ;; *) fail "refused: the destination of $path is not below the staging folder" ;; esac
        checked_destination=$destination_dir
    fi

    [ ! -L "$destination" ] || fail "refused: the destination of $path is a link"
    if [ "$encoding" = "-" ]; then
        cp "$source" "$destination"
        [ "$(sha256 "$destination")" = "$sum" ] || fail "$path in the backup is damaged: its hash is not the one that was stored"
    else
        [ "$(sha256 "$source")" = "$sum" ] || fail "$path in the backup is damaged: its hash is not the one that was stored"
        # No more than the declared size plus one byte is ever written: a stream that expands past it is stopped, whatever it would have grown to.
        gzip -dc "$source" 2>/dev/null | head -c "$((plain_size + 1))" > "$destination" || true
        written=$(wc -c < "$destination")
        written=$((written + 0))
        [ "$written" -le "$plain_size" ] || fail "$path in the backup unpacks to more than the $plain_size bytes its manifest declares; stopped"
        [ "$written" -eq "$plain_size" ] || fail "$path in the backup does not unpack: it gives $written bytes, not the $plain_size declared"
        [ "$(sha256 "$destination")" = "$plain" ] || fail "$path in the backup is damaged: it unpacks to bytes that are not the ones that were packed"
    fi

    count=$((count + 1))
    report=0
    if [ $((count % 1000)) -eq 0 ]; then
        report=1
    elif [ $((count % 50)) -eq 0 ]; then
        now=$(date +%s)
        if [ $((now - last_report)) -ge "$progress_seconds" ]; then report=1; fi
    fi

    if [ "$report" -eq 1 ]; then
        echo "restore-by-hand: $count of $total files: $path" >&2
        last_report=$(date +%s)
    fi
done <<LIST
$list
LIST

[ "$count" -gt 0 ] || fail "the manifest names no file"
if [ "$inside" -eq 1 ]; then
    for entry in "$stage"/* "$stage"/.[!.]* "$stage"/..?*; do
        [ -e "$entry" ] || [ -L "$entry" ] || continue
        name=${entry##*/}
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
