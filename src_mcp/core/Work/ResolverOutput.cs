using System.Text;
using System.Text.Json;

namespace CoaiMcp.Core.Work;

/// <summary>One decision of the resolver: a finding id, <c>accept</c> or <c>reject</c>, and the reason.</summary>
public sealed record ResolverDecision(string Id, string Decision, string Reason);

/// <summary>What reading the resolver's output gave: the decisions, or the ONE named fault that made it invalid.</summary>
public abstract record ResolverRead
{
    private ResolverRead()
    {
    }

    /// <summary>The output is valid: each finding id exactly once, in the order the resolver wrote them.</summary>
    public sealed record Valid(IReadOnlyList<ResolverDecision> Decisions) : ResolverRead;

    /// <summary>The output is not valid: <paramref name="Fault"/> is one of <see cref="ResolverFaults"/>, and <paramref name="Detail"/> says where.</summary>
    public sealed record Invalid(string Fault, string Detail) : ResolverRead;
}

/// <summary>The names of the faults of the resolver's output — one for each way it can be wrong.</summary>
public static class ResolverFaults
{
    public const string TooLarge = "too-large";
    public const string TextOutsideObject = "text-outside-object";
    public const string NotJson = "not-json";
    public const string NotAnObject = "not-an-object";
    public const string UnknownMember = "unknown-member";
    public const string DuplicateMember = "duplicate-member";
    public const string MissingDecisions = "missing-decisions";
    public const string DecisionsNotAList = "decisions-not-a-list";
    public const string ItemNotAnObject = "item-not-an-object";
    public const string MissingMember = "missing-member";
    public const string WrongType = "wrong-type";
    public const string BadDecision = "bad-decision";
    public const string AcceptNoReason = "accept-no-reason";
    public const string RejectNoReason = "reject-no-reason";
    public const string ReasonTooLong = "reason-too-long";
    public const string UnknownId = "unknown-id";
    public const string DuplicateId = "duplicate-id";
    public const string MissingId = "missing-id";

    /// <summary>Every name, in the order a reading meets them.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        TooLarge, TextOutsideObject, NotJson, NotAnObject, UnknownMember, DuplicateMember, MissingDecisions, DecisionsNotAList, ItemNotAnObject,
        MissingMember, WrongType, BadDecision, AcceptNoReason, RejectNoReason, ReasonTooLong, UnknownId, DuplicateId, MissingId,
    ];
}

/// <summary>The output of the resolver (epoch 3 E5 s4 t3; spec G): ONE JSON object <c>{"decisions": [{"id", "decision", "reason"}]}</c>, read strictly and purely.</summary>
/// <remarks>
/// <para><b>Valid is narrow.</b> Each finding id exactly once, no other id, no other member at any level (a member twice is a fault too), the decision <c>accept</c> or <c>reject</c> in those letters, and for each decision a reason that is not blank and has
/// <see cref="MaxReason"/> characters at most. No text before or after the object (a code fence is text), and at most <see cref="MaxBytes"/> bytes in all.</para>
/// <para><b>One named fault.</b> A reading that is not valid answers the first fault it meets, in the order of <see cref="ResolverFaults.All"/> for the object as a whole and in the order of the list for each decision, and says where. The text of a finding never enters
/// the reading: the rule is the output rule and the ids it is given, so a finding whose title is an instruction changes nothing here (X7).</para>
/// <para>Pure: text in, a value out. It reads no file, keeps no state and never throws for any text — also not for an escape that is half of a surrogate pair, which is the fault <see cref="ResolverFaults.NotJson"/>.</para>
/// </remarks>
public static class ResolverOutput
{
    /// <summary>The most bytes of an output; over it the output is not read at all.</summary>
    public static readonly int MaxBytes = 256 * 1024;

    /// <summary>The most characters of a reason.</summary>
    public static readonly int MaxReason = 2000;

    private const string Accept = "accept";
    private const string Reject = "reject";

    private static readonly string[] RootMembers = ["decisions"];
    private static readonly string[] ItemMembers = ["id", "decision", "reason"];

    /// <summary>
    /// Reads the RESULT of a finished resolver job — the envelope coai wrote from the valid decisions — as the run reads it: the top-level member <c>warnings</c>, which coai adds after the job ended (E4: <c>model-mismatch</c>, when another model family answered than the one asked for), is taken off first,
    /// because it is coai's own word and not the model's. The model's own output is still read by <see cref="Read"/> alone, so an unknown member there is still a fault. A result that is not an object, or has no such member, is read as it is.
    /// </summary>
    public static ResolverRead ReadResult(string resultJson, IReadOnlyList<string> findingIds)
    {
        ArgumentNullException.ThrowIfNull(resultJson);
        try
        {
            if (System.Text.Json.Nodes.JsonNode.Parse(resultJson) is System.Text.Json.Nodes.JsonObject envelope && envelope["warnings"] is System.Text.Json.Nodes.JsonArray)
            {
                envelope.Remove("warnings");

                return Read(envelope.ToJsonString(), findingIds);
            }
        }
        catch (Exception e) when (e is JsonException or ArgumentException)
        {
            // not JSON at all: Read says which fault it is
        }

        return Read(resultJson, findingIds);
    }

