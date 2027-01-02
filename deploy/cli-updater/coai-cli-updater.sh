#!/usr/bin/env bash
# Installs, switches and removes the vendor CLIs of a Team server, as the system user `coai-updater`
# (issue #1292; set-up in deploy/README.md, "Updating the CLIs from the page").
#
# The server runs as another user and can only ASK: it puts a small file into the watched folder, and
# coai-cli-updater.path starts this script. Whatever such a file says, this script does one of five fixed things
# with one of three known CLIs. No address, version, path or command is ever taken from it.
#
#   a request   <requests>/new/<operation>.<action>   one line: <operation> <action> <cli>
#   the answer  <clis>/status/<operation>.<action>    key=value lines, replaced as a whole; the server can only read it
#
#   prepare  install the newest version into a folder of its own and ask it for its version; nothing uses it yet
#   switch   the prepared version comes into use: one symlink, replaced by rename
#   discard  the prepared version is thrown away, unless it is in use
#   back     the version in use and the one before it change places
#   clean    everything but those two is removed
#
# SOURCED rather than run, it defines its functions and stops: that is how the server's tests run it with an installer of their own.
set -uo pipefail
umask 022

CLIS=${COAI_CLIS_DIR:-/opt/coai/clis}
REQUESTS=${COAI_CLI_REQUESTS_DIR:-/opt/coai/cli-requests}
TOOLS=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
LEAST_FREE_KB=$((2 * 1024 * 1024))
INSTALL_LIMIT=900

OP='' ACTION='' CLI='' VERSION=''

# ── the answer ───────────────────────────────────────────────────────────────────────────
# One reason CODE, and never a vendor's own text: what an installer prints is not ours to show on a page.
# It is in `journalctl -u coai-cli-updater`.
report() {
    local step=$1 reason=${2:-} file="$CLIS/status/$OP.$ACTION"
    # A finished request is no longer a running one, and that is said BEFORE the answer: from the answer on the server works with
    # the prepared version, and `--closed` must not take it away from under a trial review.
    if [[ $step == done || $step == failed ]]; then rm -f "$CLIS/running"; fi
    printf 'step=%s\nreason=%s\nversion=%s\n' "$step" "$reason" "$VERSION" >"$file.tmp" && mv -f "$file.tmp" "$file"
    printf 'cli-updater: %s %s %s: %s %s\n' "$OP" "$ACTION" "$CLI" "$step" "$reason" >&2
}

# ── the folders ──────────────────────────────────────────────────────────────────────────
# bin/<cli> -> ../releases/<cli>-<operation>/bin/<cli>, and previous/<cli> -> the same kind of target.
release_of() { # <symlink>: the release folder's name, or nothing
    local target
    target=$(readlink "$1" 2>/dev/null) || return 0
    target=${target#../releases/}
    printf '%s' "${target%%/*}"
}

point() { # <symlink> <release>: one rename, so there is no moment without a CLI
    ln -s "../releases/$2/bin/$CLI" "$1.tmp.$$" && mv -Tf "$1.tmp.$$" "$1"
}

version_of() { # <release>: what the CLI says of itself, cut down to a version number
    local folder="$CLIS/releases/$1" home said
    home=$(mktemp -d) || return 1
    # A home of its own: a CLI that writes settings at its start must not write them into the release.
    said=$(HOME="$home" timeout -k 5 60 "$folder/bin/$CLI" --version 2>/dev/null </dev/null | head -c 400)
    rm -rf "$home"
    [[ $said =~ [0-9]+(\.[0-9]+)+[0-9A-Za-z.+-]* ]] && printf '%s' "${BASH_REMATCH[0]:0:60}"
}

known_version() { head -c 60 "$CLIS/releases/$1/VERSION" 2>/dev/null | tr -cd '0-9A-Za-z.+-'; }

# ── the installers, each wholly inside $HOME, which is the release's own folder ──────────
install_cli() {
    case $CLI in
        claude) sh "$TOOLS/install-cli.sh" https://claude.ai/install.sh bash ;;
        codex) sh "$TOOLS/install-cli.sh" https://chatgpt.com/codex/install.sh sh ;;
        agy) sh "$TOOLS/install-agy.sh" ;;
    esac
}

free_kb() { df -Pk "$CLIS" | awk 'NR==2 {print $4}'; }

install_into() { # <folder>
    export -f install_cli
    HOME=$1 TMPDIR=$1/.tmp CLI=$CLI TOOLS=$TOOLS timeout -k 20 "$INSTALL_LIMIT" bash -c install_cli </dev/null >&2
}

