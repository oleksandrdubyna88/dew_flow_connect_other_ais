using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Work;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Security verify E5-S24 of epoch 3 E5 s4 (t5), the part that is E5's now: the answer of the notice write is kept (a notice that was not written is said in the step, not dropped), and the detail of the good_enough notice names the findings by severity — blocking first, then major — so
/// that the cut at 4,096 characters never takes a blocking finding at the end of a long list.
/// </summary>
public sealed partial class ADetachedRunResolvesItselfTests
{
}
