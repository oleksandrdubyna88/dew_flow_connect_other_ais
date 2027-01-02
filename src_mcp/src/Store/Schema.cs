namespace CoaiMcp.Store;

/// <summary>
/// The shape of the rounds database, as SQL.
/// </summary>
/// <remarks>
/// <para>An ordered list of steps and a version number on the file — not a framework, and
/// deliberately not going to become one. This is a PROJECTION of the session files, so a change
/// that cannot be expressed as one additive step is a reason to delete the file and write it again
/// rather than to acquire a migration engine.</para>
/// <para>The creating statements are <c>IF NOT EXISTS</c> so a half-written file heals, but that is
/// NOT what makes an existing database current: <c>CREATE TABLE IF NOT EXISTS</c> creates nothing
/// when the table is there, so a column added later arrives as its own <c>ALTER</c> step.</para>
/// <para>Times are ISO-8601 UTC strings, per the family's UTC rule — sortable and comparable as
/// text, converted for a reader only in the UI.</para>
/// </remarks>
internal static class Schema
{
    /// <summary>
    /// The schema, as ordered steps. The file records how many it has had (<c>user_version</c>).
    /// </summary>
    /// <remarks>
    /// Append, never edit: step 0 is what every existing database already ran, and rewriting it
    /// would change nothing on disk while changing what a new file gets — two shapes with one
    /// version number, which is the failure this exists to prevent. A step that ADDS a column
    /// therefore goes at the end as its own <c>ALTER</c>, never into <see cref="Tables"/>.
    /// </remarks>
    // Consultations is LAST because main's WhoCalled shipped first: a file migrated by that build
    // already records three steps, so inserting ahead of it would leave those databases without the
    // consultations table while believing they had run every step.
    internal static readonly string[] Steps =
    [
        Tables, Search, WhoCalled, Consultations, WhatItWasAgainst, TheCollectorsState,
        TheRunsThemselves, ThePairsThemselves, WhatWasSent, HowItEnded, WhoSaidSo,
        TheSendsThemselves, WhatAPersonSaid, WhatItWasTold, WhatTheCadenceCounts,
        WhyARoundDidNotRun, TheQuestionsAsked, SecurityEvidence, WhyAConsultationFailed,
        TheReviewersModel, TheRoundsKey, TheRoundsSize, ThePlanSource, TheRoundsAuthors, TheWorkItem, TheRoleJobs, TheKeyOfAnAttempt, TheGateFiles, TheManualTests, TheConsultCalls,
    ];

    internal const string SecurityEvidence = """
        ALTER TABLE findings ADD COLUMN security_evidence TEXT NOT NULL DEFAULT '';
        """;

    internal const string Tables = """
        CREATE TABLE IF NOT EXISTS sessions (
            id          TEXT PRIMARY KEY,
            repo_path   TEXT NOT NULL,
            branch      TEXT NOT NULL,
            opened_utc  TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS rounds (
            id            INTEGER PRIMARY KEY AUTOINCREMENT,
            session_id    TEXT NOT NULL REFERENCES sessions(id),
            stage         TEXT NOT NULL,
            number        INTEGER NOT NULL,
            subject       TEXT NOT NULL DEFAULT '',
            status        TEXT NOT NULL,
            verdict       TEXT NOT NULL,
            gating        INTEGER NOT NULL DEFAULT 0,
            started_utc   TEXT NOT NULL,
            completed_utc TEXT NOT NULL,
            tokens_in     INTEGER NOT NULL DEFAULT 0,
            tokens_out    INTEGER NOT NULL DEFAULT 0,
            cost_usd      REAL,
            -- What the caller SAID this change was for, and the commit the reviewers actually read.
            -- Without them a finding cannot be read back against the thing it was about.
            plan_text     TEXT NOT NULL DEFAULT '',
            head_sha      TEXT NOT NULL DEFAULT '',
            caller        TEXT NOT NULL DEFAULT '',
            -- How the caller closed the gate. Filled by `resolve`; -1 means it never did.
            accepted      INTEGER NOT NULL DEFAULT -1,
            rejected      INTEGER NOT NULL DEFAULT -1,
            -- What the calling agent was DOING in the stretch this round closes: its own transcript
            -- between the previous round and this one, trimmed. JSON, and empty when there is none.
            agent_log     TEXT NOT NULL DEFAULT '',
            UNIQUE (session_id, stage, number)
        );

        CREATE TABLE IF NOT EXISTS reviewers (
            round_id  INTEGER NOT NULL REFERENCES rounds(id),
            provider  TEXT NOT NULL,
            role      TEXT NOT NULL,
            status    TEXT NOT NULL,
            findings  INTEGER NOT NULL DEFAULT 0,
            seconds   REAL NOT NULL DEFAULT 0,
            note      TEXT NOT NULL DEFAULT ''
        );

        CREATE TABLE IF NOT EXISTS findings (
            id           INTEGER PRIMARY KEY AUTOINCREMENT,
            round_id     INTEGER NOT NULL REFERENCES rounds(id),
            -- The number `resolve` calls it by. It is how a decision made in a later call finds
            -- the finding it was about, so it is stored rather than derived from the row order.
            ordinal      INTEGER NOT NULL,
            severity     TEXT NOT NULL DEFAULT '',
            category     TEXT NOT NULL DEFAULT '',
            file         TEXT NOT NULL DEFAULT '',
            line         INTEGER NOT NULL DEFAULT 0,
            title        TEXT NOT NULL DEFAULT '',
            why          TEXT NOT NULL DEFAULT '',
            fix          TEXT NOT NULL DEFAULT '',
            role         TEXT NOT NULL DEFAULT '',
            is_gating    INTEGER NOT NULL DEFAULT 0,
            providers    TEXT NOT NULL DEFAULT '',
            -- Empty until the caller decides: 'accept' or 'reject', with the reason a rejection
            -- must carry. An unresolved finding is a real state, not a missing value.
            resolution   TEXT NOT NULL DEFAULT '',
            reason       TEXT NOT NULL DEFAULT '',
            resolved_utc TEXT NOT NULL DEFAULT '',
            -- The finding repeats one the caller already rejected, and a reviewer raised it anyway.
            -- The gate discounts these; recorded because a rejection that keeps coming back is a
            -- different thing from a first disagreement, and the more interesting one.
            re_raised    INTEGER NOT NULL DEFAULT 0,
            UNIQUE (round_id, ordinal)
        );

        CREATE INDEX IF NOT EXISTS rounds_by_time   ON rounds (started_utc DESC);
        CREATE INDEX IF NOT EXISTS findings_by_round ON findings (round_id);
        -- The defended list reads this and nothing else, over the whole table, on every refresh.
        CREATE INDEX IF NOT EXISTS findings_re_raised ON findings (re_raised, resolution);
        """;

