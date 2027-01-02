# Limits: how many at once, how long each may take

## whatItIs

**Reviewers at once** caps the whole fan-out. **Per vendor** caps one vendor. **Reviewer timeout** is how long a single reviewer may run. **Round limit** is how long they all get between them.

## why

A code round with two vendors is eight processes wanting to start in the same instant — the four code roles that ship, times two vendors. Unbounded, that is where local process limits, the CLIs' own lock files and the vendors' rate limits all arrive at once, each looking like a timeout unless it is handled by name.

## setup

Three at once and two per vendor are the defaults. The per-vendor cap exists because a rate limit is per vendor: a global cap alone would happily spend all of its slots on one of them.

The reviewer timeout is ten minutes. A code round on a large diff takes three to five.

The round limit bounds a whole round rather than one reviewer, and it is 0 by default — which means it is worked out rather than guessed. A round runs your vendors times its roles through the cap above, so it takes as many waves as that division needs, and each wave can honestly take a full reviewer timeout: three vendors, four code roles and a cap of three is four waves, forty minutes. Set a number and you override that. Set a small one and you are cutting into reviewers that have not finished — they are cancelled, their findings are lost, and the round is decided without them.

## usage

Raise the global cap on a machine with cores to spare; lower it on a laptop you are also working on. The per-vendor cap is the one to lower if a vendor starts rate-limiting you.

## whatCanGoWrong

A timeout kills the whole process tree, not just the CLI — a reviewer's own children do not outlive it.
