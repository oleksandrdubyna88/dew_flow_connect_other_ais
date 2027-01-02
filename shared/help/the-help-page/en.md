# This page: search, language, and text size

## whatItIs

The yellow ? in the panel title bar opens this help. The index lists every article with its first line; the box at the top searches all of them; the select changes language; the ± buttons change the text size, and the pair beside them the text tone — brighter, or dimmer and warmer. Every ConnectOtherAIs page carries the same two pairs beside its title, and a press on any of them changes every page that is open.

## why

A Settings tab with dozens of controls needs somewhere to say at length what each of them does: the small ? beside a control holds one sentence, and these pages hold the reasons behind it. Text size is here because eyesight is not a preference to be argued with — five steps either way is about ×1.6 up or down.

## setup

Nothing to set up. The language switch writes `coai.helpLanguage`, which scopes it to these pages only — it is not the language another AI answers a chat in, which is **Answer in**, on the **Chat** tab of Settings. The ± buttons write `coai.uiScale` and `coai.textTone`; zero on the tone is the colour your theme already uses, so an untouched control changes nothing. Both are real settings, so both sync to your other machines.

## usage

The search runs over titles AND the full text of every article in the language shown, so a word you remember from a paragraph finds the article it was in. Escape closes an article back to the index, and Back keeps whatever you had typed.

An article not yet translated shows English with a visible note rather than an empty page.

## whatCanGoWrong

A translation that lags behind the English is normal and is marked as such. What cannot happen is a missing article: the coverage test fails the build when a command or a setting has nothing written about it, which is why this page cannot quietly rot into a description of a product that no longer exists.
