using CoaiMcp.Runners.Context;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What the rule budget reaches: the canaries of the code stage's rule order, measured against the mount this repository pins.
/// </summary>
/// <remarks>
/// <para>This file also held the plan, document and feature TIERS — named lists of shared rules those stages were judged
/// against — until v2 E3.S5 removed them: coai names no rule of the shared conventions any more, and every stage reads the
/// repository's own instruction files and rule folders (a mounted <c>.agents/conventions</c> among them) in
/// <see cref="RuleOrder.ForBranch"/>'s order. The name stays because the pins below are cited by it.</para>
/// </remarks>
public sealed class StageRulesTests : IDisposable
{
    private readonly string _repo = TempDir.For("coai-stage-").Path;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_repo, recursive: true);
        }
        catch (IOException) { }
    }

    private void Write(string relative, string content)
    {
        var path = Path.Combine(_repo, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private static string Filler(string marker, int bytes) => marker + new string('x', bytes);

    private void WriteMount() =>
        Write(".gitmodules", "[submodule \"conventions\"]\n path = .agents/conventions\n url = https://example.invalid/rules\n");

    /// <summary>
    /// The base and the eight tier rules spend exactly 42 555 characters of the budget — the number every
    /// other pin in this file stands on.
    /// </summary>
    /// <remarks>
    /// <para><b>The reproduction path, and the drift guard.</b> Measured 2026-10-16 on this repository with
    /// the pinned conventions (<c>e29883f8</c>): the instruction files and this repository's own rules
    /// (the "base", 17 883) plus the eight tier rules (62 061) were 79 944. Against the old 80 000 budget that
    /// left 56 and nothing outside the tier could fit; against 90 000 it left 10 056. <b>Re-baselined twice
    /// since:</b> 2026-10-18, when <c>.agents/PROJECT.md</c> named E5's <c>--kimi-clear-marker</c> (+23, base
    /// 17 906, 79 967), and 2026-10-19 on the merged tree of E6, when it also named the one-shot mode
    /// <c>--round-authors</c> (+19, which that file must do — <c>ARequestFaultIsNotAnOldBinaryTests</c>): base
    /// 17 925, the pair 79 986, 10 014 left; the three canary tests below were re-run unchanged. To reproduce, run
    /// this test and read the two numbers in its failure message.</para>
    /// <para>It goes red when the conventions pin moves a tier rule, or when this repository's own
    /// instruction files or rules change by one character. That is the point, not a nuisance: the tail
    /// canaries below are measured against this number, so a change here means they have to be
    /// re-measured in the same change (<c>research/RESULTS_rules_selection_budget.md</c>, last section).</para>
    /// <para><b>Re-baselined 2026-10-20 (E7 merged with `main`, which holds E6).</b> The base is 17 947: `.agents/PROJECT.md` must
    /// name every one-shot mode (`ARequestFaultIsNotAnOldBinaryTests`) and now names both `--round-authors` (E6, +19, 17 925 above) and
    /// `--backfill-authors` (E7, +22). The total is 80 008, leaving 9 992 of 90 000; the tail canaries below are unaffected (the three smallest
    /// tail rules are 8 683, the fourth adds 3 460). Measured once on the merged tree from this test's own failure message.</para>
    /// <para><b>Re-baselined again 2026-10-21 (E1.S2 of the native-Linux plan, merged with `main`).</b> `.agents/PROJECT.md` also names the one-shot mode
    /// `--host-facts` (+16, which it must — `ARequestFaultIsNotAnOldBinaryTests`). The base is 17 963, the total 80 024, leaving 9 976 of 90 000; the tail
    /// canaries below ran unchanged and green (the fourth smallest tail rule, 3 460, still does not fit). Measured on the merged tree: the pinned numbers above
    /// are the ones this test reads back.</para>
    /// <para><b>Re-baselined 2026-10-22 (E6.S1 merged after E1.S2, `todo/PLAN_the_round_counter_tail_E6.md`).</b> `.agents/PROJECT.md` also names
    /// `--round-counts-merged` (+25): the base is 17 988, the total 80 049, leaving 9 951 of 90 000; the tail canaries were re-run unchanged.</para>
    /// <para><b>Re-baselined 2026-11-01 (the conventions pin moved to release <c>105d53c</c>).</b> The tier is 62 035, 26 fewer than
    /// 62 061: the shared rules the tier names changed by 26 characters between <c>115bbf8</c> and <c>105d53c</c>. The base is unchanged at 17 963.
    /// The pair is 79 998, leaving 10 002 of 90 000 (9 976 until then). <c>common/test-leftovers.md</c> is now an 8 403-character core
    /// (8 483 bytes) and its detail, <c>common/test-leftovers-detail.md</c> (30 893 characters), does not fit any tail; <c>common/plan-change-control.md</c>
    /// (12 204 characters) is larger than the free tail, so no branch shows it — by owner decision it is for agents only, not for reviewers. The tail
    /// canaries below were re-measured in the same change.</para>
    /// <para><b>Re-baselined 2026-11-05 (E6.S1 merged with `main`, which holds the pin at release <c>5863c60</c> and the 2026-11-01 re-baseline above).</b> `.agents/PROJECT.md` names `--round-counts-merged` (+25) on top of main's base 17 963: the base is 17 988, the tier stays at main's 62 035, the pair is 80 023, leaving 9 977 of 90 000 (10 002 on main). Measured on the merged tree from this test's own failure message; the tail canaries below were re-run unchanged and green (all 22 <c>StageRulesTests</c>). The figures quoted below were measured at 10 002 free. Re-measured at 9 977 with <c>RuleBudgetMeasurementTests</c> (explicit): the same 7 of 100 names draw <c>common/test-leftovers.md</c> (indexes 0, 9, 21, 34, 36, 42, 95), the widest tail is 3 and the narrowest 1, the canary tail is <c>common/gpu-lease.md</c>, <c>csharp/nuget-packages.md</c> and <c>common/durable-status.md</c>; over 3 000 names it is drawn on 153 (5.1 %) and the tail takes one rule on 930, two on 1 833, three on 237.</para>
    /// <para><b>Re-baselined 2026-11-06 (the conventions pin moved to release <c>37b9aa5</c>; the owner raised the budget to 93 301).</b> The tier is 65 336,
    /// 3 301 more than 62 035: <c>common/testing.md</c>, a tier rule, grew by 3 301 characters. The base is unchanged at 17 988. The pair is 83 324, which
    /// at the old 90 000 left 6 676 and put <c>common/test-leftovers.md</c> on no branch; the owner's decision (after two consultants, consult 53578f8a) raised
    /// <c>RuleFiles.DefaultBudgetBytes</c> to 93 301, which leaves 9 977 (93 301 - 83 324), exactly what it was before this pin. Measured with
    /// <c>RuleBudgetMeasurementTests</c> (explicit): base 17 988, tier 65 336, free 9 977. The pins below were changed first and read back.</para>
    /// <para><b>Re-baselined 2026-11-22 (coai v2 E3.S2: three one-shot modes removed).</b> `.agents/PROJECT.md` no longer names `--cadence`,
    /// `--security-prompt-text` and `--check-security` (-59 together: 13 + 26 + 20), which it must not
    /// (`ARequestFaultIsNotAnOldBinaryTests` holds the list to the modes the binary knows). The base is 17 929, the tier unchanged at 65 336, the pair
    /// 83 265, leaving 10 036 of 93 301 (9 977 until then); the tail canaries below ran unchanged and green.</para>
    /// <para><b>Re-baselined 2026-11-22 (coai v2 E3.S4: <c>--band-json</c>).</b> `.agents/PROJECT.md` names the new one-shot mode
    /// (+15, `, \`--band-json\``), which it must (`ARequestFaultIsNotAnOldBinaryTests`). The base is 17 944, the tier unchanged at 65 336, the pair
    /// 83 280, leaving 10 021 of 93 301; the tail canaries below ran unchanged and green.</para>
    /// <para><b>Re-baselined 2026-11-22 (coai v2 E3.S6: <c>--setup-clients</c> and <c>--install</c>).</b> `.agents/PROJECT.md` names the two new one-shot modes
    /// (+32, `, \`--setup-clients\`, \`--install\``), which it must (`ARequestFaultIsNotAnOldBinaryTests`). The base is 17 976, the tier unchanged at 65 336, the pair
    /// 83 312, leaving 9 989 of 93 301; the tail canaries below ran unchanged and green.</para>
    /// <para><b>Re-baselined 2026-11-22 (coai v2 E3.S7: <c>--roles</c>).</b> `.agents/PROJECT.md` names the new one-shot mode
    /// (+11, `, \`--roles\``), which it must (`ARequestFaultIsNotAnOldBinaryTests`). The base is 17 987, the tier unchanged at 65 336, the pair
    /// 83 323, leaving 9 978 of 93 301; the tail canaries below ran unchanged and green.</para>
    /// <para><b>Re-baselined 2026-11-22 (coai v2 E3 merged E1: <c>--migrate-v2</c>).</b> `.agents/PROJECT.md` names the one-shot mode `--migrate-v2` beside E3's own list
    /// (+16, `, \`--migrate-v2\``), which it must (`ARequestFaultIsNotAnOldBinaryTests`). The base is 18 003, the tier unchanged at 65 336, the pair
    /// 83 339, leaving 9 962 of 93 301; the tail canaries below ran unchanged and green. E1 alone had pinned 18 004 (it still named `--cadence` and two more modes E3 removed).</para>
    /// <para><b>Re-baselined 2026-11-22 (coai v2 E3.S8: <c>--plan-report</c>).</b> `.agents/PROJECT.md` names the new one-shot mode
    /// (+17, `, \`--plan-report\``), which it must (`ARequestFaultIsNotAnOldBinaryTests`). The base is 18 020, the tier unchanged at 65 336, the pair
    /// 83 356, leaving 9 945 of 93 301; the tail canaries below ran unchanged and green.</para>
    /// <para><b>Re-baselined 2026-11-23 (epoch 3 E1 s2: <c>--validate-work</c>).</b> `.agents/PROJECT.md` names the new one-shot mode
    /// (+19, `, \`--validate-work\``), which it must (`TheValidateWorkModeTests`). The base is 18 039, the tier unchanged at 65 336, the pair
    /// 83 375, leaving 9 926 of 93 301; the tail canaries below ran unchanged and green.</para>
    /// <para><b>Re-baselined 2026-11-23 (epoch 3 E1 s1: <c>--role-run</c>).</b> `.agents/PROJECT.md` names the new one-shot mode
    /// (+14, `, \`--role-run\``), which it must (`ARoleRunnerTests`). The base is 18 053, the tier unchanged at 65 336, the pair
    /// 83 389, leaving 9 912 of 93 301; the tail canaries below ran unchanged and green.</para>
    /// <para><b>Re-baselined 2026-11-23 (epoch 3 E1 s4: <c>--role-delta</c>).</b> `.agents/PROJECT.md` names the new one-shot mode
    /// (+16, `, \`--role-delta\``), which it must (`ARoleDeltaTests`). The base is 18 069, the tier unchanged at 65 336, the pair
    /// 83 405, leaving 9 896 of 93 301; the tail canaries below ran unchanged and green.</para>
    /// <para><b>Re-baselined 2026-11-24 (epoch 3 E2 s7: <c>--keys</c>).</b> `.agents/PROJECT.md` names the new one-shot mode
    /// (+10, `, \`--keys\``), which it must (`AKeysModeTests`). The base is 18 079, the tier unchanged at 65 336, the pair
    /// 83 415, leaving 9 886 of 93 301; the tail canaries below ran unchanged and green (checked in this change).</para>
    /// <para><b>Re-baselined 2026-12-01 (the conventions pin moved to release <c>a7a08b5</c>: the shared rules were cleaned up).</b> The tier is 24 486, 40 850 fewer than
    /// 65 336: the eight tier rules shrank together; <c>common/testing.md</c> is 11 123 now and the other seven sum to 13 363. The base is unchanged at
    /// 18 069. The pair is 42 555, leaving 50 746 of 93 301 (9 896 until then). The budget is NOT changed here: it stays the owner's 93 301 of 2026-11-06; whether it should now fall is the owner's
    /// decision, noted in <c>research/RESULTS_rules_selection_budget.md</c> (2026-12-01). The tail canaries below were re-measured in the same change with
    /// <c>RuleBudgetMeasurementTests</c> (explicit); they no longer say "at most three", because the tail now holds 11 rules on the canary branch.</para>
    /// <para><b>Merged 2026-12-02 (the E2 branch meets main's a7a08b5; the pin is release 198fc674, which changed no rule file).</b> The base is 18 079 (E2's `--keys`, +10), the tier 24 486, the pair 42 565, leaving 50 736 of 93 301.</para>
    /// <para><b>Merged 2026-12-02 (the E3 branch meets the final E2 branch, 45d899bc).</b> `.agents/PROJECT.md` is the same on both sides since their common base 39229214 (neither changed it), so the numbers do not move: measured by running this test, the base is 18 079, the tier 24 486, the pair 42 565, leaving 50 736 of 93 301. The pin is release 198fc674.</para>
    /// <para><b>Merged 2026-12-02 (the E4 branch meets the E3 branch, a48f59e2, which holds main 82b37bdf and the final E2).</b> E4 named <c>--validate-toolchain</c> in <c>.agents/PROJECT.md</c> (+24, <c>, \`--validate-toolchain\`</c>), which it must (<c>TheValidateToolchainModeTests</c>); the E3 side did not change that file. Measured by running this test: the base is 18 103 (18 079 + 24), the tier 24 486, the pair 42 589, leaving 50 712 of 93 301. The pin is release 198fc674.</para>
    /// <para><b>Epoch 4 E1 s2 (2026-12-02).</b> The hook mode is named in <c>.agents/PROJECT.md</c> (+14, <c>, \`--ask-hook\`</c>), which it must (<c>TheAskHookInputTests</c>). Measured by running this test: the base is 18 117, the tier 24 486, the pair 42 603, leaving 50 698 of 93 301.</para>
    /// <para><b>Epoch 4 E4 s2 (2026-12-05).</b> The two reader modes are named in <c>.agents/PROJECT.md</c> (+37, <c>, \`--prompts-json\`, \`--commands-json\`</c>), which they must (<c>ThePromptsJsonModeTests</c>). Measured by running this test on the branch merged with main (epoch 4 E1 s2 included): the base is 18 154 (18 117 + 37), the tier 24 486, the pair 42 640, leaving 50 661 of 93 301.</para>
    /// <para><b>Merged 2026-12-02 (the E5 branch meets the E4 branch, ba6fe117).</b> E5 did not change <c>.agents/PROJECT.md</c> (it named no new mode: the scheduler is started by the tool <c>start_work</c> and run by the existing <c>--role-run</c>), so the numbers do not move: measured by running this test, the base is 18 103, the tier 24 486, the pair 42 589, leaving 50 712 of 93 301. The pin is release 198fc674.</para>
    /// <para><b>Re-baselined 2026-12-02 (epoch 4 E5 s1: <c>--plan-tree</c>).</b> `.agents/PROJECT.md` names the new one-shot mode (+15, `, \`--plan-tree\``), which it must (`ThePlanTreeModeTests`, `TheSanctionedModesAreTheOnesTheDocumentNames`). Merged with main (epoch 4 E1 s2 named <c>--ask-hook</c>, +14): the base is 18 132, the tier unchanged at 24 486, the pair 42 618, leaving 50 683 of 93 301; the tail canaries below ran unchanged and green.</para>
    /// <para><b>Merged 2026-12-06 (E5 meets main after E4 #1097).</b> Main pins 18 154 (E4 named --prompts-json and --commands-json); E5 adds --plan-tree (+15): the base is 18 169, the sum 42 655.</para>
    /// <para><b>Re-baselined 2026-12-11 (data folder backup E1.S6: <c>--backup</c>, <c>--backup-status</c>).</b> The two one-shot modes are named in <c>.agents/PROJECT.md</c> (+31, <c>, \`--backup\`, \`--backup-status\`</c>), which they must (<c>ARequestFaultIsNotAnOldBinaryTests</c>). Measured by running this test: the base is 18 200, the tier 24 486, the pair 42 686, leaving 50 615 of 93 301; the tail canaries passed unchanged in the same run.</para>
    /// <para><b>Re-baselined 2026-12-12 (data folder backup E3: <c>--backup-restore</c>).</b> The restore mode is named in <c>.agents/PROJECT.md</c> (+20, <c>`--backup-restore`, </c>), which it must (<c>TheSanctionedModesAreTheOnesTheDocumentNames</c>). Measured by running this test: the base is 18 220, the tier 24 486, the pair 42 706, leaving 50 595 of 93 301.</para>
    /// <para>The unit is the one the collector spends: characters of the line-ending-normalised text
    /// (<c>RuleFile.Text.Length</c>), which is what <c>RuleFiles.DefaultBudgetBytes</c> calls bytes. They
    /// differ for the non-ASCII characters in these files, and are equal on every platform.</para>
    /// </remarks>
    [Fact]
    public void AtTheDefaultBudget_TheBaseAndTheTier_SpendExactlyTheirPinnedBytes()
    {
        // No budget in the way, so the whole corpus is in the bundle and the split is ours to make.
        var everything = CollectTheRealCorpus("canary/the-tail", budget: 10_000_000, out _);

        var baseBytes = everything.Files
            .Where(file => file.Path.Equals(file.WithinMount, StringComparison.Ordinal))
            .Sum(file => file.Text.Length);
        var tierBytes = everything.Files
            .Where(file => !file.Path.Equals(file.WithinMount, StringComparison.Ordinal) && RuleOrder.IsTier(file.WithinMount))
            .Sum(file => file.Text.Length);

        var message = $"base {baseBytes} + tier {tierBytes} = {baseBytes + tierBytes} (pinned: 18 220 + 24 486 = 42 706 of 93 301, since the data folder backup E3 named --backup-restore in .agents/PROJECT.md, +20; 18 200 + 24 486 = 42 686 of 93 301, since the data folder backup E1.S6 named --backup and --backup-status in .agents/PROJECT.md, +31; 18 169 + 24 486 = 42 655 of 93 301, since epoch 4 E5 s1 named --plan-tree in .agents/PROJECT.md after E4 (#1097), +15; 18 154 + 24 486 = 42 640 of 93 301, since epoch 4 E4 s2 named --prompts-json and --commands-json in .agents/PROJECT.md, +37; 18 117 + 24 486 = 42 603, since epoch 4 E1 s2 named --ask-hook in .agents/PROJECT.md, +14; 18 103 + 24 486 = 42 589, since the E4 branch (epoch 3 E4 s7 named --validate-toolchain in .agents/PROJECT.md, +24) met the E3 branch; 18 079 + 24 486 = 42 565, since the E2 branch (epoch 3 E2 s7 named --keys in .agents/PROJECT.md, +10) met the a7a08b5 pin; 18 069 + 24 486 = 42 555 of 93 301 on main, since the conventions pin moved to a7a08b5 and the shared rules shrank on 2026-12-01; 18 069 + 65 336 = 83 405 of 93 301 until then, since epoch 3 E1 s4 named --role-delta in .agents/PROJECT.md; 18 053 + 65 336 = 83 389, since epoch 3 E1 s1 named --role-run in .agents/PROJECT.md; 18 039 + 65 336 = 83 375, since epoch 3 E1 s2 named --validate-work in .agents/PROJECT.md; 18 020 + 65 336 = 83 356, since coai v2 E3.S8 named --plan-report in .agents/PROJECT.md; 18 003 + 65 336 = 83 339, since coai v2 E3 merged E1 and named --migrate-v2 in .agents/PROJECT.md; 17 987 + 65 336 = 83 323, since coai v2 E3.S7 named --roles in .agents/PROJECT.md; 17 976 + 65 336 = 83 312, since coai v2 E3.S6 named --setup-clients and --install in .agents/PROJECT.md; 17 944 + 65 336 = 83 280, since coai v2 E3.S4 named --band-json in .agents/PROJECT.md; 17 929 + 65 336 = 83 265, since coai v2 E3.S2 removed three one-shot modes from .agents/PROJECT.md; 17 988 + 65 336 = 83 324 of 93 301, since the conventions pin moved to 37b9aa5 and the owner raised the budget on 2026-11-06; 17 988 + 62 035 = 80 023 of 90 000, since E6.S1's --round-counts-merged met the conventions pin 105d53c on 2026-11-05; 17 988 + 62 061 = 80 049 on the E6.S1 branch before the merge; 17 963 + 62 035 = 79 998 since the conventions pin moved to 105d53c on 2026-11-01; 17 963 + 62 061 = 80 024 until then; 17 947 + 62 061 = 80 008 before E1.S2's --host-facts; 17 925 + 62 061 = 79 986 before E7). "
            + "WHEN THIS FAILS the headroom the tail canaries are measured against has moved: re-measure "
            + "research/RESULTS_rules_selection_budget.md, then re-baseline the canaries below in the same change.";

        tierBytes.Should().Be(24_486, message);
        baseBytes.Should().Be(18_220, message);
        (baseBytes + tierBytes).Should().Be(42_706, message);
    }

    /// <summary>
    /// At the default budget the ROTATED TAIL holds at most nineteen rules — and on the canary branch it is exactly
    /// these eleven.
    /// </summary>
    /// <remarks>
    /// <para><b>A canary over the real mounted corpus, re-measured 2026-10-16 at the operator's 90 000-byte
    /// budget (it was 80 000, and read zero).</b> Base plus tier came to 79 944 (80 008 since 2026-10-20)
    /// (<see cref="AtTheDefaultBudget_TheBaseAndTheTier_SpendExactlyTheirPinnedBytes"/>), leaving 9 992 of 90 000 (it was 10 056);
    /// the smallest rule outside the tier is <c>common/durable-status.md</c> at 2 197. At 80 000 the leftover
    /// was 56 and NOTHING in the tail fitted on any branch, so <c>common/test-leftovers.md</c> (4 706) reached
    /// no reviewer. Now the walk takes whatever fits in the order the branch draws: over 3 000 branch names
    /// one rule on 30 %, two on 62 %, three on 8 % — never four, because the three smallest rules together
    /// are 8 683 and the fourth smallest adds 3 460 (12 143 together) against 9 992.</para>
    /// <para><b>Two assertions.</b> On the canary branch the tail is EXACTLY <c>common/gpu-lease.md</c>,
    /// <c>csharp/nuget-packages.md</c> and <c>common/durable-status.md</c> in that order (88 730 characters
    /// in all) — the identities and the count, not a bound, because "at most three" is satisfied by a tail
    /// of the wrong three. And over one hundred fixed branch names no branch reaches more than three, the
    /// measured maximum, so a tail that grows — a bigger budget, a shrinking base or tier, a pin that moves a
    /// rule — fails here as news rather than as a defect.</para>
    /// <para><b>Re-measured 2026-11-01 (pin 105d53c).</b> The leftover is 10 002 of 90 000. The identities and the count are unchanged: the canary
    /// branch's tail is still these three rules, now 88 721 characters in all with the base and the tier. The smallest rules outside the tier are
    /// 2 197, 3 066, 3 421 and 3 460: the three smallest are 8 684 and the fourth adds 3 460 (12 144 together), still more than 10 002, so
    /// never four. Over 3 000 branch names: one rule on 35 %, two on 58 %, three on 7 %.</para>
    /// <para><b>Re-measured 2026-11-06 (pin 37b9aa5, budget 93 301).</b> The leftover is 9 977 of 93 301 (93 301 - 83 324), the figure it was before this pin
    /// (10 002 at pin 105d53c, 9 977 since the 2026-11-05 merge). The canary list is unchanged: the tail on the canary branch is still these three
    /// rules, now 92 047 characters in all with the base and the tier. The smallest rules outside the tier are still 2 197, 3 066, 3 421 and 3 460, so
    /// the three smallest are 8 684 and the fourth adds 3 460 (12 144 together), more than 9 977: never four. Over 3 000 branch names: one rule on 1 102
    /// (36.7 %), two on 1 655 (55.2 %), three on 243 (8.1 %); the widest tail among the hundred is 3.</para>
    /// <para><b>Re-measured 2026-12-01 (pin a7a08b5): the tail is no longer three rules.</b> The shared rules were cleaned up: the tier is 24 486 (it was 65 336), the pair
    /// 42 555, and the leftover 50 746 of 93 301. The rules outside the tier are 33 files from 938 to 18 322 characters. On the canary branch the tail is
    /// <c>common/http-contracts.md</c>, <c>common/planning-docs.md</c>, <c>common/subagent-models.md</c>, <c>common/coai-feature-gate.md</c>, <c>common/dependencies.md</c>,
    /// <c>csharp/nuget-packages.md</c>, <c>common/coai-consultant.md</c>, <c>common/rule-ownership.md</c>, <c>common/one-road-in.md</c>, <c>common/coai-review-gate.md</c> and
    /// <c>csharp/dotnet-build.md</c> (24 files and 93 089 characters in all with the base and the tier). Over the hundred fixed names the tail is 7 to 19 rules (narrowest
    /// <c>fix/issue-91-thing</c>, widest <c>feat/branch-44</c>); over 3 000 names it is 6 to 20 (mean about 13). <c>common/gpu-lease.md</c>, which the old canary
    /// named, no longer exists in the shared rules. The bound below is the measured maximum, 19, and the floor of the next test is the measured minimum, 7.</para>
    /// <para>The identities are a pure function of (branch, rule name, sizes): the SHA-256 order is the same
    /// on every machine. They move when the budget, a rule's size or this repository's own files move —
    /// which the base-and-tier test above turns red first.</para>
    /// </remarks>
    [Fact]
    public void AtTheDefaultBudget_TheRotatedTail_IsExactlyTheMeasuredRules()
    {
        var bundle = CollectTheRealCorpus("canary/the-tail", out var corpus);

        AssertTheWholeTierWasShown(bundle, corpus);

        TailOf(bundle).Should().Equal(
            [
                "common/http-contracts.md", "common/planning-docs.md", "common/subagent-models.md", "common/coai-feature-gate.md",
                "common/dependencies.md", "csharp/nuget-packages.md", "common/coai-consultant.md", "common/rule-ownership.md",
                "common/one-road-in.md", "common/coai-review-gate.md", "csharp/dotnet-build.md",
            ],
            "measured 2026-10-16 at 90 000 bytes, 2026-11-06 at 93 301 (then three rules) and 2026-12-01 at pin a7a08b5 (these eleven), in the order the branch draws them. "
            + "WHEN THIS FAILS the tail has changed, which is news and not a defect. Re-baseline in the same "
            + "change: (1) re-measure research/RESULTS_rules_selection_budget.md, (2) update the claim in "
            + "RuleOrder.ForBranch, RuleFiles.DefaultBudgetBytes and research/module_runners.md, (3) re-pin "
            + "this list and the bound below.");

        var widest = TailsOfTheFixedBranches.Value.MaxBy(entry => entry.Tail.Count);

        widest.Tail.Should().HaveCountLessThanOrEqualTo(19,
            $"branch '{widest.Branch}' reached [{string.Join(", ", widest.Tail)}] and at most nineteen rules fit "
            + "(measured 2026-12-01, pin a7a08b5): the leftover is 50 746 of 93 301 since 2026-12-01 (9 896 of 93 301 until then, 9 977 of 90 000 from the 2026-11-05 merge until pin 37b9aa5, 10 002 from 2026-11-01, 9 976 before 2026-11-01, 9 992 before 2026-10-21), and the smallest rules outside the tier are 938, 1 180, 1 349 "
            + "and 1 352. That number is the same on every platform since the collector stopped spending the "
            + "budget on carriage returns.");
    }

    /// <summary>
    /// The room the default budget buys exists on EVERY branch, not only on the canary one.
    /// </summary>
    /// <remarks>
    /// The other half of the canary above, and the one that would have caught the budget being
    /// lowered or the base growing back to the brim: a bound of "at most N" is satisfied by zero,
    /// which is exactly the state at 80 000 bytes — 56 bytes left, nothing eligible, a new rule that no
    /// reviewer could ever read. Measured 2026-10-16: at least one tail rule on every one of 3 000 branch
    /// names, so every one of these hundred.
    /// <para><b>Re-measured 2026-12-01 (pin a7a08b5).</b> The floor is now 7 rules, not 1: the narrowest tail among the hundred is 7 (<c>fix/issue-91-thing</c>), with 50 746 free and the
    /// smallest rule outside the tier at 938. The pin is the measured minimum, so a tier that grows back into the headroom fails here as news.</para>
    /// <para><b>Re-measured 2026-11-06 (pin 37b9aa5, budget 93 301).</b> Unchanged: the narrowest tail among the hundred is still one rule
    /// (<c>feat/branch-0</c>), with 9 977 free and the smallest rule outside the tier at 2 197. At the old 90 000 the free tail would have been 6 676
    /// and the smallest rule would still have fit; what the owner's raise protects is <c>common/test-leftovers.md</c>, pinned below.</para>
    /// </remarks>
    [Fact]
    public void AtTheDefaultBudget_EveryBranchReachesTheMeasuredTailFloor()
    {
        var emptiest = TailsOfTheFixedBranches.Value.MinBy(entry => entry.Tail.Count);

        emptiest.Tail.Should().HaveCountGreaterThanOrEqualTo(7,
            $"branch '{emptiest.Branch}' reached {emptiest.Tail.Count} tail rules, fewer than the 7 measured on 2026-12-01 (pin a7a08b5). The tier leaves about 50 KB of the default "
            + "budget (93 301 since 2026-11-06, 90 000 before; about 10 KB until the pin of 2026-12-01) and the smallest rule outside it is 938: if too few fit, the base or the tier grew into "
            + "the headroom the operator paid for on 2026-10-16 (it was 56 bytes at 80 000, and a rule added to "
            + "the corpus then reached nobody)");
    }

    /// <summary>
    /// <c>common/test-leftovers.md</c> reaches reviewers through the tail — on the branches that draw it.
    /// </summary>
    /// <remarks>
    /// <para>The rule the budget was raised for. It is outside the tier, so it is drawn, not owed: over
    /// 3 000 branch names it was shown on 9.8 % when it was 4 706 bytes. Two branches that draw it and two that do not are
    /// pinned, because "reaches reviewers" is only true while BOTH halves hold — a rule that every
    /// branch shows belongs in the tier, and one no branch shows is the 80 000-byte state again. The
    /// branches are arbitrary and the draw is a pure function of (branch, rule), so the answer is the same
    /// on every machine.</para>
    /// <para>Fails when the rule is resized, the budget or base moves, or the hash order changes — each is
    /// news. Re-measure and re-pick the branches in the same change.</para>
    /// <para><b>Re-picked 2026-11-01 (pin 105d53c), from the documented population.</b> The rule is now an 8 403-character core (8 483 bytes) and
    /// the free tail is 10 002, so it fits only as the first rule the branch draws. Measured through the production collector over the
    /// hundred names of <c>TheFixedBranches</c> (<c>feat/branch-&lt;i&gt;</c> for even i, <c>fix/issue-&lt;i&gt;-thing</c> for odd, i in 0..99):
    /// <b>7 of 100 draw it</b> (indexes 0, 9, 21, 34, 36, 42, 95); over 3 000 names of the same shape 147 do (4.9 %). The pinned rows are the
    /// two LOWEST indexes that draw it (<c>feat/branch-0</c>, <c>fix/issue-9-thing</c>) and the two lowest that do not (<c>fix/issue-1-thing</c>,
    /// <c>feat/branch-2</c>). Both halves hold, so the rule is neither a tier rule nor out of reach.</para>
    /// <para><b>Re-picked 2026-12-01 (pin a7a08b5).</b> The rule is a 2 784-character core now (it was 8 794) and the free tail is 50 746, so it no longer needs to be the first rule a branch
    /// draws. Measured through the production collector with <c>RuleBudgetMeasurementTests</c>: <b>42 of the 100 fixed branches draw it</b> and 1 194 of 3 000 names (39.8 %). The pinned rows
    /// are the two LOWEST indexes that draw it (<c>feat/branch-0</c>, <c>fix/issue-1-thing</c>) and the two lowest that do not (<c>feat/branch-2</c>, <c>fix/issue-5-thing</c>); the old rows
    /// <c>fix/issue-9-thing</c> (true) and <c>fix/issue-1-thing</c> (false) were replaced because the second now draws it. Both halves hold, so the rule is neither a tier rule nor out of reach.
    /// The branch names and the rule's neighbours are a pure function of (branch, rule), so the answer is the same on every machine.</para>
    /// <para><b>Re-measured 2026-11-06 (pin 37b9aa5, budget 93 301).</b> The core is 8 794 characters (8 403 until 2026-11-02, pin 5863c60), unchanged by this pin, and the owner's raise
    /// to 93 301 leaves 9 977 free, so it still fits only as the first rule a branch draws (9 977 - 8 794 = 1 183, less than the smallest other tail rule,
    /// 2 197). At 90 000 the free tail would have been 6 676 and the core would have fit on no branch: the four rows would have read false. Measured through the
    /// production collector with <c>RuleBudgetMeasurementTests</c>: 7 of the 100 fixed branches draw it, the same indexes as before (0, 9, 21, 34, 36, 42, 95);
    /// over 3 000 names it is drawn on 153 (5.1 %). The four pinned rows are unchanged and were confirmed, not assumed.</para>
    /// </remarks>
    [Theory]
    [InlineData("feat/branch-0", true)]
    [InlineData("fix/issue-1-thing", true)]
    [InlineData("feat/branch-2", false)]
    [InlineData("fix/issue-5-thing", false)]
    public void AtTheDefaultBudget_TheTestLeftoversRule_IsShownOnTheBranchesThatDrawIt(string branch, bool shown)
    {
        var bundle = CollectTheRealCorpus(branch, out _);

        TailOf(bundle).Contains("common/test-leftovers.md").Should().Be(shown,
            $"measured 2026-11-01 at 90 000 bytes (pin 105d53c), 2026-11-06 at 93 301 (pin 37b9aa5; 7 of the 100 fixed branches drew it) and 2026-12-01 at pin a7a08b5 (42 of the 100 draw it): branch '{branch}' {(shown ? "draws" : "does not draw")} "
            + "common/test-leftovers.md into the rotated tail");
    }

    /// <summary>
    /// A fixed, arbitrary set of branch names — the first hundred of the three thousand the measurement
    /// used (<c>feat/branch-&lt;i&gt;</c> for even i, <c>fix/issue-&lt;i&gt;-thing</c> for odd).
    /// </summary>
    private static IEnumerable<string> TheFixedBranches =>
        Enumerable.Range(0, 100).Select(i => i % 2 == 0 ? $"feat/branch-{i}" : $"fix/issue-{i}-thing");

    /// <summary>
    /// The tail the PRODUCTION collector selects for each of <see cref="TheFixedBranches"/>, worked out ONCE
    /// for the class.
    /// </summary>
    /// <remarks>
    /// The bound test and the reachability test both ask the same hundred questions of the same corpus, and
    /// each question is a full read of every rule file. Neither <c>RuleFiles</c> nor <c>RuleOrder</c> takes
    /// the files' text from memory, and a production seam added only for a test is the wrong trade, so the
    /// saving is taken at this level: one pass shared by both tests (a hundred collections instead of two
    /// hundred) with every assertion unchanged. <c>PublicationOnly</c> so that a failure — or the skip a
    /// missing mount raises — is not cached for the tests that follow.
    /// </remarks>
    private static readonly Lazy<IReadOnlyList<(string Branch, IReadOnlyList<string> Tail)>> TailsOfTheFixedBranches =
        new(() => [.. TheFixedBranches.Select(branch => (Branch: branch, Tail: TailOf(CollectTheRealCorpus(branch, out _))))],
            LazyThreadSafetyMode.PublicationOnly);

    /// <summary>
    /// The real corpus this repository mounts, through the PRODUCTION collector at the default budget.
    /// </summary>
    /// <remarks>
    /// Through the PRODUCTION collector, not a byte-count beside it. Three reviewers made the same
    /// point and they were right: a parallel calculation certifies its own arithmetic, so if Collect
    /// ever changes how it measures or skips, a canary could pass while a tail rule really is selected —
    /// or fail while none is. It also makes the test read whatever the platform reads. The branch name
    /// decides only WHICH tail rules are drawn; the tier is fixed on every branch.
    /// <c>TwoBranches_SeeDifferentTails</c> in RuleOrderTests covers the branch-sensitivity of the ORDER.
    /// </remarks>
    private static RuleBundle CollectTheRealCorpus(string branch, out string corpus) =>
        CollectTheRealCorpus(branch, RuleFiles.DefaultBudgetBytes, out corpus);

    /// <summary>The same, at a budget the caller names — the measuring test needs no budget in the way.</summary>
    private static RuleBundle CollectTheRealCorpus(string branch, int budget, out string corpus)
    {
        corpus = RequireTheMount("the rotated-tail canary");
        var repoRoot = Directory.GetParent(corpus)!.Parent!.FullName;

        return RuleFiles.Collect(repoRoot, budget, RuleOrder.ForBranch(branch));
    }

    /// <summary>
    /// "Nothing more fits after the tier" says nothing until the tier really was selected — and a bundle
    /// holding one tail rule and no tier rule would have satisfied a bare NotBeEmpty. The expectation is
    /// derived from the production table rather than retyped.
    /// </summary>
    private static void AssertTheWholeTierWasShown(RuleBundle bundle, string corpus) =>
        MountRulesOf(bundle).Where(RuleOrder.IsTier).Should().BeEquivalentTo(
            RuleOrder.TierRules.Where(entry => File.Exists(Path.Combine(corpus, Native(entry)))),
            "the tier is what spends the budget, so every tier rule present in the corpus must be shown");

    /// <summary>
    /// The same corpus reaches the same reviewers, whichever line endings the checkout has.
    /// </summary>
    /// <remarks>
    /// <para><b>It did not, and the cost was a rule nobody received.</b> The budget was spent on
    /// <c>text.Length</c> over what the file holds on disk, and a CRLF checkout carries one extra
    /// character per line — about 1 KB across the tier alone, against a margin of a few hundred
    /// bytes. So a Windows machine's reviewers were handed SEVEN tier rules where a Linux
    /// machine's were handed eight, for the same commit.</para>
    /// <para><b>Why it went unseen.</b> Every job in <c>ci.yml</c> is <c>ubuntu-latest</c>; the only
    /// Windows legs are the release matrix, so the one check that could see this ran on a tag and
    /// nowhere else. The commit that last moved this cliff said as much — <i>"this worktree is CRLF
    /// … so a local run cannot answer the question"</i> — and measured the LF delta alone. It was a
    /// fair reading of what CI showed and the question was being asked in the one place nothing
    /// reported.</para>
    /// <para>Asserted as an EQUALITY between two corpora rather than a count, because a count would
    /// pass the day both sides lose the same rule.</para>
    /// </remarks>
    [Fact]
    public void ACrlfCheckout_ReachesTheSameRulesAsAnLfOne()
    {
        // Sized to STRADDLE the cliff, because that is the only place the difference shows:
        // 400 lines of 19 characters is 8 000 bytes under LF and 8 400 under CRLF, so a budget
        // of 16 400 fits two rules one way and one the other. A fixture whose sizes do not
        // straddle it passes against the defect - the first version of this one did.
        var tier = RuleOrder.TierRules;
        WriteMount();
        foreach (var entry in tier)
        {
            Write($".agents/conventions/{entry}", Lines(400, "\n"));
        }
        var underLf = MountRulesOf(RuleFiles.Collect(_repo, 16_400, RuleOrder.Walk));

        foreach (var entry in tier)
        {
            Write($".agents/conventions/{entry}", Lines(400, "\r\n"));
        }
        var underCrlf = MountRulesOf(RuleFiles.Collect(_repo, 16_400, RuleOrder.Walk));

        underLf.Should().HaveCount(2,
            "the fixture is only meaningful while it straddles the cliff, and this is the half "
            + "that says so: if the LF side stops fitting two rules the sizes above need re-deriving");

        underCrlf.Should().BeEquivalentTo(underLf,
            "the same rules must reach a reviewer whichever line endings the checkout has — a budget "
            + "spent on carriage returns hands a Windows machine fewer rules than a Linux one for the "
            + "same commit, and the only check that can see it runs on a release");
    }

    /// <summary>Lines of a fixed width, with the endings a caller asks for.</summary>
    private static string Lines(int count, string ending) =>
        string.Concat(Enumerable.Repeat(new string('x', 19) + ending, count));

    /// <summary>
    /// Given room, the collector DOES reach past the tier — so the canary above measures a budget,
    /// not a broken mechanism.
    /// </summary>
    /// <remarks>
    /// The other half of the pair a code round asked for. Without this, a green
    /// <c>AtTheDefaultBudget_TheRotatedTail_IsExactlyTheMeasuredRules</c> is equally consistent with "the tail is out of
    /// budget" and "the tail is never collected at all", and only the first is true.
    /// </remarks>
    [Fact]
    public void GivenRoom_TheCollectorDoesReachPastTheTier()
    {
        WriteMount();
        Write(".agents/conventions/common/security.md", Filler("security", 1_000));
        Write(".agents/conventions/common/git-workflow.md", Filler("git-workflow", 1_000));
        Write(".agents/conventions/common/pull-requests.md", Filler("pull-requests", 1_000));

        var paths = RuleFiles.Collect(_repo, 200_000, RuleOrder.ForBranch("feat/room")).Files
            .Select(file => file.WithinMount).ToList();

        paths.Should().Contain("common/security.md", "the tier rule leads");
        paths.Should().Contain(["common/git-workflow.md", "common/pull-requests.md"],
            "and the rules outside the tier follow it when the budget allows");
    }

    /// <summary>The rules a bundle took from a MOUNT, whatever their depth.</summary>
    /// <remarks>
    /// <c>RuleFiles.Candidate</c> strips the mount prefix and leaves a non-mounted file's
    /// <c>WithinMount</c> equal to its <c>Path</c>, so the difference between the two IS the
    /// production answer to "did this come from the mount". A code round caught the earlier
    /// version matching exactly two path segments against four hard-coded directory names: the
    /// walk sets <c>RecurseSubdirectories</c>, so splitting a rule into <c>common/testing/*.md</c>
    /// — the whole point of the modularization follow-up — produced selected files this dropped
    /// before counting, which would have kept the canary green on the very day it must fire.
    /// </remarks>
    private static IEnumerable<string> MountRulesOf(RuleBundle bundle) =>
        bundle.Files
            .Where(file => !file.Path.Equals(file.WithinMount, StringComparison.Ordinal))
            .Select(file => file.WithinMount);

    /// <summary>Those of them the ORDER does not rank as tier — the rotated tail, as selected.</summary>
    private static IReadOnlyList<string> TailOf(RuleBundle bundle) =>
        [.. MountRulesOf(bundle).Where(within => !RuleOrder.IsTier(within))];

    /// <summary>
    /// A mounted rule in a SUBDIRECTORY is still a tail rule the canary must count.
    /// </summary>
    /// <remarks>
    /// The case rule modularization creates, and the one the canary exists to notice:
    /// <c>RuleFiles</c> walks the mount with <c>RecurseSubdirectories = true</c>, so splitting
    /// <c>common/testing.md</c> into <c>common/testing/*.md</c> yields selected files three
    /// segments deep. A classifier that matches exactly two segments drops them before counting,
    /// so the day capacity finally appears the canary stays green and the record stays stale.
    /// </remarks>
    [Fact]
    public void TheTailCount_IncludesAMountedRuleAtAnyDepth()
    {
        WriteMount();
        Write(".agents/conventions/common/security.md", Filler("security", 1_000));
        Write(".agents/conventions/common/reliability/retries.md", Filler("retries", 1_000));

        var bundle = RuleFiles.Collect(_repo, 200_000, RuleOrder.ForBranch("feat/deep"));

        bundle.Files.Select(file => file.WithinMount).Should().Contain("common/reliability/retries.md",
            "the collector recurses, so the nested rule IS selected");
        TailOf(bundle).Should().Contain("common/reliability/retries.md",
            "and a rule outside the tier is tail however deep it sits");
    }

    /// <summary>
    /// The tail is everything the ORDER does not rank as tier — not what any other list names.
    /// </summary>
    /// <remarks>
    /// The canary collects with <see cref="RuleOrder.ForBranch"/>, whose tier is <c>RuleOrder</c>'s own table, and
    /// counting with another list (the plan stage had its own until v2 E3.S5 removed it) would make the canary lenient in
    /// the one direction that matters: a genuinely reachable tail rule is read as tier and never counted.
    /// </remarks>
    [Fact]
    public void TheTailCount_UsesTheOrdersOwnTier()
    {
        WriteMount();
        Write(".agents/conventions/common/security.md", Filler("security", 1_000));
        Write(".agents/conventions/common/development-workflow.md", Filler("workflow", 1_000));

        var bundle = RuleFiles.Collect(_repo, 200_000, RuleOrder.ForBranch("feat/tier"));

        TailOf(bundle).Should().Contain("common/development-workflow.md",
            "the branch order does not rank it as tier, so it is tail");
        TailOf(bundle).Should().NotContain("common/security.md", "which the order DOES rank as tier");
    }

    /// <summary>
    /// An oversized rule is SKIPPED and the walk goes on — so a smaller rule behind it is still shown.
    /// </summary>
    /// <remarks>
    /// <para>The property the canary's conclusion rests on and nothing was proving. It says
    /// <c>Collect</c> tries all 24 tail rules and omits them; if <c>Collect</c> ever stopped at the
    /// first file that does not fit instead of skipping it, the canary would still pass with zero tail
    /// rules and <see cref="GivenRoom_TheCollectorDoesReachPastTheTier"/> would still pass too, because
    /// its budget is large enough that nothing in it is ever oversized. A code round found that gap.</para>
    /// <para>It matters beyond the canary: after rule modularization an eligible small rule will sit
    /// behind a large one in the order, and stop-at-first would make it permanently unreachable while
    /// every test stayed green. <see cref="RuleOrder.Walk"/> is used so the order is the alphabet and
    /// the fixture reads as it runs.</para>
    /// </remarks>
    [Fact]
    public void AnOversizedRule_DoesNotStopTheWalk()
    {
        WriteMount();
        Write(".agents/conventions/common/security.md", Filler("security", 1_000));
        Write(".agents/conventions/common/aaa-oversized.md", Filler("aaa", 40_000));
        Write(".agents/conventions/common/zzz-small.md", Filler("zzz", 1_000));

        // Room for the tier rule and the small one, nowhere near room for the big one between them.
        var bundle = RuleFiles.Collect(_repo, 5_000, RuleOrder.Walk);

        bundle.Omitted.Should().Contain(".agents/conventions/common/aaa-oversized.md",
            "it does not fit, so it is omitted rather than truncated");
        TailOf(bundle).Should().Contain("common/zzz-small.md",
            "and the walk continues past it to a rule that does fit");
    }

    /// <summary>
    /// A missing mount is a developer's offline checkout — and in CI it is a broken job, not a skip.
    /// </summary>
    /// <remarks>
    /// A code round asked, twice and in two stages, whether this skip could hide the canary behind a
    /// green CI run. In this repository it cannot: <c>.github/workflows/ci.yml</c> initialises
    /// <c>.agents/conventions</c> before the test step, and the two steps between them —
    /// <c>npm ci --prefix .agents/conventions</c> and <c>rules.mjs check</c> — both fail outright on
    /// an empty mount, so the job dies before the suite starts. But that is the WORKFLOW's guarantee,
    /// not this test's, and a guarantee a test leans on silently is one a workflow edit can remove in
    /// silence. So the skip is scoped to a machine that is not CI; where <c>CI</c> is set, the same
    /// condition fails and names the step to run.
    /// </remarks>
    private static string RequireTheMount(string what)
    {
        const string Setup = "git submodule update --init --depth 1 .agents/conventions";

        if (MountedCorpus() is { } corpus)
        {
            return corpus;
        }

        if (Environment.GetEnvironmentVariable("CI") is { Length: > 0 } ci
            && !ci.Equals("false", StringComparison.OrdinalIgnoreCase))
        {
            Assert.Fail($"{what} needs the conventions mount and CI is the authoritative run: {Setup}");
        }

        Assert.Skip($"{what} needs the conventions mount, absent in this checkout: {Setup}");

        // Unreachable: both branches above throw. Assert.Fail and Assert.Skip are not annotated
        // as such, so the compiler still wants a value.
        return string.Empty;
    }

    /// <summary>A mount-relative rule name as this platform spells a path.</summary>
    private static string Native(string withinMount) =>
        withinMount.Replace('/', Path.DirectorySeparatorChar);

    /// <summary>The mounted conventions of THIS repository, or nothing when it is not populated.</summary>
    private static string? MountedCorpus()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var mount = Path.Combine(dir.FullName, ".agents", "conventions");
            if (Directory.Exists(Path.Combine(mount, "common")))
            {
                return mount;
            }
        }

        return null;
    }

}
