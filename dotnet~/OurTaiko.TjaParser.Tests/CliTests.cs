using System.Reflection;
using Xunit;

namespace OurTaiko.Tests;

// The tjaparser command as the servers run it: its exit codes.
// The console is the process's: tests that capture it run one after another.
[Collection("Console")]
public class CliTests
{
    // The command is self-contained, so it runs here through its entry point; only these tests
    // write to the console, and the tests of one class run one at a time.
    internal static (int Code, string Out, string Err) Run(string text, params string[] args)
    {
        string file = Path.GetTempFileName();
        var (stdout, stderr) = (Console.Out, Console.Error);
        try
        {
            File.WriteAllText(file, text);
            var output = new StringWriter();
            var error = new StringWriter();
            Console.SetOut(output);
            Console.SetError(error);
            var main = Assembly.Load("tjaparser").EntryPoint;
            int code = (int)main.Invoke(null, new object[] { args.Append(file).ToArray() });
            return (code, output.ToString(), error.ToString());
        }
        finally
        {
            Console.SetOut(stdout);
            Console.SetError(stderr);
            File.Delete(file);
        }
    }

    [Theory]
    [InlineData("hash")]
    [InlineData("inspect")]
    public void ARefusedFileIsExitFour(string command)
    {
        var (code, output, error) = Run("COURSE:Tower\n#START\n1,\n#END\n", command);
        Assert.Equal(4, code);
        Assert.Equal("", output);
        Assert.Contains("Unsupported COURSE 'Tower'", error);
    }

    // The servers read a chart's headers from inspect, the play backdrop it asks for among them.
    [Fact]
    public void InspectSaysTheScenePreset()
    {
        var (code, output, _) = Run("SCENEPRESET: MIKU \n" + Tja.Sample, "inspect");
        Assert.Equal(0, code);
        Assert.Contains("\"scenePreset\":\"MIKU\"", output);
        (code, output, _) = Run(Tja.Sample, "inspect");
        Assert.Equal(0, code);
        Assert.Contains("\"scenePreset\":\"\"", output);
    }

    // inspect gives the jacket and the background picture a chart names, as written.
    [Fact]
    public void InspectGivesTheJacketAndTheBackground()
    {
        var (code, output, _) = Run("PREIMAGE:jacket.png\nBGIMAGE:bg.jpg\n" + Tja.Sample, "inspect");
        Assert.Equal(0, code);
        Assert.Contains("\"preImage\":\"jacket.png\"", output);
        Assert.Contains("\"bgImage\":\"bg.jpg\"", output);
        (code, output, _) = Run(Tja.Sample, "inspect");
        Assert.Equal(0, code);
        Assert.Contains("\"preImage\":\"\"", output);
        Assert.Contains("\"bgImage\":\"\"", output);
    }

    // The servers learn from inspect which lyric files a chart names.
    [Fact]
    public void InspectListsTheLyricFiles()
    {
        var (code, output, _) = Run("LYRICS:a.lrc,b.ass\n" + Tja.Sample, "inspect");
        Assert.Equal(0, code);
        Assert.Contains("\"lyrics\":[\"a.lrc\",\"b.ass\"]", output);
        (code, output, _) = Run(Tja.Sample, "inspect");
        Assert.Equal(0, code);
        Assert.Contains("\"lyrics\":[]", output);
    }

    // The servers read both from inspect, block by block; a block that does not parse has neither.
    [Fact]
    public void InspectGivesEachBlocksOffsetAndHashWithoutIt()
    {
        string text = "BPM:120\nOFFSET:-1.2345\nCOURSE:Oni\n#START\n1110,\n#END\nCOURSE:Hard\n#START\n1H,\n#END\nCOURSE:Edit\nOFFSET:0\n#START\n1110,\n#END\n";
        var (code, output, _) = Run(text, "inspect");
        Assert.Equal(0, code);
        var blocks = System.Text.Json.Nodes.JsonNode.Parse(output)!["blocks"]!.AsArray();
        System.Text.Json.Nodes.JsonNode Block(string name) => blocks.Single(b => (string)b!["name"]! == name)!;
        Assert.Equal(-1.2345, (double)Block("Oni")["offset"]!);
        Assert.Matches("^v2:[0-9a-f]{64}$", (string)Block("Oni")["hashWithoutOffset"]!);
        Assert.NotEqual((string)Block("Oni")["hash"]!, (string)Block("Oni")["hashWithoutOffset"]!);
        Assert.Equal(0, (double)Block("Edit")["offset"]!);
        Assert.Equal((string)Block("Edit")["hash"]!, (string)Block("Edit")["hashWithoutOffset"]!);
        Assert.Equal((string)Block("Oni")["hashWithoutOffset"]!, (string)Block("Edit")["hashWithoutOffset"]!);
        Assert.Null(Block("Hard")["offset"]);
        Assert.Null(Block("Hard")["hashWithoutOffset"]);
    }

    // The servers score uploaded plays from each block's ShinuchiScoring; a block that does not
    // parse has none.
    [Fact]
    public void InspectGivesEachBlocksScoring()
    {
        var (code, output, _) = Run("BPM:120\nCOURSE:Oni\n#START\n1110,\n#END\nCOURSE:Hard\n#START\n1H,\n#END\n", "inspect");
        Assert.Equal(0, code);
        var blocks = System.Text.Json.Nodes.JsonNode.Parse(output)!["blocks"]!.AsArray();
        var oni = blocks.Single(b => (string)b!["name"]! == "Oni")!["scoring"]!;
        Assert.Equal(333340, (int)oni["goodPoints"]!);
        Assert.Equal(166670, (int)oni["okPoints"]!);
        Assert.Equal(100, (int)oni["longHitPoints"]!);
        Assert.Equal(1000020, (int)oni["kiwamiThreshold"]!);
        Assert.Null(blocks.Single(b => (string)b!["name"]! == "Hard")!["scoring"]);
    }

    [Fact]
    public void HashListsTheBlocks()
    {
        var (code, output, _) = Run(Tja.Sample, "hash");
        Assert.Equal(0, code);
        Assert.StartsWith("{\"version\":2,\"prefix\":\"v2:\",\"blocks\":[", output);
    }
}