# The one entry of a release. Wherever the installer put the program, it must really be inside this folder:
# a link that leads out of it would be a version that changes under everybody's feet.
make_entry() { # <folder>
    local real
    real=$(readlink -f "$1/.local/bin/$CLI") && [[ -x $real && $real == "$(readlink -f "$1")"/* ]] || return 1
    mkdir -p "$1/bin" && ln -s "../.local/bin/$CLI" "$1/bin/$CLI"
}

prepare() {
    local release="$CLI-$OP" folder="$CLIS/releases/$CLI-$OP"
    [ "$(free_kb)" -ge "$LEAST_FREE_KB" ] || { report failed no_space; return; }
    mkdir "$folder" && mkdir "$folder/.tmp" || { report failed not_written; return; }
    report downloading
    if ! install_into "$folder"; then rm -rf "$folder"; report failed install_failed; return; fi
    report checking
    rm -rf "$folder/.tmp"
    if ! make_entry "$folder"; then rm -rf "$folder"; report failed no_program; return; fi
    # Whatever an installer left: everybody may run it, nobody else may change it.
    if ! chmod -R a+rX,go-w,u-s,g-s "$folder"; then rm -rf "$folder"; report failed not_written; return; fi
    VERSION=$(version_of "$release")
    if [ -z "$VERSION" ]; then rm -rf "$folder"; report failed does_not_start; return; fi
    printf '%s' "$VERSION" >"$folder/VERSION"
    report done
}

switch() {
    local release="$CLI-$OP" old
    [ -x "$CLIS/releases/$release/bin/$CLI" ] || { report failed not_prepared; return; }
    old=$(release_of "$CLIS/bin/$CLI")
    VERSION=$(known_version "$release")
    if [ "$old" != "$release" ]; then
        # The way back is written first: killed between the two, the old version is simply both of them.
        if [ -n "$old" ]; then point "$CLIS/previous/$CLI" "$old" || { report failed not_written; return; }; fi
        point "$CLIS/bin/$CLI" "$release" || { report failed not_written; return; }
    fi
    report done
}

discard() {
    local release="$CLI-$OP"
    if [[ $(release_of "$CLIS/bin/$CLI") != "$release" && $(release_of "$CLIS/previous/$CLI") != "$release" ]]; then rm -rf "${CLIS:?}/releases/$release"; fi
    report done
}

back() {
    local now before
    now=$(release_of "$CLIS/bin/$CLI"); before=$(release_of "$CLIS/previous/$CLI")
    [[ -n $now && -n $before && $now != "$before" && -x $CLIS/releases/$before/bin/$CLI ]] || { report failed no_previous; return; }
    # Killed between the two, the version before is both of them: nothing is broken, and the newer one is installed again.
    point "$CLIS/bin/$CLI" "$before" && point "$CLIS/previous/$CLI" "$now" || { report failed not_written; return; }
    VERSION=$(known_version "$before")
    report done
}

clean() {
    local now before folder name
    now=$(release_of "$CLIS/bin/$CLI"); before=$(release_of "$CLIS/previous/$CLI")
    for folder in "$CLIS/releases/$CLI"-*; do
        name=${folder##*/}
        if [[ -d $folder && $name != "$now" && $name != "$before" ]]; then rm -rf "$folder"; fi
    done
    find "$CLIS/status" -type f -mtime +7 -delete
    report done
}

# ── the requests ─────────────────────────────────────────────────────────────────────────
# Taking a request is a RENAME out of the watched folder, and the server withdraws one with a rename too, so exactly
# one of them gets it. (`taken` is beside `new`, in one mount: across two mounts `mv` would copy.) It is read once, into a variable, and only
# that is judged: the file itself can still be changed through a handle that the server kept.
take() { # <file in new/>
    local mine line
    # A folder is never a request. It goes here and now, or the run fails: taken away, it might be one that nobody can delete any more.
    if [ -d "$1" ] && [ ! -L "$1" ]; then rm -rf "$1"; [ ! -e "$1" ]; return; fi
    mine="$REQUESTS/taken/$(date +%s%N)"
    # Withdrawn a moment ago is fine; one that stays and cannot be moved is not, and is not tried for ever.
    mv -T "$1" "$mine" 2>/dev/null || { [ ! -e "$1" ] && [ ! -L "$1" ]; return; }
    OP='' ACTION='' CLI='' VERSION=''
    if [ -f "$mine" ] && [ ! -L "$mine" ]; then line=$(head -c 200 "$mine" | tr -d '\0'); fi
    rm -rf "$mine"
    if [[ ${line:-} =~ ^([0-9a-f]{32})\ (prepare|switch|discard|back|clean)\ (claude|codex|agy)$ ]]; then
        OP=${BASH_REMATCH[1]} ACTION=${BASH_REMATCH[2]} CLI=${BASH_REMATCH[3]}
        printf '%s %s %s' "$OP" "$ACTION" "$CLI" >"$CLIS/running"
        report started
        "$ACTION"
    else
        printf 'cli-updater: refused a request that is not one\n' >&2
    fi
}

serve() {
    local file any=1
    exec 9>"$CLIS/lock"
    flock 9 || return 1
    while [ -n "$any" ]; do
        any=''
        for file in "$REQUESTS"/new/*; do
            if [ -e "$file" ] || [ -L "$file" ]; then any=1; take "$file" || return 1; fi
        done
    done
}

# ExecStopPost: a run that was killed (time limit, memory, a stopped unit) cannot say so itself.
closed() {
    if { read -r OP ACTION CLI <"$CLIS/running"; } 2>/dev/null || [ -n "$OP" ]; then
        if [ "$ACTION" = prepare ]; then rm -rf "${CLIS:?}/releases/$CLI-$OP"; fi
        report failed killed
    fi
}

# By hand, as coai-updater: the first installation of a CLI, or an update without the page. It tries no review.
install_by_hand() {
    [[ ${1:-} =~ ^(claude|codex|agy)$ ]] || { printf 'which CLI? claude, codex or agy\n' >&2; return 64; }
    exec 9>"$CLIS/lock"
    flock 9 || return 1
    OP=$(od -An -N16 -tx1 /dev/urandom | tr -d ' \n') ACTION=prepare CLI=$1
    prepare
    [ -x "$CLIS/releases/$CLI-$OP/bin/$CLI" ] || return 1
    ACTION=switch; switch
    [ "$(release_of "$CLIS/bin/$CLI")" = "$CLI-$OP" ]
}

(return 0 2>/dev/null) && return 0

case ${1:-serve} in
    serve) serve ;;
    --install) install_by_hand "${2:-}" ;;
    --closed) closed ;;
    *) printf 'usage: coai-cli-updater.sh [serve|--closed|--install <cli>]\n' >&2; exit 64 ;;
esac
