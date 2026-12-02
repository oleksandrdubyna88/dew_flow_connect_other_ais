using System.Text.Json.Serialization;

namespace CoaiMcp.Runners.Slots;

/// <summary>The ledger file as it is WRITTEN: the capacity kept from the first reading and one row for each live reservation (epoch 3 E5 section C). A file is never READ through this shape — <see cref="SlotLedger"/> reads it with a strict reader, key by key.</summary>
internal sealed record SlotLedgerFile(long CapacityMb, IReadOnlyList<SlotLedgerRow> Entries);

/// <summary>One reservation row: the slot name, the MiB, the holder (a job id) and the UTC time, as the text the strict reader accepts.</summary>
internal sealed record SlotLedgerRow(string Slot, long Mb, string Holder, string At);

/// <summary>The source-generated writer of <see cref="SlotLedgerFile"/>: this binary is Native-AOT, so there is no reflection to fall back on. Its own context, as the story's files say: nothing is added to a shared one.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(SlotLedgerFile))]
internal sealed partial class SlotJsonContext : JsonSerializerContext;
