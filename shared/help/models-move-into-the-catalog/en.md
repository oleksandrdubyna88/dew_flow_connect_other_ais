# Your models move into one catalog: Models

## whatItIs

This version moves every model you defined into one catalog, drawn as **Models**, the first tab of Settings: your reviewers, the consultant and consask models (every one it can, see below) and your saved chat models. A consultant or question row then names a model there instead of repeating its runtime, model, endpoint and CLI path, and each model is ticked on its card for what it is used for. A migrated install opens Settings on Models with every old reviewer, consultant and chat model on it, and the move itself changes no round: coai-mcp runs the same models it ran before.

## why

Until now one model could be defined three times — as a reviewer, as a consultant and as a consask row — and editing one copy left the others behind. One list, with a tick for every use, is the cure.

## setup

Nothing to set up. It runs once when the extension starts: for your own settings, and for this side’s own settings when **separate settings for each side** is on. A copy of them as they were is kept in `coai.migratedFrom`, and `coai.catalogMigration` records that the settings were moved into the catalog. Your chat model presets move the same way: each becomes a model of its own, ticked Chat, and `coai.chatPresetsMoved` remembers which chat presets moved — so a chat model you remove from Models stays removed.

## usage

To undo it, run **ConnectOtherAIs: Restore settings from before the catalog** from the command palette. It names the settings it will change, asks once, and puts your reviewers, consultants and consask rows back exactly as they were. Restored settings are not moved again by themselves.

## whatCanGoWrong

A consultant whose name is not a valid model id (lower-case letters, digits and dashes) is left where it is, and a notice says which. A move that would take the list past 64 models is not made at all, and the notice says how many it needed. A model setting in a repository’s own `.vscode/settings.json` is never applied and never moved: the models a review runs are read from your own settings only.

An older version of this extension that saves the list of models drops the new rows’ extra fields; this version gives back the ones it needs the next time it starts. **Going back to an older version is not a way back:** it will not overwrite the settings file this version stamped for coai-mcp, so what you edit in it never reaches coai-mcp — the way back is this version again. The old chat presets are left where they were, so an older version still reads them, and **Restore settings from before the catalog** puts the old settings back. Restoring replaces anything changed in these three settings since the move.
