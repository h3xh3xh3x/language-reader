using System.Buffers.Binary;
using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Reader.Domain;

namespace Reader.Packages;

internal sealed class ReadpackArchive
{
    private const int MaxJsonBytes = 4 * 1024 * 1024;
    private const int MaxMediaBytes = 48 * 1024 * 1024;
    private const int MaxContentBytes = 64 * 1024 * 1024;
    internal const int MaxArchiveBytes = MaxContentBytes + 1024 * 1024;
    private const string ManifestPath = "manifest.json";
    private const string RightsPath = "rights.json";
    private const string BasePath = "variants/base/01.json";
    private const string PastPath = "variants/past/01.json";
    private const string AlignmentPath = "alignments.json";
    private const string LexiconPath = "lexicon.json";
    private const string PracticePath = "practice/01.json";
    private const string RemapsPath = "remaps.json";
    private const string AudioPath = "media/base.wav";
    private const string CuePath = "cues/base.json";
    private static readonly string[] RequiredPaths =
        [RightsPath, BasePath, PastPath, AlignmentPath, LexiconPath, PracticePath];
    private static readonly FrozenSet<string> AllowedPaths =
        RequiredPaths.Concat([ManifestPath, RemapsPath, AudioPath, CuePath]).ToFrozenSet(StringComparer.Ordinal);
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false,
        MaxDepth = 32
    };

    internal static (BookRevision Book, byte[]? Audio) Read(Stream source, bool includeAudio = false)
    {
        try
        {
            ValidateDirectoryBounds(source);
            using var archive = new ZipArchive(source, ZipArchiveMode.Read, leaveOpen: true);
            var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
            long contentBytes = 0;
            foreach (var entry in archive.Entries)
            {
                Require(AllowedPaths.Contains(entry.FullName), "Unsupported archive path.");
                var attributes = entry.ExternalAttributes;
                var unixType = (attributes >> 16) & 0xf000;
                Require(unixType is 0 or 0x8000 && (attributes & 0x410) == 0,
                    $"Archive entry is not a regular file: {entry.FullName}");
                Require(entries.TryAdd(entry.FullName, entry), $"Duplicate archive path: {entry.FullName}");
                Require(entry.Length <= (entry.FullName == AudioPath ? MaxMediaBytes : MaxJsonBytes),
                    $"Entry too large: {entry.FullName}");
                contentBytes += entry.Length;
                Require(contentBytes <= MaxContentBytes, "Package content size limit exceeded.");
            }
            Require(entries.ContainsKey(ManifestPath) && RequiredPaths.All(entries.ContainsKey), "Missing required entry.");
            var manifest = ReadJson<Manifest>(ReadEntry(entries[ManifestPath]));
            Require(manifest.SchemaVersion == "1.0", "Unsupported readpack schema.");
            Require(Regex.IsMatch(manifest.MinimumReader, @"\A(?:0+\.[0-9]+|0*1\.0+)\z",
                RegexOptions.NonBacktracking),
                "Unsupported minimum reader version.");
            RequireText(manifest.WorkId, manifest.EditionId, manifest.Title);
            Require(manifest.Language.Length >= 2 && manifest.Revision > 0, "Invalid language or revision.");

            var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            Require(manifest.Files.Count == entries.Count - 1, "Manifest resource count mismatch.");
            foreach (var entry in entries.Values.Where(entry => entry.FullName != ManifestPath))
            {
                var bytes = ReadEntry(entry);
                Require(manifest.Files.TryGetValue(entry.FullName, out var declared) && declared == Hash(bytes),
                    $"Hash mismatch: {entry.FullName}");
                files.Add(entry.FullName, bytes);
            }
            return ReadBook(manifest, files, includeAudio);
        }
        catch (JsonException error)
        {
            throw new InvalidDataException("Invalid package JSON.", error);
        }
    }

    private static void ValidateDirectoryBounds(Stream source)
    {
        // Bound the metadata that ZipArchive reads before individual entries can be checked.
        const int endRecordSize = 22;
        const int maxDirectorySize = 128 * 1024;
        Require(source.Length >= endRecordSize, "Truncated ZIP archive.");
        var tail = new byte[(int)Math.Min(source.Length, endRecordSize + ushort.MaxValue)];
        var tailStart = source.Length - tail.Length;
        source.Position = tailStart;
        source.ReadExactly(tail);
        for (var index = tail.Length - endRecordSize; index >= 0; index--)
        {
            var record = tail.AsSpan(index);
            if (!record[..4].SequenceEqual("PK\x05\x06"u8))
                continue;
            var diskEntries = BinaryPrimitives.ReadUInt16LittleEndian(record[8..]);
            var entries = BinaryPrimitives.ReadUInt16LittleEndian(record[10..]);
            var directorySize = BinaryPrimitives.ReadUInt32LittleEndian(record[12..]);
            var directoryOffset = BinaryPrimitives.ReadUInt32LittleEndian(record[16..]);
            Require(BinaryPrimitives.ReadUInt16LittleEndian(record[20..]) == record.Length - endRecordSize &&
                BinaryPrimitives.ReadUInt32LittleEndian(record[4..]) == 0 &&
                diskEntries == entries && entries <= AllowedPaths.Count && directorySize <= maxDirectorySize &&
                (long)directoryOffset + directorySize == tailStart + index, "Unsupported ZIP directory.");
            source.Position = 0;
            return;
        }
        throw new InvalidDataException("Missing ZIP directory.");
    }

    private static byte[] ReadEntry(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        var bytes = new byte[checked((int)entry.Length)];
        try
        {
            stream.ReadExactly(bytes);
        }
        catch (EndOfStreamException error)
        {
            throw new InvalidDataException($"Truncated entry: {entry.FullName}", error);
        }
        Require(stream.ReadByte() == -1, $"Entry exceeds declared length: {entry.FullName}");
        return bytes;
    }

    private static (BookRevision Book, byte[]? Audio) ReadBook(
        Manifest manifest, Dictionary<string, byte[]> files, bool includeAudio)
    {
        var rights = ReadJson<Rights>(files[RightsPath]);
        RequireText(rights.Provenance, rights.Terms, rights.Attribution, rights.Approval);
        var resources = rights.Resources.ToHashSet(StringComparer.Ordinal);
        Require(resources.Count == rights.Resources.Length &&
            resources.SetEquals(files.Keys.Where(path => path != RightsPath)), "Rights resources mismatch.");

        var lexicon = ReadJson<Dictionary<string, LexiconSense>>(files[LexiconPath]);
        foreach (var (id, sense) in lexicon)
        {
            Require(sense is not null, "Null lexicon sense.");
            RequireText(id, sense.Lemma, sense.Gloss);
        }
        var usedIds = new HashSet<string>(StringComparer.Ordinal);
        var baseSentences = ReadSentences(files[BasePath], usedIds, lexicon);
        var pastSentences = ReadSentences(files[PastPath], usedIds, lexicon);
        Require(baseSentences.Count is >= 3 and <= 5 && pastSentences.Count > 0, "Invalid variant sentence count.");
        var variants = new[] { new BookVariant("base", baseSentences), new BookVariant("past", pastSentences) }
            .ToFrozenDictionary(variant => variant.Id, StringComparer.Ordinal);
        var baseScenes = baseSentences.ToDictionary(sentence => sentence.Id, sentence => sentence.Scene);
        var pastScenes = pastSentences.ToDictionary(sentence => sentence.Id, sentence => sentence.Scene);
        var alignments = ReadJson<Alignment[]>(files[AlignmentPath]);
        Require(alignments.Length > 0, "Missing contrast alignment.");
        foreach (var link in alignments)
            Require(link is not null && baseScenes.GetValueOrDefault(link.Base) == link.Scene &&
                pastScenes.GetValueOrDefault(link.Past) == link.Scene, "Invalid contrast alignment.");

        var scenes = baseScenes.Values.Concat(pastScenes.Values).ToHashSet(StringComparer.Ordinal);
        var practiceIds = new HashSet<string>(StringComparer.Ordinal);
        var practice = ReadJson<PracticeData[]>(files[PracticePath]).Select(item =>
        {
            Require(item is not null, "Null practice item.");
            RequireText(item.Id, item.Scene, item.Prompt, item.Explanation);
            Require(practiceIds.Add(item.Id) && !scenes.Contains(item.Scene) && item.Accepted.Length > 0,
                "Invalid transfer item.");
            RequireText(item.Accepted);
            RequireText(item.Hints);
            foreach (var distractor in item.Distractors)
            {
                Require(distractor is not null, "Null practice distractor.");
                RequireText(distractor.Answer, distractor.Explanation);
            }
            return new PracticeItem(item.Id, item.Scene, item.Prompt, Array.AsReadOnly(item.Accepted), item.Explanation)
            {
                Hints = Array.AsReadOnly(item.Hints),
                Distractors = Array.AsReadOnly(item.Distractors),
            };
        }).ToArray();
        Require(practice.Length > 0, "Missing transfer item.");

        var remaps = files.TryGetValue(RemapsPath, out var remapBytes)
            ? ReadJson<Dictionary<string, string>>(remapBytes).ToFrozenDictionary(StringComparer.Ordinal)
            : FrozenDictionary<string, string>.Empty;
        foreach (var (from, to) in remaps)
        {
            RequireText(from, to);
            Require(!usedIds.Contains(from) && usedIds.Contains(to), "Invalid sentence remap.");
        }
        var hasAudio = files.TryGetValue(AudioPath, out var audio);
        Require(hasAudio == files.ContainsKey(CuePath), "Recording and cue files must be paired.");
        var track = audio is null ? null : ReadAudio(audio, files[CuePath], baseSentences);
        return (new BookRevision(manifest.WorkId, manifest.EditionId, manifest.Revision, manifest.Language, manifest.Title,
            variants, lexicon.ToFrozenDictionary(StringComparer.Ordinal), Array.AsReadOnly(alignments),
            Array.AsReadOnly(practice), track, remaps), includeAudio ? audio : null);
    }

    private static IReadOnlyList<Sentence> ReadSentences(byte[] bytes, HashSet<string> usedIds,
        Dictionary<string, LexiconSense> lexicon)
    {
        var sentences = ReadJson<SentenceData[]>(bytes).Select(sentence =>
        {
            Require(sentence is not null, "Null sentence.");
            RequireText(sentence.Id, sentence.Scene, sentence.Text);
            Require(usedIds.Add(sentence.Id) && sentence.Text.IsNormalized(), "Duplicate sentence ID or non-NFC text.");
            var length = sentence.Text.EnumerateRunes().Count();
            var tokenIds = new HashSet<string>(StringComparer.Ordinal);
            var end = 0;
            var tokens = sentence.Tokens.Select(token =>
            {
                Require(token is not null, "Null token.");
                RequireText(token.Id, token.Sense, token.Rel, token.Why);
                Require(tokenIds.Add(token.Id) && lexicon.ContainsKey(token.Sense), "Duplicate token ID or unknown sense.");
                Require(token.Range.Length == 2 && token.Range[0] >= end && token.Range[0] < token.Range[1] &&
                    token.Range[1] <= length, "Invalid token scalar range.");
                Require(token.Features.Values.All(value => value is not null), "Invalid token features.");
                end = token.Range[1];
                return new Token(token.Id, token.Range[0], end, token.Sense,
                    token.Features.ToFrozenDictionary(StringComparer.Ordinal), token.Head, token.Rel, token.Why);
            }).ToArray();
            foreach (var token in tokens)
                Require(token.Head is null || tokenIds.Contains(token.Head), "Dangling token head.");
            return new Sentence(sentence.Id, sentence.Scene, sentence.Text, Array.AsReadOnly(tokens));
        }).ToArray();
        return Array.AsReadOnly(sentences);
    }

    private static AudioTrack ReadAudio(byte[] audio, byte[] cueBytes, IReadOnlyList<Sentence> sentences)
    {
        var track = ReadJson<AudioData>(cueBytes);
        RequireText(track.Voice);
        Require(track.Track == AudioPath && track.Variant == "base" && track.DurationMs > 0 &&
            track.DurationMs == PcmWave.DurationMilliseconds(audio) && track.Cues.Length == sentences.Count,
            "Invalid audio track metadata.");
        var cues = new SentenceCue[track.Cues.Length];
        var end = 0;
        for (var index = 0; index < cues.Length; index++)
        {
            var cue = track.Cues[index];
            var sentence = sentences[index];
            Require(cue is not null && cue.Sentence == sentence.Id && cue.StartMs >= end &&
                cue.EndMs > cue.StartMs && cue.EndMs <= track.DurationMs &&
                cue.TextSha256 == Hash(Encoding.UTF8.GetBytes(sentence.Text)), "Invalid sentence cue.");
            cues[index] = new SentenceCue(cue.Sentence, cue.StartMs, cue.EndMs, cue.TextSha256);
            end = cue.EndMs;
        }
        return new AudioTrack(track.Track, track.Variant, track.Voice, track.DurationMs, Array.AsReadOnly(cues));
    }

    private static T ReadJson<T>(byte[] bytes) where T : class =>
        JsonSerializer.Deserialize<T>(bytes, JsonOptions) ?? throw new InvalidDataException("Null package JSON.");

    internal static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static void RequireText(params string[] values) =>
        Require(values.All(value => !string.IsNullOrWhiteSpace(value)), "Missing required text.");

    internal static void Require([DoesNotReturnIf(false)] bool condition, string message)
    {
        if (!condition)
            throw new InvalidDataException(message);
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record Manifest(string SchemaVersion, string MinimumReader, string WorkId, string EditionId,
        int Revision, string Language, string Title, Dictionary<string, string> Files);
    private sealed record Rights(string Provenance, string Terms, string Attribution, string Approval, string[] Resources);
    private sealed record SentenceData(string Id, string Scene, string Text, TokenData[] Tokens);
    private sealed record TokenData(string Id, int[] Range, string Sense, Dictionary<string, string> Features,
        string? Head, string Rel, string Why);
    private sealed record PracticeData(string Id, string Scene, string Prompt, string[] Accepted, string Explanation)
    {
        public string[] Hints { get; init; } = [];
        public AuthoredDistractor[] Distractors { get; init; } = [];
    }
    private sealed record AudioData(string Track, string Variant, string Voice, int DurationMs, CueData[] Cues);
    private sealed record CueData(string Sentence, int StartMs, int EndMs, string TextSha256);
}
