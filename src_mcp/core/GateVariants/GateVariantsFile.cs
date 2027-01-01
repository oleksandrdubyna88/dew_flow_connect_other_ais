namespace CoaiMcp.Core.GateVariants;

/// <summary>Which gate a variants file is for.</summary>
public enum GateKind
{
    /// <summary>The plan changes what a person sees or does: screens, mockups.</summary>
    Design,

    /// <summary>The plan changes the architecture: diagrams.</summary>
    Architecture,
}

/// <summary>One screen of a design mockup, already rebuilt through the allow-list.</summary>
/// <param name="Name">The screen's name, which <c>data-goto</c> refers to.</param>
/// <param name="Html">The rebuilt markup — never the text the agent wrote.</param>
/// <param name="Css">The screen's CSS, which passed <see cref="CssCheck"/>.</param>
public sealed record GateScreen(string Name, string Html, string Css);

/// <summary>Today or one variant: its card text and its picture (screens for design, one diagram for architecture).</summary>
/// <param name="Id"><c>today</c>, <c>v1</c>, <c>v2</c> or <c>v3</c>.</param>
/// <param name="Name">"Today" or the variant's name.</param>
/// <param name="Summary">One or two plain sentences (empty for Today).</param>
/// <param name="Good">What is better about it (empty for Today).</param>
/// <param name="Bad">What is worse about it (empty for Today).</param>
/// <param name="Effort"><c>small</c>, <c>medium</c> or <c>large</c> (empty for Today).</param>
/// <param name="Risk"><c>low</c>, <c>medium</c> or <c>high</c> (empty for Today).</param>
/// <param name="Screens">Design: the rebuilt screens; architecture: empty.</param>
/// <param name="Diagram">Architecture: the rebuilt SVG; design: empty.</param>
public sealed record GateView(
    string Id,
    string Name,
    string Summary,
    IReadOnlyList<string> Good,
    IReadOnlyList<string> Bad,
    string Effort,
    string Risk,
    IReadOnlyList<GateScreen> Screens,
    string Diagram);

/// <summary>How the variants compare, in plain words.</summary>
public sealed record GateComparison(string Difference, string Better, string Worse, string TradeOffs, string Why);

/// <summary>A checked variants file: everything the page builder may use, and nothing it may not.</summary>
/// <param name="Gate">The gate it is for.</param>
/// <param name="Title">The page title.</param>
/// <param name="Problem">What is wrong or missing today, and whom it troubles: why there is a choice at all.</param>
/// <param name="WhatChanges">What changes, in plain words.</param>
/// <param name="How">How it changes.</param>
/// <param name="Affects">What it affects.</param>
/// <param name="Today">Today, or null for a new page or a new system.</param>
/// <param name="Variants">Two or three variants, <c>v1</c> first.</param>
/// <param name="Comparison">The comparison.</param>
/// <param name="Recommended">The recommended variant's id.</param>
/// <param name="RecommendedWhy">Why it is recommended.</param>
/// <param name="Dropped">How many elements and attributes the allow-list left out, over the whole file.</param>
/// <param name="DroppedNames">Their distinct names (at most 10).</param>
public sealed record GateVariantsFile(
    GateKind Gate,
    string Title,
    string Problem,
    string WhatChanges,
    string How,
    string Affects,
    GateView? Today,
    IReadOnlyList<GateView> Variants,
    GateComparison Comparison,
    string Recommended,
    string RecommendedWhy,
    int Dropped,
    IReadOnlyList<string> DroppedNames);

/// <summary>The result of reading a variants file: the file when it is usable, else the errors; warnings in both cases.</summary>
/// <param name="File">The checked file, or null when <paramref name="Errors"/> is not empty.</param>
/// <param name="Errors">At most <see cref="GateVariantsReader.MaxErrors"/> reasons for the refusal, each naming where.</param>
/// <param name="Warnings">Things worth fixing that never refuse the file.</param>
public sealed record GateVariantsCheck(GateVariantsFile? File, IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings);
