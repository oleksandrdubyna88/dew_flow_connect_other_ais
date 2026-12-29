#!/usr/bin/env bash
# daily-full-notice.sh — the one issue a red daily full run leaves behind (daily-full.yml, issue #1185).
#
#   OUTCOME=red|green RUN_URL=<run> SHA=<commit> FAILED=<what failed> GH_REPO=<owner/repo> daily-full-notice.sh
#
# red    open the issue "Daily full run failed", or, when one is open, rewrite its body to this run (no daily comments).
# green  comment this run on every open one and close it: only a FULL run that passed closes it.
# The workflow does not call this when no suite ran (nothing waits, or a dry run): the issue then stays as it is.
#
# Only an issue the workflow itself opened counts (creator github-actions[bot]): a person's issue with the same title is
# never edited or closed. The REST list is live and paged to the end; search would lag behind an issue opened minutes
# ago, and one page would lose an old issue behind newer ones.
set -euo pipefail

title='Daily full run failed'

case "${OUTCOME:-}" in
  red | green) ;;
  *)
    echo "daily-full-notice: OUTCOME must be red or green, not '${OUTCOME:-}'" >&2
    exit 2
    ;;
esac

open=$(gh api --paginate "repos/$GH_REPO/issues?state=open&creator=github-actions%5Bbot%5D&per_page=100" \
  --jq ".[] | select(.pull_request == null and .title == \"$title\") | .number")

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

Open the run. A job with no steps got no runner: use Re-run failed jobs. Otherwise fix main. The next daily full run that passes closes this issue, and so does a re-run that passes. Pull requests run no test suites (#1178), so this run is what sees main between releases (#1185)."

first=$(printf '%s\n' "$open" | head -n 1)
if [ -n "$first" ]; then
  gh issue edit "$first" --body "$body"
  echo "red; updated #$first"
else
  gh issue create --title "$title" --body "$body"
  echo "red; opened a new issue"
fi