    public static ResolverRead Read(string text, IReadOnlyList<string> findingIds)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(findingIds);
        var bytes = Encoding.UTF8.GetBytes(text);
        if (bytes.Length > MaxBytes)
        {
            return Fault(ResolverFaults.TooLarge, $"the output has {bytes.Length} bytes; at most {MaxBytes} are read");
        }

        return ObjectBounds(bytes) switch
        {
            Bounds.Fault fault => new ResolverRead.Invalid(fault.Name, fault.Detail),
            Bounds.Object found => Decisions(bytes.AsMemory(found.Start, found.Length), findingIds),
            _ => Fault(ResolverFaults.NotJson, "the output could not be read"),
        };
    }

    // ---------- where the object is ----------

    private abstract record Bounds
    {
        private Bounds()
        {
        }

        public sealed record Object(int Start, int Length) : Bounds;

        public sealed record Fault(string Name, string Detail) : Bounds;
    }

    private static Bounds ObjectBounds(byte[] bytes)
    {
        var start = Array.FindIndex(bytes, b => !IsJsonSpace(b));
        if (start < 0)
        {
            return new Bounds.Fault(ResolverFaults.NotJson, "the output is empty");
        }

        if (bytes[start] != (byte)'{')
        {
            return BeforeTheObject(bytes);
        }

        var end = EndOfObject(bytes, start, out var problem);
        if (end < 0)
        {
            return new Bounds.Fault(ResolverFaults.NotJson, problem);
        }

        return Array.FindIndex(bytes, end, b => !IsJsonSpace(b)) >= 0
            ? new Bounds.Fault(ResolverFaults.TextOutsideObject, "there is text after the object: answer with the JSON object alone")
            : new Bounds.Object(start, end - start);
    }

    /// <summary>The output does not begin with an object: it is text before one, another JSON value, or no JSON at all.</summary>
    private static Bounds BeforeTheObject(byte[] bytes)
    {
        try
        {
            using var document = JsonDocument.Parse(bytes);

            return new Bounds.Fault(ResolverFaults.NotAnObject, $"the output is a JSON {document.RootElement.ValueKind.ToString().ToLowerInvariant()}, not an object");
        }
        catch (JsonException)
        {
            return Array.IndexOf(bytes, (byte)'{') >= 0
                ? new Bounds.Fault(ResolverFaults.TextOutsideObject, "there is text before the object: answer with the JSON object alone")
                : new Bounds.Fault(ResolverFaults.NotJson, "the output is not JSON");
        }
    }

    /// <summary>The index after the object that begins at <paramref name="start"/>, or -1 with the reason when the text from there is not one whole object.</summary>
    private static int EndOfObject(byte[] bytes, int start, out string problem)
    {
        problem = string.Empty;
        var reader = new Utf8JsonReader(bytes.AsSpan(start), new JsonReaderOptions { CommentHandling = JsonCommentHandling.Disallow, AllowTrailingCommas = false, MaxDepth = 16 });
        var depth = 0;
        try
        {
            while (reader.Read())
            {
                depth += reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray ? 1 : reader.TokenType is JsonTokenType.EndObject or JsonTokenType.EndArray ? -1 : 0;
                if (depth == 0)
                {
                    return start + (int)reader.BytesConsumed;
                }
            }
        }
        catch (JsonException e)
        {
            problem = $"the object is not JSON: {Printable(e.Message)}";

            return -1;
        }

        problem = "the object is not complete";

        return -1;
    }

    private static bool IsJsonSpace(byte b) => b is (byte)' ' or (byte)'\t' or (byte)'\n' or (byte)'\r';

    // ---------- what is in it ----------

    private static ResolverRead Decisions(ReadOnlyMemory<byte> json, IReadOnlyList<string> findingIds)
    {
        try
        {
            return DecisionsOf(json, findingIds);
        }
        catch (Exception e) when (e is InvalidOperationException or JsonException or ArgumentException)
        {
            // A \uXXXX escape that is half of a surrogate pair parses, and then GetString and the name of a member throw InvalidOperationException (E5-S27): it is a fault, never an exception.
            return Fault(ResolverFaults.NotJson, "the output holds text that is not valid UTF-16 (half of a surrogate pair)");
        }
    }

    private static ResolverRead DecisionsOf(ReadOnlyMemory<byte> json, IReadOnlyList<string> findingIds)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (Members(root, RootMembers, string.Empty) is { } rootFault)
        {
            return rootFault;
        }

        if (!root.TryGetProperty("decisions", out var list))
        {
            return Fault(ResolverFaults.MissingDecisions, "the member decisions is missing");
        }

        if (list.ValueKind != JsonValueKind.Array)
        {
            return Fault(ResolverFaults.DecisionsNotAList, "the member decisions is not a list");
        }

        var decisions = new List<ResolverDecision>();
        foreach (var (item, at) in list.EnumerateArray().Select((item, index) => (item, $"decisions[{index}]")))
        {
            switch (Decision(item, at))
            {
                case ResolverRead.Invalid invalid:
                    return invalid;
                case ResolverRead.Valid { Decisions: [var one] }:
                    decisions.Add(one);
                    break;
            }
        }

        return (ResolverRead?)Ids(decisions, findingIds) ?? new ResolverRead.Valid(decisions);
    }

    private static ResolverRead Decision(JsonElement item, string at)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            return Fault(ResolverFaults.ItemNotAnObject, $"{at} is not an object with the members id, decision and reason");
        }

        if (Members(item, ItemMembers, at) is { } memberFault)
        {
            return memberFault;
        }

        if (Text(item, "id", at, out var id) is { } idFault)
        {
            return idFault;
        }

        if (Text(item, "decision", at, out var decision) is { } decisionFault)
        {
            return decisionFault;
        }

        if (decision is not (Accept or Reject))
        {
            return Fault(ResolverFaults.BadDecision, $"{at}.decision is '{Printable(decision)}': it is accept or reject, in those letters");
        }

        var reason = item.TryGetProperty("reason", out var given) && given.ValueKind == JsonValueKind.String ? given.GetString() ?? string.Empty : string.Empty;
        if (item.TryGetProperty("reason", out var other) && other.ValueKind != JsonValueKind.String)
        {
            return Fault(ResolverFaults.WrongType, $"{at}.reason is not a string");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return Fault(decision == Accept ? ResolverFaults.AcceptNoReason : ResolverFaults.RejectNoReason, $"{at} ({Printable(id)}) is {decision}ed with no reason: every decision has a reason that is not empty");
        }

        return reason.Length > MaxReason
            ? Fault(ResolverFaults.ReasonTooLong, $"{at}.reason has {reason.Length} characters; at most {MaxReason} are allowed")
            : new ResolverRead.Valid([new ResolverDecision(id, decision, reason)]);
    }

    /// <summary>The members of an object are the allowed ones, each once; the fault otherwise.</summary>
    private static ResolverRead.Invalid? Members(JsonElement map, string[] allowed, string at)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in map.EnumerateObject())
        {
            var where = at.Length == 0 ? property.Name : $"{at}.{property.Name}";
            if (!allowed.Contains(property.Name, StringComparer.Ordinal))
            {
                return Fault(ResolverFaults.UnknownMember, $"{Printable(where)} is not a member of the output: the members are {string.Join(", ", allowed)}");
            }

            if (!seen.Add(property.Name))
            {
                return Fault(ResolverFaults.DuplicateMember, $"{Printable(where)} is written twice");
            }
        }

        return null;
    }

    /// <summary>A member that must be there and be a string: the value, or the fault.</summary>
    private static ResolverRead.Invalid? Text(JsonElement map, string name, string at, out string value)
    {
        value = string.Empty;
        if (!map.TryGetProperty(name, out var member))
        {
            return Fault(ResolverFaults.MissingMember, $"{at}.{name} is missing");
        }

        if (member.ValueKind != JsonValueKind.String)
        {
            return Fault(ResolverFaults.WrongType, $"{at}.{name} is not a string");
        }

        value = member.GetString() ?? string.Empty;

        return null;
    }

    /// <summary>Each finding id once: an id that is not one of the findings, an id twice, an id that is missing — in that order.</summary>
    private static ResolverRead.Invalid? Ids(List<ResolverDecision> decisions, IReadOnlyList<string> findingIds)
    {
        var known = new HashSet<string>(findingIds, StringComparer.Ordinal);
        if (decisions.FirstOrDefault(d => !known.Contains(d.Id)) is { } stranger)
        {
            return Fault(ResolverFaults.UnknownId, $"the id '{Printable(stranger.Id)}' is not one of the findings");
        }

        if (decisions.GroupBy(d => d.Id, StringComparer.Ordinal).FirstOrDefault(group => group.Count() > 1) is { } twice)
        {
            return Fault(ResolverFaults.DuplicateId, $"the id '{twice.Key}' is decided {twice.Count()} times: each finding is decided once");
        }

        var decided = decisions.Select(d => d.Id).ToHashSet(StringComparer.Ordinal);

        return findingIds.FirstOrDefault(id => !decided.Contains(id)) is { } missing
            ? Fault(ResolverFaults.MissingId, $"the finding '{missing}' has no decision: every finding is decided")
            : null;
    }

    private static ResolverRead.Invalid Fault(string name, string detail) => new(name, detail);

    /// <summary>A word of the output as a sentence may quote it: control characters shown as <c>?</c>, and cut when long.</summary>
    private static string Printable(string text)
    {
        var shown = new string([.. text.Select(c => c < ' ' ? '?' : c)]);

        return shown.Length <= 60 ? shown : shown[..60] + "…";
    }
}
