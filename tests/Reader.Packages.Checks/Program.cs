using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Reader.Domain;
using Reader.Packages;

try
{
    RunChecks(FindRepository());
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine("Readpack checks failed.");
    Console.Error.WriteLine(error);
    return 1;
}

static string FindRepository()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        if (File.Exists(Path.Combine(directory.FullName, "compiler", "build_packs.py")))
            return directory.FullName;
    throw new DirectoryNotFoundException($"Could not locate compiler/build_packs.py above {AppContext.BaseDirectory}.");
}

static void RunChecks(string repository)
{
    const string basePath = "variants/base/01.json";
    var root = Path.Combine(Path.GetTempPath(), "reader-checks-" + Guid.NewGuid());
    Directory.CreateDirectory(root);
    try
    {
        foreach (var language in new[] { "uk", "la" })
        {
            var build = new ProcessStartInfo("python") {
                UseShellExecute = false,
                WorkingDirectory = repository,
            };
            foreach (var argument in new[] { "compiler/build_packs.py", $"compiler/samples/{language}.json",
                         Path.Combine(root, language + ".readpack") })
                build.ArgumentList.Add(argument);
            using var process = Process.Start(build)!;
            process.WaitForExit();
            Check(process.ExitCode == 0, $"Compiler exited with {process.ExitCode} for {language}");
        }

        var storage = Path.Combine(root, "installed");
        var store = new ReadpackStore(storage);
        var uk = InstallCompilerPack("uk");
        var la = InstallCompilerPack("la");
        Check(uk.Language == "uk" && la.Language == "la" && uk.EditionId == la.EditionId, "Compiler packs");
        Check(store.Open(uk.WorkId, uk.EditionId)?.Language == "uk", "Work-scoped editions");
        Check(uk.Variants["base"].Sentences.Count >= 3 && uk.Audio is null, "Silent variant");
        var sentenceId = uk.Variants["base"].Sentences[0].Id;
        var bookmark = new Bookmark(uk.WorkId, uk.EditionId, uk.Revision, sentenceId);

        Reject("escaping path", files => files["../escaped"] = [0]);
        Reject("absolute path", files => files["/outside"] = [0]);
        Reject("backslash", files => files[@"media\base.wav"] = [0]);
        Reject("case collision", files => files["RIGHTS.json"] = files["rights.json"]);
        Reject("duplicate name", _ => { }, (zip, _) => zip.CreateEntry("manifest.json"));
        Reject("symlink", _ => { }, (zip, _) => zip.Entries.Single(e => e.FullName == basePath)
            .ExternalAttributes = unchecked((int)0xa1ff0000));
        Reject("size limit", files => files[basePath] = new byte[4 * 1024 * 1024 + 1]);
        Reject("hash mismatch", files => JsonEdit(files, basePath, node => node[0]!["text"] = "Altered"),
            refresh: false);
        Reject("schema version", files => JsonEdit(files, "manifest.json", node => node["schemaVersion"] = "2.0"));
        Reject("minimum reader", files => JsonEdit(files, "manifest.json", node => node["minimumReader"] = "1.1"));
        Reject("dangling head", files => JsonEdit(files, basePath, node => node[0]!["tokens"]![0]!["head"] = "missing"));
        Reject("dangling sense", files => JsonEdit(files, basePath, node => node[0]!["tokens"]![0]!["sense"] = "missing"));
        Reject("null practice hints", files => JsonEdit(files, "practice/01.json", node => node[0]!["hints"] = null));
        Reject("blank practice hint", files => JsonEdit(files, "practice/01.json", node =>
            node[0]!["hints"] = new JsonArray(JsonValue.Create(" "))));
        Reject("null distractor", files => JsonEdit(files, "practice/01.json", node =>
            node[0]!["distractors"] = new JsonArray((JsonNode?)null)));
        Reject("blank distractor explanation", files => JsonEdit(files, "practice/01.json", node =>
            node[0]!["distractors"] = new JsonArray(new JsonObject { ["answer"] = "wrong", ["explanation"] = " " })));
        Reject("dangling alignment", files => JsonEdit(files, "alignments.json", node => node[0]!["base"] = "missing"));
        Reject("duplicate dictionary key", files => {
            var original = JsonNode.Parse(files["lexicon.json"])!.AsObject();
            var sense = original.First();
            var body = original.ToJsonString();
            var duplicate = new JsonObject { [sense.Key] = sense.Value!.DeepClone() }.ToJsonString();
            files["lexicon.json"] = Encoding.UTF8.GetBytes(body[..^1] + "," + duplicate[1..]);
        });
        Reject("invalid Unicode", files => files[basePath] =
            """[{"id":"s","scene":"x","text":"\ud800","tokens":[]}]"""u8.ToArray());
        Reject("dangling remap", files => AddRemaps(files, sentenceId, "missing"));
        Reject("unknown remap source", files => AddRemaps(files, "missing", sentenceId));
        Reject("bad cue ordering", files => { AddAudio(files); JsonEdit(files, "cues/base.json", node => node["cues"]![1]!["startMs"] = 0); });
        Reject("bad cue bounds", files => { AddAudio(files); JsonEdit(files, "cues/base.json", node => node["cues"]![0]!["endMs"] = 5000); });
        Reject("bad cue reference", files => { AddAudio(files); JsonEdit(files, "cues/base.json", node => node["cues"]![0]!["sentence"] = "missing"); });
        Reject("spoken text mismatch", files => {
            AddAudio(files);
            JsonEdit(files, basePath, node => node[0]!["text"] = "🦉" + node[0]!["text"]!.GetValue<string>());
        });
        Reject("truncated WAV", files => { AddAudio(files); files["media/base.wav"] = files["media/base.wav"][..^1]; });
        Reject("corrupt media hash", AddAudio, (zip, _) => {
            using var wav = zip.GetEntry("media/base.wav")!.Open();
            wav.Position = 44;
            wav.WriteByte(1);
        });

        using (var update = Change(files => {
            JsonEdit(files, basePath, node => {
                node[0]!["id"] = "corrected";
                node[2]!["id"] = "replacement-without-remap";
                node[0]!["text"] = "🦉" + node[0]!["text"]!.GetValue<string>();
                foreach (var token in node[0]!["tokens"]!.AsArray())
                {
                    token!["range"]![0] = token["range"]![0]!.GetValue<int>() + 1;
                    token["range"]![1] = token["range"]![1]!.GetValue<int>() + 1;
                }
            });
            JsonEdit(files, "alignments.json", node => {
                foreach (var item in node.AsArray())
                    if (item!["base"]!.GetValue<string>() == sentenceId)
                        item["base"] = "corrected";
            });
            AddRemaps(files, sentenceId, "corrected");
            AddAudio(files);
        }))
        {
            var corrected = store.Install(update);
            Check(corrected.Audio?.Cues[0].SentenceId == "corrected", "Typed audio");
            using var wav = store.OpenAudio(corrected);
            Check(wav is { Length: > 44 }, "Open installed audio");
            update.Position = 0;
            var freshStore = new ReadpackStore(Path.Combine(root, "fresh"));
            Check(freshStore.Install(update).Revision == corrected.Revision, "Fresh install with remaps");
        }

        using (var oldVersion = File.OpenRead(Path.Combine(root, "uk.readpack")))
        {
            try
            {
                store.Install(oldVersion);
                throw new Exception("Accepted older revision");
            }
            catch (InvalidDataException) { }
        }

        var reopened = new ReadpackStore(storage);
        Check(reopened.Open(uk.WorkId, uk.EditionId)?.Revision == uk.Revision + 1, "Activation across restart");
        Check(reopened.Open(uk.WorkId, uk.EditionId, uk.Revision)!.Variants["base"].Sentences[0].Id == sentenceId,
            "Prior revision remains readable");
        Check(reopened.ResolveBookmark(bookmark) == bookmark with { Revision = uk.Revision + 1, SentenceId = "corrected" },
            "Explicit bookmark remap");
        var stable = bookmark with { SentenceId = uk.Variants["base"].Sentences[1].Id };
        Check(reopened.ResolveBookmark(stable) == stable with { Revision = uk.Revision + 1 }, "Stable bookmark");
        var unresolved = bookmark with { SentenceId = uk.Variants["base"].Sentences[2].Id };
        Check(reopened.ResolveBookmark(unresolved) == unresolved, "Unresolved bookmark retained");
        using (var skipped = Change(files => AddRemaps(files, "unseen-predecessor-id", sentenceId),
            revision: uk.Revision + 3))
            Check(reopened.Install(skipped).Revision == uk.Revision + 3, "Skipped revision with remaps");
        Check(!Directory.EnumerateFiles(storage, "*.stage", SearchOption.AllDirectories).Any(), "Stage cleanup");
        Console.WriteLine("Compiler round trips, malformed packages, audio, activation, and bookmarks passed.");

        BookRevision InstallCompilerPack(string language)
        {
            using var source = File.OpenRead(Path.Combine(root, language + ".readpack"));
            return store.Install(source);
        }

        void Reject(string name, Action<Dictionary<string, byte[]>> edit,
            Action<ZipArchive, Dictionary<string, byte[]>>? alterZip = null, bool refresh = true)
        {
            using var package = Change(edit, alterZip, refresh);
            try
            {
                store.Install(package);
                throw new Exception("Accepted " + name);
            }
            catch (InvalidDataException) { }
            Check(store.Open(uk.WorkId, uk.EditionId)?.Revision == uk.Revision, "Prior edition after " + name);
        }

        MemoryStream Change(Action<Dictionary<string, byte[]>> edit,
            Action<ZipArchive, Dictionary<string, byte[]>>? alterZip = null, bool refresh = true, int? revision = null)
        {
            using var original = ZipFile.OpenRead(Path.Combine(root, "uk.readpack"));
            var files = original.Entries.ToDictionary(entry => entry.FullName, entry => {
                using var reader = entry.Open();
                using var memory = new MemoryStream();
                reader.CopyTo(memory);
                return memory.ToArray();
            });
            edit(files);
            JsonEdit(files, "manifest.json", node => {
                node["revision"] = revision ?? uk.Revision + 1;
                if (refresh)
                    node["files"] = new JsonObject(files.Where(f => f.Key != "manifest.json")
                        .Select(f => KeyValuePair.Create<string, JsonNode?>(f.Key, JsonValue.Create(Hash(f.Value)))));
            });
            var result = new MemoryStream();
            using (var zip = new ZipArchive(result, ZipArchiveMode.Update, leaveOpen: true))
            {
                foreach (var (name, bytes) in files)
                {
                    using var output = zip.CreateEntry(name).Open();
                    output.Write(bytes);
                }
                alterZip?.Invoke(zip, files);
            }
            result.Position = 0;
            return result;
        }
    }
    finally
    {
        Directory.Delete(root, recursive: true);
    }
}

