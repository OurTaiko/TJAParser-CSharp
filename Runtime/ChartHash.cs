using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace OurTaiko
{
    // One block of a TJA file with its content hash. Course and Side key the block the way
    // SongInfo lists it and the servers register it (Easy/Normal/Hard/Oni/Edit; single/p1/p2).
    // A block TjaParser cannot read has no Hash and carries the parser's message in Error.
    public sealed class ChartBlockHash
    {
        public Difficulty Difficulty;
        public string Course, Side;
        public int Level;
        public bool IsBranching;
        public string Hash, Error;
        // The hash the block would have were its OFFSET 0 (ChartHash.OfFile with withoutOffset;
        // null when not asked for, or when the block could not be read). Chart.Offset is the OFFSET.
        public string HashWithoutOffset;
        // The block as TjaParser read it (null when it could not), for callers that read more
        // from it than the hash.
        public TaikoChart Chart;
        // TjaParser's warnings for the block (OpenTaiko tolerances it applied).
        public readonly List<string> Warnings = new List<string>();
        public bool Ok => Hash != null;
    }

    // The content hash of a chart block: "v2:" + SHA-256 (hex) of ChartCanonical.Write over the
    // chart TjaParser produces. Two files whose block plays the same get the same hash, whatever
    // their titles, comments or spelling; the servers use it to tell whether scores, dan courses
    // and local records still belong to the current chart (OurTaikoLogs/TJAParser).
    public static class ChartHash
    {
        public const int Version = ChartCanonical.Version;
        public static readonly string Prefix = "v" + Version + ":";

        public static string Of(TaikoChart chart) => OfCanonical(ChartCanonical.Write(chart));

        // SHA-256 of the text's UTF-8 bytes, encoded a buffer at a time rather than all at once.
        public static string OfCanonical(string canonical)
        {
            byte[] sum;
            using (var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                var encoder = Encoding.UTF8.GetEncoder();
                var buffer = new byte[8192];
                var chars = canonical.AsSpan();
                bool completed = false;
                while (!completed)
                {
                    encoder.Convert(chars, buffer, true, out int used, out int written, out completed);
                    sha.AppendData(buffer, 0, written);
                    chars = chars.Slice(used);
                }
                sum = sha.GetHashAndReset();
            }
            var hex = new char[Prefix.Length + sum.Length * 2];
            Prefix.CopyTo(0, hex, 0, Prefix.Length);
            for (int i = 0; i < sum.Length; i++)
            {
                hex[Prefix.Length + 2 * i] = HexDigits[sum[i] >> 4];
                hex[Prefix.Length + 2 * i + 1] = HexDigits[sum[i] & 15];
            }
            return new string(hex);
        }

        const string HexDigits = "0123456789abcdef";

        // Every block the game can list (SongInfo.Blocks: every #START, in file order; a file with
        // a difficulty and side written twice is refused), each parsed as the game plays it.
        // The file's lines are read once, for SongInfo and every block.
        public static List<ChartBlockHash> OfFile(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) throw new FormatException("The TJA chart is empty.");
            var lines = TjaLines.Read(text).ToList();
            return OfFile(text, lines, SongInfo.Read(lines, null));
        }

        public static List<ChartBlockHash> OfFile(string text, SongInfo info) => OfFile(text, TjaLines.Read(text ?? "").ToList(), info);

        // The same, each block also with the hash it would have were its OFFSET 0
        // (HashWithoutOffset). OFFSET moves every time of a block by the same amount and changes
        // nothing else, so two files whose block has the same HashWithoutOffset play that block
        // alike, Chart.Offset apart against the audio: what was played on one can be moved onto the
        // other (the servers move a play's recorded inputs so, instead of retiring its score).
        // A block without OFFSET, or with OFFSET 0, has the two hashes equal. Each block is read
        // twice, since a time is rounded to the grid after OFFSET is taken off it: moving the
        // rounded times back would not always give what the other file reads.
        public static List<ChartBlockHash> OfFile(string text, SongInfo info, bool withoutOffset)
            => OfFile(text, TjaLines.Read(text ?? "").ToList(), info, withoutOffset);

        static List<ChartBlockHash> OfFile(string text, List<TjaLine> lines, SongInfo info, bool withoutOffset = false)
        {
            var result = new List<ChartBlockHash>(info.Blocks.Count);
            foreach (var block in info.Blocks)
            {
                var entry = OfBlock(text, lines, block);
                if (withoutOffset && entry.Ok) entry.HashWithoutOffset = WithoutOffset(text, lines, block);
                result.Add(entry);
            }
            return result;
        }

        // The hash one listed block would have were its OFFSET 0; the block must be one Parse reads.
        public static string WithoutOffset(string text, TjaBlock block) => WithoutOffset(text, TjaLines.Read(text ?? "").ToList(), block);

        static string WithoutOffset(string text, List<TjaLine> lines, TjaBlock block)
            => Of(TjaParser.ParseWithoutOffset(text, lines, block.Course, block.Side));

        // One listed block, parsed as the game plays it.
        public static ChartBlockHash OfBlock(string text, TjaBlock block) => OfBlock(text, null, block);

        static ChartBlockHash OfBlock(string text, List<TjaLine> lines, TjaBlock block)
        {
            var entry = new ChartBlockHash
            {
                Difficulty = block.Difficulty, Course = SongInfo.CourseName(block.Difficulty), Side = block.Side,
                Level = block.Level, IsBranching = block.IsBranching,
            };
            try
            {
                var chart = lines == null ? TjaParser.Parse(text, block.Course, block.Side)
                    : TjaParser.Parse(text, lines, block.Course, block.Side);
                entry.Hash = Of(chart);
                entry.Chart = chart;
                entry.Warnings.AddRange(chart.Warnings);
            }
            catch (Exception e) { entry.Error = e.Message; }
            return entry;
        }
    }
}
