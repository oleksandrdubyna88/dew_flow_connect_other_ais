# E4 todo — what the code gate found and the epic did not do (2026-12-02)

- **.NET detection: a solution owns only the projects it names (source: E4 code gate 2026-12-02).** Today a project below the root solution that the solution does not list is never built, because the solution owns every project below its folder. A solution should own only the projects it names. SPEC line 111 defines folder ownership, so a change needs a plan entry first.
- **A node project for `src_vs_code` in this repository's `.coai/toolchain.yaml` (source: E4 code gate 2026-12-02; first found in the E2 code gate).** The file has no node project for `src_vs_code`, so a coder change to the extension is green without its compile and its tests. Add the node project once the node adapter is used for this repository.