    /// <summary>
    /// What the consultant was asked, and what it cost. Step 2, appended 2026-09-13.
    /// </summary>
    /// <remarks>
    /// <para><b>A table of its own rather than a kind of round.</b> A consultation is keyed by the
    /// CALLER and has no session, no stage and no findings — half the moments that trigger one happen
    /// before <c>open</c> exists. Filing it as a round would have meant a row of empty columns and a
    /// stage nobody could name.</para>
    /// <para>One row per CONSULTATION, not per turn, upserted as it advances: the log lists what was
    /// asked and how it ended, and the turn-by-turn detail lives in the record file the panel reads
    /// while it is running. <c>problem</c> is the FIRST turn's — what the consultation is about —
    /// and <c>advice</c> the LAST one's, which is the answer in force.</para>
    /// <para><c>rounds.consult_missed</c> is story 6's counter and is added here, with the table,
    /// because a schema step is append-only and splitting one column across two steps buys nothing.
    /// <c>-1</c> means the projection could not answer, the same convention
    /// <c>accepted</c>/<c>rejected</c> already use.</para>
    /// </remarks>
    internal const string Consultations = """
        CREATE TABLE IF NOT EXISTS consultations (
            id           TEXT PRIMARY KEY,
            caller       TEXT NOT NULL DEFAULT '',
            caller_kind  TEXT NOT NULL DEFAULT '',
            repo_path    TEXT NOT NULL DEFAULT '',
            branch       TEXT NOT NULL DEFAULT '',
            head_sha     TEXT NOT NULL DEFAULT '',
            vendor       TEXT NOT NULL DEFAULT '',
            model        TEXT NOT NULL DEFAULT '',
            turns        INTEGER NOT NULL DEFAULT 0,
            status       TEXT NOT NULL DEFAULT '',
            reason       TEXT NOT NULL DEFAULT '',
            started_utc  TEXT NOT NULL DEFAULT '',
            ended_utc    TEXT NOT NULL DEFAULT '',
            seconds      REAL NOT NULL DEFAULT 0,
            tokens_in    INTEGER NOT NULL DEFAULT 0,
            tokens_out   INTEGER NOT NULL DEFAULT 0,
            cost_usd     REAL,
            problem      TEXT NOT NULL DEFAULT '',
            advice       TEXT NOT NULL DEFAULT '',
            -- The filesystem invariant's sentence, when it fired. The one field a person must read.
            alert        TEXT NOT NULL DEFAULT ''
        );

        CREATE INDEX IF NOT EXISTS consultations_by_time ON consultations (started_utc DESC);

        ALTER TABLE rounds ADD COLUMN consult_missed INTEGER NOT NULL DEFAULT -1;
        """;

    /// <summary>
    /// Full-text search over what a finding SAYS, kept in step by triggers.
    /// </summary>
    /// <remarks>
    /// An external-content table: the text lives once, in `findings`, and FTS5 keeps only its index.
    /// The triggers are the price of that and are the documented shape for it — miss one and the
    /// index silently drifts from the table, which is worse than having no search.
    /// </remarks>
    internal const string Search = """
        CREATE VIRTUAL TABLE IF NOT EXISTS findings_fts USING fts5 (
            title, why, fix, file, content='findings', content_rowid='id'
        );

        CREATE TRIGGER IF NOT EXISTS findings_ai AFTER INSERT ON findings BEGIN
            INSERT INTO findings_fts (rowid, title, why, fix, file)
            VALUES (new.id, new.title, new.why, new.fix, new.file);
        END;

        CREATE TRIGGER IF NOT EXISTS findings_ad AFTER DELETE ON findings BEGIN
            INSERT INTO findings_fts (findings_fts, rowid, title, why, fix, file)
            VALUES ('delete', old.id, old.title, old.why, old.fix, old.file);
        END;

        CREATE TRIGGER IF NOT EXISTS findings_au AFTER UPDATE ON findings BEGIN
            INSERT INTO findings_fts (findings_fts, rowid, title, why, fix, file)
            VALUES ('delete', old.id, old.title, old.why, old.fix, old.file);
            INSERT INTO findings_fts (rowid, title, why, fix, file)
            VALUES (new.id, new.title, new.why, new.fix, new.file);
        END;
        """;

    /// <summary>
    /// Which AI called the round, and which model it said it was running (issue #174).
    /// </summary>
    /// <remarks>
    /// <para>An <c>ALTER</c> rather than four more lines in <see cref="Tables"/>, and that is the
    /// whole point of the step list: <c>CREATE TABLE IF NOT EXISTS</c> creates nothing when the
    /// table is already there, so a column added to it would be missing for ever on every file an
    /// older build made — and the writer is best-effort, so it would swallow the error every round
    /// rather than report it once.</para>
    /// <para><c>caller</c> already here is the calling agent's SESSION id. These say who that agent
    /// is. Every one defaults to empty, which is what is true of a round recorded before the
    /// columns existed: nobody asked it, so it never answered.</para>
    /// </remarks>
    internal const string WhoCalled = """
        ALTER TABLE rounds ADD COLUMN caller_vendor         TEXT NOT NULL DEFAULT '';
        ALTER TABLE rounds ADD COLUMN caller_client         TEXT NOT NULL DEFAULT '';
        ALTER TABLE rounds ADD COLUMN caller_client_version TEXT NOT NULL DEFAULT '';
        ALTER TABLE rounds ADD COLUMN caller_model          TEXT NOT NULL DEFAULT '';
        """;

    /// <summary>The other end of the range a code round read.</summary>
    /// <remarks>
    /// <c>head_sha</c> shipped alone, and one end of a range does not describe a diff. The base is
    /// also the half that cannot be recovered afterwards: the commit stays in the repository whether
    /// or not anybody wrote it down, while the ref the diff was resolved against lives in a local
    /// for the length of one call and is then gone for good.
    /// </remarks>
    internal const string WhatItWasAgainst = """
        ALTER TABLE rounds ADD COLUMN base_ref TEXT NOT NULL DEFAULT '';
        """;

    /// <summary>What the corpus collector has done with a finding, if anything.</summary>
    /// <remarks>
    /// <para>An accepted finding is a defect a person confirmed, and the collector turns those into
    /// anonymous before/after pairs. These four columns are what it may not lose: WHICH run looked
    /// at a finding, what it concluded, why it concluded that, and the commit it found the fix in.
    /// See the "a corpus of real defects" plan.</para>
    /// <para><b><c>collect_state</c> is text and not a flag</b>, and that is the load-bearing choice.
    /// A boolean says only "looked at", so the first run consumes every finding it saw and a second
    /// run — with a better prompt, a wider language set, a repaired walk — can never see them again.
    /// Three states plus the empty one keep a skip distinguishable from a success, and
    /// <c>collect_reason</c> keeps WHY: a skip rate is a measurement, and the trigger for changing
    /// how the fix is resolved is a number nobody can read off a flag.</para>
    /// <para>Only <c>collect_state</c> is read by <see cref="BugsQuery"/> today; the other three are
    /// written by the collector and read back beside it, so a run's own record is one row.</para>
    /// </remarks>
    internal const string TheCollectorsState = """
        ALTER TABLE findings ADD COLUMN collect_state  TEXT NOT NULL DEFAULT '';
        ALTER TABLE findings ADD COLUMN collect_run_id TEXT NOT NULL DEFAULT '';
        ALTER TABLE findings ADD COLUMN collect_reason TEXT NOT NULL DEFAULT '';
        ALTER TABLE findings ADD COLUMN fix_sha        TEXT NOT NULL DEFAULT '';
        """;

