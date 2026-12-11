# Epoch 4 E5 (the Plans page): open points

## Follow-ups

- A remove action for a manually opened plan path (coai gate minor, 2026-12-06). The host keeps up to 20 paths the person opened with "Open a plan by path"; today the page hides a kept path
  whose folder no longer holds a `feature.yaml`, and a path leaves the stored list only when 20 newer paths push it out.
- plansLiveContract.test.ts skips when coai-mcp is not built, and the extension CI job does not build it, so the live Plans contract never runs in CI (same class as the E5 code-gate finding 1 on speed-baseline). Make it fail without the binary and give the extension job the binary. (2026-12-06)
