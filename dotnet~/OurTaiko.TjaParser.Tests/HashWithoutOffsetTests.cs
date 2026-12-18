using System.Text.RegularExpressions;
using OurTaiko;
using OurTaiko.Corpus;
using Xunit;

namespace OurTaiko.Tests;

// OFFSET moves a block against the audio and changes nothing else it plays. HashWithoutOffset is
// the block's hash were OFFSET 0, so it tells the two apart: the servers keep the scores of a
// block whose OFFSET alone changed, and move the recorded inputs by the difference.
public class HashWithoutOffsetTests
{
    static Dictionary<string, ChartBlockHash> Blocks(string text)
        => ChartHash.OfFile(text, SongInfo.Read(text), withoutOffset: true).ToDictionary(b => b.Course + "/" + b.Side);

    static Dictionary<string, string> WithoutOffset(string text) => Blocks(text).ToDictionary(b => b.Key, b => b.Value.HashWithoutOffset);

    [Theory]
    [InlineData("OFFSET:-1.5")]
    [InlineData("OFFSET:0.317")]
    [InlineData("OFFSET:-12.3456789")]
    [InlineData("OFFSET:2")]
    public void OffsetAloneChangesTheHashAndNotTheOneWithoutIt(string offset)
    {
        var before = Blocks(Tja.Sample);
        var after = Blocks(Tja.Sample.Replace("OFFSET:-1", offset));
        foreach (var (key, block) in before)
        {
            Assert.NotEqual(block.Hash, after[key].Hash);
            Assert.Equal(block.HashWithoutOffset, after[key].HashWithoutOffset);
            Assert.NotEqual(block.Chart.Offset, after[key].Chart.Offset);
        }
    }

    // Without OFFSET the two hashes are one, and a file's hash without OFFSET is that hash.
    [Fact]
    public void ItIsTheHashOfTheFileWithOffsetZero()
    {
        foreach (string zero in new[] { Tja.Sample.Replace("OFFSET:-1\n", ""), Tja.Sample.Replace("OFFSET:-1", "OFFSET:0") })
        {
            var blocks = Blocks(zero);
            Assert.All(blocks.Values, b => Assert.Equal(b.Hash, b.HashWithoutOffset));
            Assert.Equal(blocks.ToDictionary(b => b.Key, b => b.Value.Hash), WithoutOffset(Tja.Sample));
        }
    }

    [Theory]
    [InlineData("1020,", "1021,")]
    [InlineData("BPM:120", "BPM:121")]
    [InlineData("BALLOON:5", "BALLOON:6")]
    [InlineData("3040,", "#SCROLL 2\n3040,")]
    [InlineData("3040,", "#DELAY 0.5\n3040,")]
    public void WhatIsPlayedChangesIt(string from, string to)
    {
        var before = WithoutOffset(Tja.Sample);
        var after = WithoutOffset(Tja.Sample.Replace(from, to).Replace("OFFSET:-1", "OFFSET:-1.5"));
        Assert.NotEqual(before["Oni/single"], after["Oni/single"]);
    }

    // OFFSET can be written again for a later course: only the blocks it is in force for move.
    [Fact]
    public void AnOffsetOfOneCourseMovesOnlyItsBlocks()
    {
        var before = Blocks(Tja.Sample);
        var after = Blocks(Tja.Sample.Replace("COURSE:Edit", "COURSE:Edit\nOFFSET:-2"));
        Assert.Equal(before["Oni/single"].Hash, after["Oni/single"].Hash);
        Assert.NotEqual(before["Edit/single"].Hash, after["Edit/single"].Hash);
        Assert.Equal(before["Edit/single"].HashWithoutOffset, after["Edit/single"].HashWithoutOffset);
        Assert.Equal(-1, after["Oni/single"].Chart.Offset);
        Assert.Equal(-2, after["Edit/single"].Chart.Offset);
    }

    // Generated charts of every kind, each at four offsets: times at half a grid step (BPM 128's
    // sixteenths) round one way or the other with OFFSET, which is why the block is read again
    // at 0 rather than its times moved back.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GeneratedChartsKeepItAtAnyOffset(bool messy)
    {
        var offsetLine = new Regex(@"^OFFSET:.*$", RegexOptions.Multiline);
        for (int seed = 1; seed <= 40; seed++)
        {
            string text = ChartCorpus.Generate(seed, 24, messy);
            if (seed % 4 == 0) text = Regex.Replace(text, @"^BPM:.*$", "BPM:128", RegexOptions.Multiline);
            Assert.Single(offsetLine.Matches(text));
            var expected = WithoutOffset(offsetLine.Replace(text, "OFFSET:0"));
            foreach (string offset in new[] { "-1.234", "0.0005", "3.1415927", "-0.117187" })
            {
                var moved = Blocks(offsetLine.Replace(text, "OFFSET:" + offset));
                foreach (var (key, block) in moved)
                {
                    Assert.Equal(expected[key], block.HashWithoutOffset);
                    Assert.Equal(block.Ok, block.HashWithoutOffset != null);
                }
            }
        }
    }

    [Fact]
    public void ItIsLeftOutUnlessAskedFor()
    {
        Assert.All(ChartHash.OfFile(Tja.Sample), b => Assert.Null(b.HashWithoutOffset));
        var info = SongInfo.Read(Tja.Sample);
        Assert.Equal(WithoutOffset(Tja.Sample)["Edit/single"], ChartHash.WithoutOffset(Tja.Sample, info.Blocks[1]));
    }
}