    /// <summary>The runs themselves, so a button can say what is happening.</summary>
    /// <remarks>
    /// <para><b>A run id on a finding says which run decided it; it does not say what that run DID,</b>
    /// or whether one is happening now. Story 3 needed neither — its only surface was a CLI one-shot
    /// whose summary a person read as it scrolled past. A button needs both: the durable-status rule
    /// requires the state to survive a reload and to be read back from storage rather than from a
    /// flag in a webview that a reload destroys.</para>
    /// <para><b><c>heartbeat_utc</c>, and deliberately not a pid.</b> A row must be able to say
    /// whether the run that owns it is still alive, because the panel reaches this database only
    /// through one-shot invocations — a sweep that cleared every unfinished row would clear a run
    /// that is alive at that moment. A pid cannot answer it here: the data directory may be a network
    /// share, so a pid can come from another machine, where it is not merely useless but will
    /// eventually name a live and unrelated process. A timestamp means the same thing on every host.
    /// (Plan round, gemini, refined.)</para>
    /// <para><b>Kept forever.</b> ~400 bytes a run, about one run a day — 150 KB a year, beside a
    /// database already megabytes of rounds. Deleting a run would orphan every finding whose
    /// <c>collect_run_id</c> names it, and that correlation is the whole reason the id exists.</para>
    /// </remarks>
    internal const string TheRunsThemselves = """
        CREATE TABLE IF NOT EXISTS collect_runs (
            id            TEXT PRIMARY KEY,
            started_utc   TEXT NOT NULL,
            finished_utc  TEXT NOT NULL DEFAULT '',
            heartbeat_utc TEXT NOT NULL,
            state         TEXT NOT NULL DEFAULT 'running',
            model         TEXT NOT NULL DEFAULT '',
            candidates    INTEGER NOT NULL DEFAULT 0,
            picked        INTEGER NOT NULL DEFAULT 0,
            collected     INTEGER NOT NULL DEFAULT 0,
            skipped       INTEGER NOT NULL DEFAULT 0,
            failed        INTEGER NOT NULL DEFAULT 0,
            reasons       TEXT NOT NULL DEFAULT ''
        );

        CREATE INDEX IF NOT EXISTS ix_collect_runs_started ON collect_runs(started_utc DESC);
        """;

    /// <summary>The pairs themselves — the artefact this whole plan exists to produce.</summary>
    /// <remarks>
    /// <para><b>The collector computed both skeletons and threw them away.</b> It has to compute
    /// them: comparing them is how it decides the method changed at all. Only <c>fix_sha</c>
    /// survived, so what shipped was a corpus of POINTERS — and recomputing a pair costs a git read,
    /// a locate, a normalise, a second git read and a second normalise, per candidate, at review
    /// time and again at upload time, with the symbol name not stored either.</para>
    /// <para><b>What is anonymous here, said precisely.</b> The two SKELETONS carry the
    /// zero-knowledge guarantee. The row around them does NOT: <c>symbol_name</c> is a name and
    /// <c>finding_id</c> joins straight back to the repository path, the commit, the file and the
    /// line. That adds no new exposure where it sits — this database already holds all four, and the
    /// reviewers' un-anonymised prose besides — because the boundary that matters is what LEAVES the
    /// machine, and only the skeletons and the language ever do. (Plan round, codex.)</para>
    /// <para><b><c>keep</c> is a person's decision and survives everything.</b> A review of two
    /// hundred pairs is not finished in one sitting, and `--all` must rewrite the pair without
    /// touching it — an ordinary upsert would take every decision back to <c>-1</c>, silently. Two
    /// reviewers found that independently.</para>
    /// <para><b>Kept for ever</b>, measured: a skeleton is 381 bytes at the median over 53 real
    /// methods from this repository, so a pair is 762 and the 462 usable candidates are 344 KB. A
    /// retention window here would delete the product.</para>
    /// </remarks>
    internal const string ThePairsThemselves = """
        CREATE TABLE IF NOT EXISTS collect_pairs (
            finding_id      INTEGER PRIMARY KEY REFERENCES findings(id),
            symbol_name     TEXT NOT NULL,
            language        TEXT NOT NULL,
            skeleton_before TEXT NOT NULL,
            skeleton_after  TEXT NOT NULL,
            written_utc     TEXT NOT NULL,
            -- -1 undecided, 0 dropped, 1 kept. NOT a boolean, for the reason `collect_state` is not
            -- one: "nobody has looked" and "somebody said no" are different answers, and a flag
            -- would make the first indistinguishable from the second for ever.
            keep            INTEGER NOT NULL DEFAULT -1
        );

        CREATE INDEX IF NOT EXISTS ix_collect_pairs_keep ON collect_pairs(keep);
        """;

    /// <summary>What has already been sent, so a second run does not send it again.</summary>
    /// <remarks>
    /// <para><b>Marked on the ACKNOWLEDGEMENT, never on the batch leaving.</b> A pair recorded as
    /// sent before the server answered is a pair lost in silence — the client would skip it for ever
    /// and nobody would know. A kill between the request and the reply must leave it to be retried,
    /// which is what an empty <c>sent_utc</c> means. (Plan round, codex and the local reviewer.)</para>
    /// <para><b>And a REFUSAL is its own column.</b> A pair the server would not take is a defect in
    /// our normaliser, not a transport failure: retrying it changes nothing and hides it. Keeping the
    /// reason means a person can see what leaked, and a later run with a repaired normaliser can
    /// clear the column and try again.</para>
    /// </remarks>
    internal const string WhatWasSent = """
        ALTER TABLE collect_pairs ADD COLUMN sent_utc     TEXT NOT NULL DEFAULT '';
        ALTER TABLE collect_pairs ADD COLUMN send_refusal TEXT NOT NULL DEFAULT '';
        """;

    /// <summary>
    /// A SEND, while it is happening — the state the pairs themselves cannot represent.
    /// </summary>
    /// <remarks>
    /// <para><b>Why a run row and not the funnel.</b> A pair is marked sent only on the server's
    /// acknowledgement, which is the right rule and the reason the funnel cannot answer "is a send
    /// happening": for the whole of a multi-minute upload the counts say exactly what they said
    /// before it started. A panel reading them shows an idle button, a reload shows an idle button,
    /// and a second Send starts a second process against the same waiting pairs. Three plan
    /// reviewers arrived at that independently.</para>
    /// <para><b>The same shape as <c>collect_runs</c></b>, deliberately: opened before the first
    /// request, a heartbeat that is proof of life rather than a process id — the data directory can
    /// be a NAS, where a pid belongs to another machine — and a terminal state that a sweep can
    /// reach when a run is abandoned.</para>
    /// </remarks>
    internal const string TheSendsThemselves = """
        CREATE TABLE IF NOT EXISTS upload_runs (
            id            TEXT PRIMARY KEY,
            started_utc   TEXT NOT NULL,
            finished_utc  TEXT NOT NULL DEFAULT '',
            heartbeat_utc TEXT NOT NULL,
            state         TEXT NOT NULL DEFAULT 'running',
            server        TEXT NOT NULL DEFAULT '',
            offered       INTEGER NOT NULL DEFAULT 0,
            sent          INTEGER NOT NULL DEFAULT 0,
            duplicate     INTEGER NOT NULL DEFAULT 0,
            refused       INTEGER NOT NULL DEFAULT 0,
            trouble       TEXT NOT NULL DEFAULT ''
        );

        CREATE INDEX IF NOT EXISTS ix_upload_runs_started ON upload_runs(started_utc DESC);
        """;

    /// <summary>How a consultation ended, as against why it stopped.</summary>
    /// <remarks>
    /// <para>Its own column beside <c>reason</c> because they answer two different questions and one
    /// string was answering only the first: a consultation that did its job and one that was useless
    /// both ended <c>closed</c> with a sentence about the budget. (issue #309.)</para>
    /// <para><b>The default is empty and empty is not a verdict.</b> Every row already in the table
    /// gets it, and every one of those is a consultation nobody said anything about — a reader that
    /// inferred <c>solved</c> from a closed status would turn a spent budget into a success.</para>
    /// </remarks>
    internal const string HowItEnded = """
        ALTER TABLE consultations ADD COLUMN outcome TEXT NOT NULL DEFAULT '';
        """;

