# Under the hood: the audit trail

## whatItIs

One log file per server run, under `logs/<day>/` inside the same folder the server keeps everything else in — see *Where your data lives*. It holds the roster of every round, each reviewer's start and answer with its tokens and cost, every failure as a warning with its reason, and every finding with its origin.

## why

The round summary is deliberately one sentence, and one sentence cannot answer "why did this reviewer fail". That question was asked twice at a real gate and could not be answered either time.

## setup

Nothing to set up. Levels come from configuration rather than from call sites, and a new file is written per run — not per day, because the question is almost always "what did THAT run do".

## usage

At debug level each reviewer's exact command line is recorded, which is the difference between knowing a vendor was asked and being able to paste the command into a terminal and watch it fail the same way.

## whatCanGoWrong

The log is the only place some things are written down. It is not rotated or trimmed; a year of heavy use is a folder of small files, not a problem, but it is yours to clear.
