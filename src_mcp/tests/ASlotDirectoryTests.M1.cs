using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Slots;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>The security verify of t3 (E5-M1): see the notes of each test.</summary>
public sealed partial class ASlotDirectoryTests
{
    /// <summary>E5-M1: a text .NET cannot decode (a lone surrogate escape, bytes that are not UTF-8) in each place the reader reads a text.</summary>
    public static TheoryData<string, string, string> Undecodable
    {
        get
        {
            var places = new (string Place, string Template)[]
            {
                ("the first key", "{\"@@\":0}"),
                ("a root key", "{\"capacityMb\":0,\"entries\":[],\"@@\":1}"),
                ("an entry key", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":1,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00.000Z\",\"@@\":1}")),
                ("the slot", Valid(entry: "{\"slot\":\"@@\",\"mb\":1,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00.000Z\"}")),
                ("the holder", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":1,\"holder\":\"@@\",\"at\":\"2026-11-30T12:00:00.000Z\"}")),
                ("the time", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":1,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"@@\"}")),
            };
            var data = new TheoryData<string, string, string>();
            foreach (var (place, template) in places)
            {
                foreach (var kind in new[] { "high", "low", "ff" })
                {
                    data.Add(place, template, kind);
                }
            }

            return data;
        }
    }

    private static byte[] Planted(string template, string kind)
    {
        var at = template.IndexOf("@@", StringComparison.Ordinal);
        byte[] middle = kind switch
        {
            "high" => "\\ud800"u8.ToArray(),
            "low" => "\\udc00"u8.ToArray(),
            _ => [0xFF],
        };

        return [.. System.Text.Encoding.UTF8.GetBytes(template[..at]), .. middle, .. System.Text.Encoding.UTF8.GetBytes(template[(at + 2)..])];
    }

}