    /// <summary>And who said so.</summary>
    /// <remarks>
    /// <para>Three different claims wear the same word otherwise: the caller's own verdict, a
    /// person's, and the server's <c>lapsed</c> when a budget ran out. <c>reason</c> cannot carry it
    /// — it is deliberately never overwritten, so a consultation the sweep already closed keeps its
    /// sentence about the budget and a verdict recorded afterwards lands beside it with no author at
    /// all. An export that had to read English to tell a person from an AI would one day read it
    /// wrong. (codex Architecture, the code round of issue #309.)</para>
    /// <para><b>Its own step rather than a second line inside <see cref="HowItEnded"/></b>, although
    /// the two shipped in one story: a database that has already run nine steps records nine, and
    /// widening the ninth would leave it without this column while believing it had run every step.
    /// That is the exact failure the append-only rule exists to prevent, and "it has not been
    /// released yet" is not a property of the file on somebody's disk.</para>
    /// </remarks>
    internal const string WhoSaidSo = """
        ALTER TABLE consultations ADD COLUMN outcome_by TEXT NOT NULL DEFAULT '';
        """;

    /// <summary>What a person wrote about a pair, and what became of it once it was sent.</summary>
    /// <remarks>
    /// <para><b><c>comment</c> is the one field on the send a person TYPES</b>, and it is public by
    /// the operator's decision of 2026-09-18: it crosses with the pair on <c>/ingest/commented</c>,
    /// unanonymised. Empty is "no comment", which is why it is <c>NOT NULL DEFAULT ''</c> rather than
    /// nullable — every pair already here reads back as having none, and no reader needs a null
    /// check. (decision 4.)</para>
    /// <para><b><c>comment_lost</c> is the server's sentence when the words did NOT land</b> although
    /// the pair did: somebody else's comment was there first, the pair had already been promoted, or
    /// the text was changed here while it was being sent. Without it the pair is marked sent and the
    /// page says so above words that never crossed — the silent loss this whole story exists to
    /// prevent, moved one hop. Written in the acknowledgement's transaction, never before it.</para>
    /// <para>Both in ONE step because they shipped in one story and are one question; a database that
    /// ran twelve steps gains both or neither, since the migrator applies a step and its version in
    /// one transaction.</para>
    /// </remarks>
    internal const string WhatAPersonSaid = """
        ALTER TABLE collect_pairs ADD COLUMN comment      TEXT NOT NULL DEFAULT '';
        ALTER TABLE collect_pairs ADD COLUMN comment_lost TEXT NOT NULL DEFAULT '';
        """;

    /// <summary>
    /// Step 14: what a round ORDERED the caller to do, and the size it measured (issue #131).
    /// </summary>
    /// <remarks>
    /// <para>Until this step the only trace of a split order was one Serilog line, so "why did it cut
    /// my plan into five epics" had no answer anywhere a person could look. <c>commands</c> is the
    /// JSON array of orders exactly as the caller received them; <c>plan_shape</c> is the size and the
    /// numbers it was computed from, empty when no split was ordered.</para>
    /// <para><b>The default is the empty string, and it means NOT RECORDED</b> — a round written before
    /// this step. A round written after it that gave no orders stores <c>[]</c>. The two are different
    /// facts and <c>--findings</c> keeps them apart (no member against an empty list); the log page
    /// draws nothing for either, since an empty block on every code round would be noise.</para>
    /// </remarks>
    internal const string WhatItWasTold = """
        ALTER TABLE rounds ADD COLUMN commands   TEXT NOT NULL DEFAULT '';
        ALTER TABLE rounds ADD COLUMN plan_shape TEXT NOT NULL DEFAULT '';
        """;

    /// <summary>
    /// Step 15: the consultation cadence — which epic a round was
    /// for and what the cadence said about it, and what a consultation was FOR.
    /// </summary>
    /// <remarks>
    /// <para>A projection, as everything here is: the session file and the consultation record stay the truth.
    /// The defaults say "not recorded" — a round of no epic, a consultation from before kinds, which is a
    /// stuck one because every consultation before the cadence was.</para>
    /// </remarks>
    internal const string WhatTheCadenceCounts = """
        ALTER TABLE rounds ADD COLUMN plan_key     TEXT NOT NULL DEFAULT '';
        ALTER TABLE rounds ADD COLUMN epic_number  INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE rounds ADD COLUMN cadence_note TEXT NOT NULL DEFAULT '';
        ALTER TABLE consultations ADD COLUMN kind  TEXT NOT NULL DEFAULT 'stuck';
        ALTER TABLE consultations ADD COLUMN plan  TEXT NOT NULL DEFAULT '';
        ALTER TABLE consultations ADD COLUMN epics TEXT NOT NULL DEFAULT '';
        """;

    /// <summary>
    /// Step 16: why a round did NOT run (S2.1 of the feature-review plan, §4.12 — which numbered it
    /// 15 before the cadence took that step).
    /// </summary>
    /// <remarks>
    /// <para>The feature stage is the one whose round may be SKIPPED rather than refused when nobody
    /// serves it (D1): the row is written with verdict <c>skipped</c> and the reason here, with a
    /// repeat count (<c>×N</c>) when consecutive identical skips coalesced into one row. Empty for
    /// every round that ran, and for every row written before this step — the one spelling of no
    /// note, which is what <c>--log</c> answers for a database that has no column at all. The one
    /// exception is a round policy auto decided (<c>not_reviewed</c>, or a <c>good_enough</c> it gave
    /// a reason for), which carries that reason here: the column's meaning widened, its SQL did not.</para>
    /// <para>Its own step, appended: a database that has run fifteen records fifteen, and widening
    /// the fifteenth would leave it without this column while believing it had run every step.</para>
    /// </remarks>
    internal const string WhyARoundDidNotRun = """
        ALTER TABLE rounds ADD COLUMN note TEXT NOT NULL DEFAULT '';
        """;

