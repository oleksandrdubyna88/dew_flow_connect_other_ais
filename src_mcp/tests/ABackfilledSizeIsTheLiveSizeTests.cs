using System.Text.Json;
using CoaiMcp.Core.Context;
using CoaiMcp.Runners.Context;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E7.S2, the size half — a stored code round's size is reconstructed from its RECORDED base and head, through the live assembly, and is the size
/// the live round recorded; never re-based on a merge-base taken today. Driven over a REAL <see cref="PanelService"/>, real git and FakeCli: two
/// code rounds are recorded live, their sizes stripped, and rebuilt by <see cref="StoredSizer"/>.
/// </summary>
[Collection("fakecli-env")]
public sealed class ABackfilledSizeIsTheLiveSizeTests : LiveSizedGateBase
{
}
