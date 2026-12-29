using CoaiMcp.Core.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>Epoch 3 E1 s2 t3 (B10) — the strict YAML subset: what it reads, what type each plain scalar is, and the named refusal for everything else.</summary>
public sealed class AStrictYamlReaderTests
{
    private static YamlRead Read(string text) => new StrictYamlReader().Read(text);

    private static YamlMap Map(string text) => (YamlMap)((YamlRead.Parsed)Read(text)).Root;

    private static YamlRead.Refused Refused(string text) => Read(text).Should().BeOfType<YamlRead.Refused>().Subject;

    [Fact]
    public void AGeneratedTaskFile_IsRead_WithItsNestedMapsAndLists()
    {
        var map = Map("# coai v2 work contract\nid: t1-x\ntitle: \"A \\\"quoted\\\" title\"\nkind: code\ncomplexity: 5\ndependsOn: []\nparallel: false\nfiles:\n  - src/a.cs\n  - src/b\ndod:\n  - id: d1\n    item: \"one\"\n  - id: d2\n    item: two\n");

        map.Entries.Select(entry => entry.Key).Should().Equal("id", "title", "kind", "complexity", "dependsOn", "parallel", "files", "dod");
        ((YamlScalar)map.Find("title")!.Value).Text.Should().Be("A \"quoted\" title");
        ((YamlList)map.Find("dependsOn")!.Value).Items.Should().BeEmpty();
        ((YamlList)map.Find("files")!.Value).Items.Cast<YamlScalar>().Select(item => item.Text).Should().Equal("src/a.cs", "src/b");
        var dod = ((YamlList)map.Find("dod")!.Value).Items.Cast<YamlMap>().ToList();
        dod.Should().HaveCount(2);
        ((YamlScalar)dod[1].Find("item")!.Value).Text.Should().Be("two");
    }
}