    /// <summary>
    /// Step 17: the question consultant (S2) — one row per
    /// question an AI put to the consultants before it asked the person, and one row per model row
    /// that answered it.
    /// </summary>
    /// <remarks>
    /// <para>A projection, as everything here is: <c>question-consults/&lt;id&gt;.json</c> stays the truth and
    /// the file is upserted as the question advances, so the Logs tab (S4) reads one row per question
    /// with its outcome, and per model on expand. The advice column is cut at 16 KB per row (§5) —
    /// the record keeps the whole text.</para>
    /// <para>Two tables rather than a JSON column, because the page's questions are per ROW — which
    /// model answered, in how long, at what cost — and a column nobody can <c>WHERE</c> on is a column
    /// nobody can total. <c>-1</c> and the empty string mean "not recorded", the convention every
    /// table here keeps; a question's <c>outcome</c> is empty until something settled it.</para>
    /// <para>Its own step, appended: a database that has run sixteen records sixteen, and widening the
    /// sixteenth would leave it without these tables while believing it had run every step.</para>
    /// </remarks>
    internal const string TheQuestionsAsked = """
        CREATE TABLE IF NOT EXISTS question_consults (
            id              TEXT PRIMARY KEY,
            caller          TEXT NOT NULL DEFAULT '',
            caller_kind     TEXT NOT NULL DEFAULT '',
            session_id      TEXT NOT NULL DEFAULT '',
            repo_path       TEXT NOT NULL DEFAULT '',
            branch          TEXT NOT NULL DEFAULT '',
            head_sha        TEXT NOT NULL DEFAULT '',
            plan_key        TEXT NOT NULL DEFAULT '',
            question        TEXT NOT NULL DEFAULT '',
            context         TEXT NOT NULL DEFAULT '',
            production_risk INTEGER NOT NULL DEFAULT 0,
            risk_reason     TEXT NOT NULL DEFAULT '',
            status          TEXT NOT NULL DEFAULT '',
            outcome         TEXT NOT NULL DEFAULT '',
            escalation_id   TEXT NOT NULL DEFAULT '',
            started_utc     TEXT NOT NULL DEFAULT '',
            ended_utc       TEXT NOT NULL DEFAULT '',
            rows            INTEGER NOT NULL DEFAULT 0,
            answered        INTEGER NOT NULL DEFAULT 0,
            seconds         REAL NOT NULL DEFAULT 0,
            tokens_in       INTEGER NOT NULL DEFAULT 0,
            tokens_out      INTEGER NOT NULL DEFAULT 0,
            cost_usd        REAL,
            alert           TEXT NOT NULL DEFAULT ''
        );

        CREATE INDEX IF NOT EXISTS question_consults_by_time ON question_consults (started_utc DESC);

        CREATE TABLE IF NOT EXISTS question_consult_rows (
            consult_id   TEXT NOT NULL REFERENCES question_consults(id),
            row_id       TEXT NOT NULL,
            vendor       TEXT NOT NULL DEFAULT '',
            model        TEXT NOT NULL DEFAULT '',
            runtime      TEXT NOT NULL DEFAULT '',
            prompt_id    TEXT NOT NULL DEFAULT '',
            prompt_title TEXT NOT NULL DEFAULT '',
            capability   TEXT NOT NULL DEFAULT '',
            flag         TEXT NOT NULL DEFAULT '',
            status       TEXT NOT NULL DEFAULT '',
            reason       TEXT NOT NULL DEFAULT '',
            seconds      REAL NOT NULL DEFAULT 0,
            tokens_in    INTEGER NOT NULL DEFAULT 0,
            tokens_out   INTEGER NOT NULL DEFAULT 0,
            cost_usd     REAL,
            advice       TEXT NOT NULL DEFAULT '',
            note         TEXT NOT NULL DEFAULT '',
            PRIMARY KEY (consult_id, row_id)
        );
        """;

    /// <summary>
    /// Step 19: why a consultation turn FAILED — the classified kind, its cure, and where the transcript was
    /// kept.
    /// </summary>
    /// <remarks>
    /// <para>Until this step a failed consultation's row said only its status and a sentence; the log page
    /// could not tell a denied shell command from a spent quota without reading English. The words are those
    /// of <c>shared/consult-failure-kinds.json</c>.</para>
    /// <para><b>Empty means "no failure recorded"</b> — a consultation that answered, one still running, and
    /// every row written before this step. An answered turn clears them on the record, so the row follows.</para>
    /// <para>Appended last, numbered at merge time per the plan: it was 17 on its branch, and <c>main</c> gave 17
    /// to the question consultant and 18 to the security evidence first, so it is 19. A preview build of the
    /// branch stamped 17 for THESE columns on real data directories; <see cref="ConsultantPreviewFork"/>
    /// reconciles those files before the migrator runs. A database that has run eighteen steps records
    /// eighteen, and widening an earlier step would leave it without these columns while believing it had run
    /// every one.</para>
    /// </remarks>
    internal const string WhyAConsultationFailed = """
        ALTER TABLE consultations ADD COLUMN failure_kind TEXT NOT NULL DEFAULT '';
        ALTER TABLE consultations ADD COLUMN failure_cure TEXT NOT NULL DEFAULT '';
        ALTER TABLE consultations ADD COLUMN evidence     TEXT NOT NULL DEFAULT '';
        """;

    /// <summary>
    /// Step 20: which MODEL each reviewer launch ran, and the index the round counter joins on.
    /// </summary>
    /// <remarks>
    /// <para>The reviewers table recorded the provider and the role and never the model, so no count
    /// could say that the Gemini row's step to <c>flash-medium</c> on 2026-10-02 is where its weekly
    /// quota started running out.
    /// <c>ReviewerState.Model</c> has carried it in the session file since the log named the model; this
    /// is the projection catching up. <b>Empty means "not recorded"</b> — every row written before this
    /// step, and a reviewer that ran with no model named — and <c>--round-counts</c> leaves such rows out
    /// of its per-model lines, telling the client from when per-model counts exist.</para>
    /// <para>The index belongs to the same question: every count joins <c>rounds</c> to <c>reviewers</c>
    /// by round, and <see cref="Tables"/> indexed findings by round and reviewers not at all. One step
    /// for both, because a database that has run nineteen steps gains the column and the index or
    /// neither — the migrator applies a step and its version in one transaction.</para>
    /// <para>Appended, never inserted: a database that has run nineteen records nineteen, and widening an
    /// earlier step would leave it without this column while believing it had run every one. A reader
    /// opened read-only (<c>--round-counts</c>, <c>--log</c>) cannot run this and asks the schema
    /// whether the column is there instead.</para>
    /// </remarks>
    internal const string TheReviewersModel = """
        ALTER TABLE reviewers ADD COLUMN model TEXT NOT NULL DEFAULT '';
        CREATE INDEX IF NOT EXISTS reviewers_by_round ON reviewers (round_id);
        """;

    /// <summary>
    /// Step 21: the round's identity across the wire.
    /// </summary>
    /// <remarks>
    /// <para>Thirty-two hex characters the engine mints when a round starts (<c>RoundKeys</c>), carried by every launch of
    /// the round to a Team server and kept on the round's record; the projection keeps it so the local record and the
    /// server's ledger name one round by one key. <b>Empty means "not recorded"</b> — every row written before this step,
    /// and a skipped round, which launched nothing. No index: nothing on this machine looks a round up by its key yet,
    /// and sixteen bytes a round is the whole of what it costs (the plan's growth table).</para>
    /// <para>Appended, never inserted, for the reason step 20 records; a reader opened read-only
    /// (<c>--round-counts</c>, <c>--log</c>) runs no step and never asks for the column.</para>
    /// </remarks>
    internal const string TheRoundsKey = """
        ALTER TABLE rounds ADD COLUMN round_key TEXT NOT NULL DEFAULT '';
        """;

