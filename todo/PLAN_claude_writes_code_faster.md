# Claude writes code faster: shorter prompts, lighter rules, no idle waits (for epoch 4)

> Status: **partly planned into epoch 4 on 2026-12-02 (the owner approved that plan on the same day; not started, nothing built); the rest stays a todo.**
> The owner asked for it on 2026-12-01: «запиши ускорение в todo эпохи 4». It is NOT part of epoch 3.
>
> Where each part went (`v2/epoch-4/BUDGET.md`, section 6):
>
> - "Measure first": planned as `v2/epoch-4/e5-features-page`, story `s3-speed-baseline`.
> - Item 1, the sizes and the marks: planned in `v2/epoch-4/e4-local-pages`, stories `s2-prompts-commands-server` and
>   `s3-prompts-commands-page`. Item 1, a shorter default for each prompt: NOT planned, a todo after the baseline.
> - Items 2, 3 and 4: NOT planned. They do not fit the 50 hours of the epoch and each needs a paid measure; item 4 also
>   needs the scheduler of epoch 3 E5 on main.
> - Item 5: NOT planned in the epoch. It is our dev setup; the budget recommends it to the lead as a step before the epoch.

## Why

The v2 goal is "the deterministic half by coai, the judgement half by the AI — faster, with quality kept"
(`v2/PLAN.md`, Goal). Epoch 3 moves the deterministic work to coai (role jobs, coder to green, adapters,
the parallel scheduler). Nothing in the v2 plan makes the AI's own part cheaper or faster: the prompts,
the commands, the rules it reads, and the time it waits.

## Measure first

One baseline before any change, the same task set before and after:

- wall clock from the task start to a green head;
- tokens in and out per task, and the share that is rules and prompt text;
- time spent waiting (lock queues, CI, gate rounds) against time spent working.

## Items

1. **Prompts and commands diet.** The `e4-local-pages` epic already brings the "Prompts & Commands" page
   (view and override). Add to it: the size and token count of every prompt and command, the long ones
   marked, and a shorter default for each one that measures no worse.
2. **Rules loaded by need.** A session start loads about 25 KB of always-on rules. Load only what the
   changed files select; measure the tokens and the quality (gate findings per task) before and after.
   The conventions rework itself stays outside v2 (owner decision 18); this item is only the loading.
3. **Prompt cache and lighter models for routine steps.** Keep the stable part of every prompt first so
   the cache holds it; route routine steps (scout, small edit, format fix) to a lighter model by measure.
4. **The scheduler's end-to-end gain.** E5 s1 measured 1.707x for two parallel coders, but 0.91x end to
   end with one candidate check round (`v2/epoch-3/e5-work-scheduler/RESULTS_s1_two_parallel.md` on branch `feat/v2-ep3-e5-scheduler`, commit 422bace0; it reaches main with E5): the candidate's full suite eats the
   gain. Reuse the green-tree record, check only what the candidate changed when the check id allows it,
   or run the candidate round while the next coder works.
5. **One global build lock in our own dev setup.** On 2026-12-01 one build waited 68 minutes in the queue
   of the single heavy lock shared by every worktree. Use the E5 slot broker (`SlotMath`, RAM-based slot
   count) for our own builds and test runs, so two can run when memory allows.

## Done when

The baseline and the after numbers are recorded in `research/`, and each item kept is the one that
measured better with no loss of gate quality.