static void Check(bool condition, string name)
{
    if (!condition) throw new Exception("Failed " + name);
}

static string Hash(byte[] value) => Convert.ToHexStringLower(SHA256.HashData(value));

static void JsonEdit(Dictionary<string, byte[]> files, string name, Action<JsonNode> edit)
{
    var node = JsonNode.Parse(files[name])!;
    edit(node);
    files[name] = Encoding.UTF8.GetBytes(node.ToJsonString());
}

static void AddRemaps(Dictionary<string, byte[]> files, string from, string to)
{
    files["remaps.json"] = Encoding.UTF8.GetBytes(new JsonObject { [from] = to }.ToJsonString());
    JsonEdit(files, "rights.json", node => node["resources"]!.AsArray().Add("remaps.json"));
}

static void AddAudio(Dictionary<string, byte[]> files)
{
    const int bytes = 8000 * 2 * 4;
    using var wav = new MemoryStream();
    using (var writer = new BinaryWriter(wav, Encoding.UTF8, leaveOpen: true))
    {
        writer.Write("RIFF"u8);
        writer.Write(36 + bytes);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(8000);
        writer.Write(16000);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(bytes);
        writer.Write(new byte[bytes]);
    }
    files["media/base.wav"] = wav.ToArray();
    var sentences = JsonNode.Parse(files["variants/base/01.json"])!.AsArray();
    var cues = new JsonArray();
    for (var i = 0; i < sentences.Count; i++)
        cues.Add(new JsonObject {
            ["sentence"] = sentences[i]!["id"]!.GetValue<string>(),
            ["startMs"] = i * 700, ["endMs"] = (i + 1) * 700,
            ["textSha256"] = Hash(Encoding.UTF8.GetBytes(sentences[i]!["text"]!.GetValue<string>())),
        });
    files["cues/base.json"] = Encoding.UTF8.GetBytes(new JsonObject {
        ["track"] = "media/base.wav", ["variant"] = "base", ["voice"] = "test",
        ["durationMs"] = 4000, ["cues"] = cues,
    }.ToJsonString());
    JsonEdit(files, "rights.json", node => {
        node["resources"]!.AsArray().Add("media/base.wav");
        node["resources"]!.AsArray().Add("cues/base.json");
    });
}
