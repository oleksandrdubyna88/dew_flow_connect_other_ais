# Todo of E2 (tmux sessions through the creds MCP)

- spike s1: also record if creds_folders / creds_list open a consent dialog (security verify E2S-5)
- spike run 1 (Windows, 2026-12-03): creds-mcp 0.11.1 takes the entry id as `entry` (not `id`) for creds_exec, creds_open_terminal and creds_run; fixed in the driver and in sessionCommands. creds_create into the folder "coai sessions" was refused on Windows ("not open to agents for creating") while the WSL-side creds MCP lists the folder with create=true: recorded as found, no work-around; the owner or the lead checks the folder switch on the Windows side.