    /// <summary>
    /// Step 22: what a code round CHANGED — its size by scope, coverage and kind — and the effort each reviewer applied
    /// (contract C2).
    /// </summary>
    /// <remarks>
    /// <para><c>round_changes</c> holds one row per (scope, coverage, kind) cell that has at least one file; no path is
    /// stored. <c>added</c> and <c>removed</c> are NULL for a binary, which has no line count — never 0. The state of each
    /// scope lives on the round (<c>size_state</c>, <c>delta_state</c>, <c>delta_from</c>), because a delta that is
    /// <c>unavailable</c> and one that is an observed zero both have no rows and must not read alike. <b>Empty means "not
    /// recorded"</b>: every round written before this step, and a round with no size. <c>size_origin</c> says whether the
    /// size was measured live or rebuilt later with today's rules; <c>size_gitlinks</c> counts the changed submodule
    /// pointers, <b>-1 meaning "not recorded"</b> (a count of 0 is a measurement).</para>
    /// <para><c>reviewers.effort</c> is the reasoning effort the launch applied. Its default marks every row written
    /// before this step <c>not recorded</c>; a reviewer that applied none is written empty — the two are never merged.</para>
    /// <para>Appended, never inserted, for the reason step 20 records; a reader opened read-only (<c>--round-counts</c>,
    /// <c>--log</c>) runs no step and never asks for these.</para>
    /// </remarks>
    internal const string TheRoundsSize = """
        CREATE TABLE IF NOT EXISTS round_changes (
            round_id INTEGER NOT NULL REFERENCES rounds(id),
            scope    TEXT NOT NULL,
            coverage TEXT NOT NULL,
            kind     TEXT NOT NULL,
            files    INTEGER NOT NULL,
            added    INTEGER,
            removed  INTEGER
        );
        CREATE INDEX IF NOT EXISTS round_changes_by_round ON round_changes (round_id);
        ALTER TABLE rounds ADD COLUMN size_state  TEXT NOT NULL DEFAULT '';
        ALTER TABLE rounds ADD COLUMN delta_state TEXT NOT NULL DEFAULT '';
        ALTER TABLE rounds ADD COLUMN delta_from  TEXT NOT NULL DEFAULT '';
        ALTER TABLE rounds ADD COLUMN size_origin TEXT NOT NULL DEFAULT '';
        ALTER TABLE rounds ADD COLUMN size_gitlinks INTEGER NOT NULL DEFAULT -1;
        ALTER TABLE reviewers ADD COLUMN effort TEXT NOT NULL DEFAULT 'not recorded';
        """;

    /// <summary>
    /// Step 23: what a PLAN round reviewed — where its text came from, the commit, the blob and the id of the text sent
    /// (contract C1).
    /// </summary>
    /// <remarks>
    /// <para><c>rounds.plan_source</c> holds the JSON of the round's <c>PlanSource</c>, written through
    /// <c>ServerJsonContext.Default.PlanSource</c> (camelCase, indented). <b>Empty means "not recorded"</b>: every round
    /// written before this step, every code, document, feature or skipped round, and a plan round that finished before the
    /// plan gate stamped one. No backfill — the session file keeps its own copy. The projection rewrites the value from the
    /// record on every re-record, as it does <c>round_key</c> (step 21): there is no separate measurement to protect.</para>
    /// <para>Appended, never inserted, for the reason step 20 records; a reader opened read-only (<c>--log</c>) runs no step
    /// and asks the schema whether the column is there instead.</para>
    /// </remarks>
    internal const string ThePlanSource = """
        ALTER TABLE rounds ADD COLUMN plan_source TEXT NOT NULL DEFAULT '';
        """;

    /// <summary>
    /// Step 24: who wrote the code a round reviewed — the authors snapshot as a table and as columns.
    /// </summary>
    /// <remarks>
    /// <para><c>round_authors</c> holds one row per row of the round's snapshot: who (<c>main</c> | <c>subagent</c>), the agent's opaque id
    /// (<b>empty for main</b> — the one mapping, in <c>RoundAuthorsTable</c>), the model it asked for and the model that answered, the
    /// effort, the agent type, the association, the window, and the counts and the four token terms. The round's own stage and number are
    /// its <c>round_id</c>'s. The state, the caller's session, where the id came from and the two versions that produced the rows
    /// (E3's reader, E4's attribution) live on the round (<c>authors_*</c>), beside the two write counts and the ambiguous totals.</para>
    /// <para><b>Empty <c>authors_state</c> means "not recorded"</b>: every round written before this step, and every round that is not a
    /// settled plan or code round. The zero defaults mean nothing without a state — a reader checks the state first. <b>An unknown count is
    /// <c>-1</c>, never <c>0</c></b>: a round whose attribution never ran, or an unobserved one, holds <c>-1</c> in every <c>ambiguous_*</c>
    /// column and in the two write counts. <c>authors_id_source</c> is <c>registry</c> | <c>environment</c> | <c>stored</c> | <c>healed</c>; a
    /// version of <c>0</c> says that component did not run. The lookup index serves the peer query that runs on EVERY round.</para>
    /// <para>Appended, never inserted, for the reason step 20 records; a reader opened read-only (<c>--round-counts</c>, <c>--log</c>) runs no
    /// step and asks the schema whether a column is there. An OLDER server runs none of this, its upsert names none of these columns and it
    /// never touches <c>round_authors</c>: what it re-saves leaves the projected authors where they are (its session-file save does drop the
    /// snapshot — the limit the server module notes states).</para>
    /// </remarks>
    internal const string TheRoundsAuthors = """
        CREATE TABLE IF NOT EXISTS round_authors (
            round_id              INTEGER NOT NULL REFERENCES rounds(id),
            ordinal               INTEGER NOT NULL,
            who                   TEXT NOT NULL DEFAULT '',
            agent                 TEXT NOT NULL DEFAULT '',
            requested             TEXT NOT NULL DEFAULT '',
            model                 TEXT NOT NULL DEFAULT '',
            effort                TEXT NOT NULL DEFAULT '',
            agent_type            TEXT NOT NULL DEFAULT '',
            association           TEXT NOT NULL DEFAULT '',
            window                TEXT NOT NULL DEFAULT '',
            launches              INTEGER NOT NULL DEFAULT 0,
            turns                 INTEGER NOT NULL DEFAULT 0,
            input_tokens          INTEGER NOT NULL DEFAULT 0,
            output_tokens         INTEGER NOT NULL DEFAULT 0,
            cache_creation_tokens INTEGER NOT NULL DEFAULT 0,
            cache_read_tokens     INTEGER NOT NULL DEFAULT 0,
            write_calls           INTEGER NOT NULL DEFAULT 0,
            PRIMARY KEY (round_id, ordinal)
        );
        ALTER TABLE rounds ADD COLUMN authors_state       TEXT NOT NULL DEFAULT '';
        ALTER TABLE rounds ADD COLUMN authors_session     TEXT NOT NULL DEFAULT '';
        ALTER TABLE rounds ADD COLUMN authors_id_source   TEXT NOT NULL DEFAULT '';
        ALTER TABLE rounds ADD COLUMN authors_reader      INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE rounds ADD COLUMN authors_attribution INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE rounds ADD COLUMN submodule_writes    INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE rounds ADD COLUMN uncovered_writes    INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE rounds ADD COLUMN ambiguous_agents                 INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE rounds ADD COLUMN ambiguous_launches               INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE rounds ADD COLUMN ambiguous_turns                  INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE rounds ADD COLUMN ambiguous_input_tokens           INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE rounds ADD COLUMN ambiguous_output_tokens          INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE rounds ADD COLUMN ambiguous_cache_creation_tokens  INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE rounds ADD COLUMN ambiguous_cache_read_tokens      INTEGER NOT NULL DEFAULT 0;
        CREATE INDEX IF NOT EXISTS rounds_by_authors_session ON rounds (authors_session);
        """;

