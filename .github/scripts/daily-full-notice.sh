#!/usr/bin/env bash
# daily-full-notice.sh — the one issue a red daily full run leaves behind (daily-full.yml, issue #1185).
#
#   OUTCOME=red|green|none RUN_URL=<run> SHA=<commit> FAILED=<what failed> GH_REPO=<owner/repo> daily-full-notice.sh
#
# red    open the issue "Daily full run failed", or, when one is open, rewrite its body to this run (no daily comments).
# green  comment this run on every open one and close it: only a FULL run that passed closes it.
# none   nothing ran (nothing waits, or a dry run): the issue stays as it is.
#
# Only an issue the workflow itself opened counts (author app/github-actions): a person's issue with the same title is
# never edited or closed. `gh issue list` reads the live list; search would lag behind an issue opened minutes ago.
set -euo pipefail

title='Daily full run failed'

case "${OUTCOME:-}" in
  red | green) ;;
  none)
    echo "no full run today, the issue stays as it is"
    exit 0
    ;;
  *)
    echo "daily-full-notice: OUTCOME must be red, green or none, not '${OUTCOME:-}'" >&2
    exit 2
    ;;
esac

open=$(gh issue list --state open --limit 200 --json number,title,author \
  --jq ".[] | select(.title == \"$title\" and .author.is_bot and (.author.login == \"app/github-actions\" or .author.login == \"github-actions\")) | .number")

if [ "$OUTCOME" = green ]; then
  for number in $open; do
    gh issue close "$number" --comment "The daily full run passed: $RUN_URL (commit $SHA)."
  done
  closed=${open//$'\n'/ }
  echo "green; closed: ${closed:-none}"
  exit 0
fi

body="The daily full run failed: $RUN_URL

- commit: $SHA
- what failed: $FAILED

Open the run, fix main, and the next daily full run that passes closes this issue. Pull requests run no test suites (#1178), so this run is what sees main between releases (#1185)."

first=$(printf '%s\n' "$open" | head -n 1)
if [ -n "$first" ]; then
  gh issue edit "$first" --body "$body"
  echo "red; updated #$first"
else
  gh issue create --title "$title" --body "$body"
  echo "red; opened a new issue"
fi
