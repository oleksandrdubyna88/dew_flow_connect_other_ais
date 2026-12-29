using FluentAssertions;
using CoaiMcp.Server;
using Xunit;

[assembly: AssemblyFixture(typeof(CoaiMcp.Tests.TempDirsAreSwept))]

namespace CoaiMcp.Tests;

/// <summary>
/// Since E5 S2-A this fixture sweeps NOTHING: at the start of the run it deletes a killed run's fake-CLI steering file, counts the old <c>coai-*</c> leftovers
/// once and says how many. The owner-aware sweep is <c>LeftoversSweepFixture</c> (E5 S2-B), registered beside it; this class stays the home of the count, the steering-file
/// delete and the product-sweep tests below.
/// </summary>
/// <remarks>
/// <para><b>Why nothing is swept.</b> The age-only <c>coai-*</c> sweep that stood here (measured 2026-09-05: 21,857 folders, 4,650 of them old <c>coai-panel-*</c>) deleted on
/// a name and an age, and a name and an age cannot say whose a folder is: another user's run, a live chat that wrote nothing for an hour. It was retired with its twin in the
/// extension's runner (<c>todo/PLAN_test_leftovers_E5_S2_spec.md</c>); <see cref="StartOfRun"/> counts, names only, and the one-off clean-up
/// (<c>scripts/old-coai-leftovers.mjs</c>) takes what a person picks. The product's own sweep (<c>PanelService.PruneOldScratchDirs</c>) is untouched and keeps
/// its own tests below.</para>
/// <para>In the serial <c>fakecli-env</c> collection: <c>TheProductSweeps_AtMostOncePerWindow</c> calls <c>PanelService.ForgetTheLastSweep</c>, which resets a static of
/// the PROCESS, and the next <c>BuildWork</c> anywhere then walks the real temp folder inside its round's deadline (C6 of
/// <c>todo/PLAN_the_suite_is_deterministic_and_leaves_no_temp.md</c>). It is also an assembly fixture; the attribute changes nothing about that.</para>
/// <para><b>It counts in the MACHINE's temp folder, <see cref="RunTemp.Real"/> — not the run's.</b> Since E2 every run makes everything inside its own
/// run folder — since E5 S3 <c>testsToDelete-&lt;owner&gt;-coai-run-&lt;id&gt;</c>, claimed first — with the three temp variables pointed at it (<see cref="RunTemp"/>), so <c>Path.GetTempPath()</c> is the
/// run's folder; the leftovers of EARLIER runs and of the product are in the real one. The run folder and its restore belong to
/// <see cref="RunTempFixture"/>, which has no test methods — never to this class.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class TempDirsAreSwept
{
    /// <summary>
    /// What the product makes under <c>coai-</c> at runtime — <c>shared/temp-sweep.json</c>, which the extension's runner reads too. The start-of-run count leaves
    /// these out, and the one-off clean-up refuses them; nothing selects by age any more.
    /// </summary>
    internal static readonly SweepRule Rule = SweepRule.Shared();

    /// <summary>
    /// The fake CLI's steering file a KILLED run left beside the binary is deleted at this run's start, once — never in the middle of it
    /// (this class is also a test class, and its constructor runs again for every Fact). The file is read by the first vendor-shaped
    /// launch of any later run of the same output folder, so a stale one would steer it (C1 of
    /// <c>todo/PLAN_the_suite_is_deterministic_and_leaves_no_temp.md</c>). A flag, not a <see cref="Lazy{T}"/>: a lazy value caches the exception
    /// of its factory, and an exception here would then fail every test that builds this class instead of one. The delete is best-effort and
    /// warns on stderr (<see cref="FakeCliSteering.DeleteALeftover"/>), so a leftover that cannot be removed does not stop the run.
    /// </summary>
    private static int _steeringLeftoverChecked;

    /// <summary>The old-leftover count runs ONCE per process, for the same reason: this class is also a test class and its constructor runs again for every Fact.</summary>
    private static int _leftoversCounted;

    public TempDirsAreSwept()
    {
        if (Interlocked.Exchange(ref _steeringLeftoverChecked, 1) == 0)
        {
            _ = FakeCliSteering.DeleteALeftover(Console.Error.WriteLine);
        }

        if (Interlocked.Exchange(ref _leftoversCounted, 1) == 0)
        {
            Console.Error.WriteLine(StartOfRun.Sentence(StartOfRun.Run(RunTemp.Real, Rule), RunTemp.Real));
        }
    }
}