    /// <summary>
    /// Step 25: which item of a plan each round, consultation and question was FOR (coai v2 E3.S8, <c>v2/architecture/server.md</c> §21).
    /// </summary>
    /// <remarks>
    /// <para><c>work_item</c> is the repository-relative path of an epoch, epic, story or task folder, as the caller named it in the optional
    /// <c>workItem</c> argument of <c>review_plan</c>, <c>review_code</c>, <c>review_document</c>, <c>review_feature</c>, <c>cons</c> and <c>consask</c>
    /// (validated by <c>WorkItems</c>: relative, inside the repository, no <c>..</c>). <b>Empty means "not attributed"</b> — every row written before
    /// this step, and every call by a caller that sent none; it is never a missing value and never a guess. One column on each of the three tables the
    /// per-item report reads: <c>rounds</c> (rewritten from the round on every re-record, as <c>round_key</c> is), <c>consultations</c> and
    /// <c>question_consults</c> (frozen at the first turn: a follow-up cannot move a consultation to another item).</para>
    /// <para>The indexes serve the one query that asks per item (<c>--plan-report</c>); each is partial over the attributed rows, so the rows of every
    /// caller that never sends the argument cost nothing.</para>
    /// <para>Appended, never inserted, for the reason step 20 records; a reader opened read-only (<c>--plan-report</c>) runs no step and asks the schema
    /// whether the column is there, so a database an older server last wrote reads as no events rather than as an error.</para>
    /// </remarks>
    internal const string TheWorkItem = """
        ALTER TABLE rounds ADD COLUMN work_item TEXT NOT NULL DEFAULT '';
        ALTER TABLE consultations ADD COLUMN work_item TEXT NOT NULL DEFAULT '';
        ALTER TABLE question_consults ADD COLUMN work_item TEXT NOT NULL DEFAULT '';
        CREATE INDEX IF NOT EXISTS rounds_by_work_item ON rounds (work_item) WHERE work_item <> '';
        CREATE INDEX IF NOT EXISTS consultations_by_work_item ON consultations (work_item) WHERE work_item <> '';
        CREATE INDEX IF NOT EXISTS question_consults_by_work_item ON question_consults (work_item) WHERE work_item <> '';
        """;

    /// <summary>
    /// Step 26: the external-role jobs of epoch 3 E1 — a PROJECTION of <c>roles/jobs/&lt;jobId&gt;/job.json</c>, which is the authority (<c>v2/epoch-3/e1-role-jobs-ba/SPEC.md</c> section 0, decision 1).
    /// </summary>
    /// <remarks>
    /// <para><c>role_jobs</c> holds one row per job: who asked (<c>role</c>, <c>repo</c>, <c>work_item</c>, <c>task_file</c>), where it stands (<c>state</c>, <c>generation</c>, <c>launcher</c>), when
    /// (<c>created_utc</c> … <c>updated_utc</c>; <b>empty means "not yet"</b>), the model that gave the answer, how many attempts there were, why it did not succeed (<c>stop</c>, <c>reason</c>) and the
    /// two numbers the router and the repair loop leave (<c>complexity</c>, <c>security</c>, <c>repair_turns</c>). <c>role_attempts</c> holds one row per try of one model (<c>ordinal</c> from 1), with
    /// its tokens. A row is rewritten from the job file on every change, so a database that missed a write catches up at the next one; a database that cannot be written changes no job.</para>
    /// <para>Retention removes a terminal job FOLDER after 30 days or past 200; the rows stay (about 1 KB each). Appended, never inserted, for the reason step 20 records; a reader opened read-only
    /// runs no step and asks the schema whether the table is there.</para>
    /// </remarks>
    internal const string TheRoleJobs = """
        CREATE TABLE IF NOT EXISTS role_jobs (
            job_id        TEXT PRIMARY KEY,
            role          TEXT NOT NULL DEFAULT '',
            repo          TEXT NOT NULL DEFAULT '',
            work_item     TEXT NOT NULL DEFAULT '',
            task_file     TEXT NOT NULL DEFAULT '',
            state         TEXT NOT NULL DEFAULT '',
            generation    INTEGER NOT NULL DEFAULT 0,
            launcher      TEXT NOT NULL DEFAULT '',
            created_utc   TEXT NOT NULL DEFAULT '',
            started_utc   TEXT NOT NULL DEFAULT '',
            ended_utc     TEXT NOT NULL DEFAULT '',
            updated_utc   TEXT NOT NULL DEFAULT '',
            final_model   TEXT NOT NULL DEFAULT '',
            attempts      INTEGER NOT NULL DEFAULT 0,
            stop          TEXT NOT NULL DEFAULT '',
            reason        TEXT NOT NULL DEFAULT '',
            repair_turns  INTEGER NOT NULL DEFAULT 0,
            complexity    INTEGER NOT NULL DEFAULT 0,
            security      INTEGER NOT NULL DEFAULT 0
        );
        CREATE TABLE IF NOT EXISTS role_attempts (
            job_id      TEXT NOT NULL REFERENCES role_jobs(job_id),
            ordinal     INTEGER NOT NULL,
            model       TEXT NOT NULL DEFAULT '',
            vendor      TEXT NOT NULL DEFAULT '',
            started_utc TEXT NOT NULL DEFAULT '',
            ended_utc   TEXT NOT NULL DEFAULT '',
            stop        TEXT NOT NULL DEFAULT '',
            reason      TEXT NOT NULL DEFAULT '',
            tokens_in   INTEGER NOT NULL DEFAULT 0,
            tokens_out  INTEGER NOT NULL DEFAULT 0,
            PRIMARY KEY (job_id, ordinal)
        );
        CREATE INDEX IF NOT EXISTS role_jobs_by_state ON role_jobs (state, updated_utc);
        """;

    /// <summary>
    /// Step 27: the claude key an attempt of a role job ran on (epoch 3 E2 s7, KEY_POOL_SPEC.md section 5) — <c>key_id</c> of <c>role_attempts</c>: the pool key's id (<c>k-</c> and 12 hex characters), <c>person-sign-in</c> for the device switch, empty for an attempt
    /// that carried no key (another vendor, a job from before the pool). The id is a hash prefix and is not a secret. A projection of <c>job.json</c> like the rest of step 26; appended, never inserted, for the reason step 20 records.
    /// </summary>
    internal const string TheKeyOfAnAttempt = """
        ALTER TABLE role_attempts ADD COLUMN key_id TEXT NOT NULL DEFAULT '';
        """;

    /// <summary>
    /// Step 28: the design and architecture gate files and what was decided at them (issue #1228) — a PROJECTION of <c>gates/&lt;session&gt;/&lt;gate&gt;-&lt;n&gt;/meta.json</c> and <c>choice.json</c>, which stay the
    /// authority: an agent waits for the file, never for a row.
    /// </summary>
    /// <remarks>
    /// <para><c>gate_files</c> holds one row per SHOWN file: whose it is, when it was drawn (<c>drawn_utc</c>, first sent to review) and shown (<c>shown_utc</c>; empty for a file shown before this step), the recommended
    /// variant, where it stands (<c>state</c>: <c>picking</c>, <c>waiting</c>, <c>chosen</c>, <c>redraw</c>) and the decision — <c>chosen</c> (a variant's id, or <c>neither</c>), its name, <c>decided_by</c>
    /// (<c>person</c> or <c>models</c>), <c>decided_utc</c>, the note, and what each model said (<c>reasons</c>, a JSON list). Empty means "not decided". <c>gate_variants</c> holds what was offered, one row per variant.</para>
    /// <para>The reviewers' result is not repeated here: a file has ONE review round, so it is the row of <c>rounds</c> with the same <c>session_id</c> and <c>stage</c> and with <c>number = file_number</c>.</para>
    /// <para>Rows are added and completed by the decision, never removed. Appended, never inserted, for the reason step 20 records.</para>
    /// </remarks>
    internal const string TheGateFiles = """
        CREATE TABLE IF NOT EXISTS gate_files (
            file_id      TEXT PRIMARY KEY,
            session_id   TEXT NOT NULL,
            repo_path    TEXT NOT NULL DEFAULT '',
            branch       TEXT NOT NULL DEFAULT '',
            gate         TEXT NOT NULL,
            stage        TEXT NOT NULL,
            file_number  INTEGER NOT NULL,
            title        TEXT NOT NULL DEFAULT '',
            plan_sha256  TEXT NOT NULL DEFAULT '',
            final_sha256 TEXT NOT NULL DEFAULT '',
            picker       TEXT NOT NULL DEFAULT '',
            drawn_utc    TEXT NOT NULL,
            shown_utc    TEXT NOT NULL DEFAULT '',
            recommended  TEXT NOT NULL DEFAULT '',
            state        TEXT NOT NULL,
            chosen       TEXT NOT NULL DEFAULT '',
            chosen_name  TEXT NOT NULL DEFAULT '',
            decided_by   TEXT NOT NULL DEFAULT '',
            decided_utc  TEXT NOT NULL DEFAULT '',
            note         TEXT NOT NULL DEFAULT '',
            reasons      TEXT NOT NULL DEFAULT '[]'
        );
        CREATE TABLE IF NOT EXISTS gate_variants (
            file_id    TEXT NOT NULL REFERENCES gate_files(file_id),
            ordinal    INTEGER NOT NULL,
            variant_id TEXT NOT NULL,
            name       TEXT NOT NULL DEFAULT '',
            summary    TEXT NOT NULL DEFAULT '',
            good       TEXT NOT NULL DEFAULT '[]',
            bad        TEXT NOT NULL DEFAULT '[]',
            effort     TEXT NOT NULL DEFAULT '',
            risk       TEXT NOT NULL DEFAULT '',
            PRIMARY KEY (file_id, variant_id)
        );
        CREATE INDEX IF NOT EXISTS gate_files_by_session ON gate_files (session_id, stage, file_number);
        """;

    /// <summary>
    /// Step 29: the rounds of manual tests and what the person answered (issue #1264) — a PROJECTION of <c>manual-tests/&lt;record&gt;/round-&lt;n&gt;/</c>, which stays the authority. A
    /// round has a row when it was shown; <c>manual_answers</c> gets its rows when it was sent. No path of a picture is kept, only how many there were.
    /// </summary>
    internal const string TheManualTests = """
        CREATE TABLE IF NOT EXISTS manual_rounds (
            file_id    TEXT PRIMARY KEY,
            record     TEXT NOT NULL,
            session_id TEXT NOT NULL,
            repo_path  TEXT NOT NULL DEFAULT '',
            branch     TEXT NOT NULL DEFAULT '',
            round      INTEGER NOT NULL,
            kind       TEXT NOT NULL,
            title      TEXT NOT NULL DEFAULT '',
            sha        TEXT NOT NULL DEFAULT '',
            target     TEXT NOT NULL DEFAULT '',
            version    TEXT NOT NULL DEFAULT '',
            shown_utc  TEXT NOT NULL,
            state      TEXT NOT NULL,
            sent_utc   TEXT NOT NULL DEFAULT ''
        );
        CREATE TABLE IF NOT EXISTS manual_answers (
            file_id  TEXT NOT NULL REFERENCES manual_rounds(file_id),
            test     TEXT NOT NULL,
            ordinal  INTEGER NOT NULL,
            title    TEXT NOT NULL DEFAULT '',
            answer   TEXT NOT NULL,
            words    TEXT NOT NULL DEFAULT '',
            pictures INTEGER NOT NULL DEFAULT 0,
            comment  TEXT NOT NULL DEFAULT '',
            PRIMARY KEY (file_id, test)
        );
        CREATE INDEX IF NOT EXISTS manual_rounds_by_record ON manual_rounds (record, round);
        """;

    /// <summary>
    /// Step 30: every call of <c>cons</c> and <c>consask</c> with the step of the work it was made at, what each consultant came to in it, and the background hellos counted by day (issue #1266).
    /// </summary>
    /// <remarks>
    /// <para>A consultation is a CONVERSATION and its row in <c>consultations</c> is completed by every turn; a CALL is one question. <c>consult_calls</c> holds the calls, so a second question on the same conversation is a second row,
    /// and a call nobody was launched for is here although no conversation exists for it. A call refused for its own input is not written: nobody was asked.</para>
    /// <para><c>consult_call_models</c> holds one row per consultant of a call. <c>outcome</c> is <c>answered</c>, <c>refused</c>, <c>failed</c>, <c>timed_out</c>, <c>cancelled</c>, <c>withheld</c> or <c>not_called</c>; <c>reason</c> is a word of
    /// <c>ConsultReasons</c>. <c>record_id</c> names the row of <c>consultations</c> the consultant's turn belongs to: a conversation named by no call was written by an older version, and is read as <c>before_version</c>.</para>
    /// <para>Calls and their consultants are added, never changed; the row of a day's hellos counts up. Appended, never inserted, for the reason step 20 records.</para>
    /// </remarks>
    internal const string TheConsultCalls = """
        CREATE TABLE IF NOT EXISTS consult_calls (
            id              TEXT PRIMARY KEY,
            tool            TEXT NOT NULL,
            step            TEXT NOT NULL,
            mandatory       INTEGER NOT NULL DEFAULT 0,
            session_id      TEXT NOT NULL DEFAULT '',
            repo_path       TEXT NOT NULL DEFAULT '',
            branch          TEXT NOT NULL DEFAULT '',
            caller_kind     TEXT NOT NULL DEFAULT '',
            caller_model    TEXT NOT NULL DEFAULT '',
            started_utc     TEXT NOT NULL,
            ended_utc       TEXT NOT NULL DEFAULT '',
            problem         TEXT NOT NULL DEFAULT '',
            consultation_id TEXT NOT NULL DEFAULT '',
            turn            INTEGER NOT NULL DEFAULT 0,
            kind            TEXT NOT NULL DEFAULT '',
            plan            TEXT NOT NULL DEFAULT '',
            epics           TEXT NOT NULL DEFAULT ''
        );
        CREATE INDEX IF NOT EXISTS consult_calls_by_time ON consult_calls (started_utc DESC);
        CREATE TABLE IF NOT EXISTS consult_call_models (
            call_id    TEXT NOT NULL REFERENCES consult_calls(id),
            ordinal    INTEGER NOT NULL,
            consultant TEXT NOT NULL,
            model      TEXT NOT NULL DEFAULT '',
            outcome    TEXT NOT NULL,
            reason     TEXT NOT NULL DEFAULT '',
            since_utc  TEXT NOT NULL DEFAULT '',
            reset_utc  TEXT NOT NULL DEFAULT '',
            tokens_in  INTEGER NOT NULL DEFAULT 0,
            tokens_out INTEGER NOT NULL DEFAULT 0,
            cost_usd   REAL,
            advice     TEXT NOT NULL DEFAULT '',
            record_id  TEXT NOT NULL DEFAULT '',
            PRIMARY KEY (call_id, ordinal)
        );
        CREATE INDEX IF NOT EXISTS consult_call_models_by_record ON consult_call_models (record_id);
        CREATE TABLE IF NOT EXISTS consult_hellos (
            day        TEXT NOT NULL,
            consultant TEXT NOT NULL,
            model      TEXT NOT NULL DEFAULT '',
            checks     INTEGER NOT NULL DEFAULT 0,
            failed     INTEGER NOT NULL DEFAULT 0,
            PRIMARY KEY (day, consultant, model)
        );
        """;
}
