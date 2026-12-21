using System.Globalization;
using System.Text.Json;
using Reader.Application;
using Reader.Domain;
using static Reader.Packages.ReadpackArchive;

namespace Reader.Packages;

public sealed class ReadpackStore(string root) : IBookStore
{
    private readonly string _root = Path.GetFullPath(root);

    public BookRevision Install(Stream source)
    {
        Directory.CreateDirectory(_root);
        var stagingPath = Path.Combine(_root, Guid.NewGuid().ToString("N") + ".stage");
        var ownsStage = false;
        try
        {
            BookRevision book;
            using (var stage = new FileStream(stagingPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                ownsStage = true;
                var buffer = new byte[81920];
                int count;
                while ((count = source.Read(buffer)) != 0)
                {
                    Require(stage.Length + count <= MaxArchiveBytes, "Archive size limit exceeded.");
                    stage.Write(buffer, 0, count);
                }
                stage.Position = 0;
                book = Read(stage).Book;
                stage.Flush(flushToDisk: true);
            }

            var directory = EditionDirectory(book.WorkId, book.EditionId);
            Directory.CreateDirectory(directory);
            // Serialize the revision check and atomic commit across installers of the same edition.
            using var installLock = new FileStream(Path.Combine(directory, ".install.lock"),
                FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            var previous = Open(book.WorkId, book.EditionId);
            Require(previous is null || book.Revision > previous.Revision, "Revision must advance.");
            if (previous is not null && book.Revision - previous.Revision == 1)
            {
                Require(book.SentenceRemaps.Keys.All(id => HasSentence(previous, id)),
                    "Remap source is absent from the previous revision.");
            }
            File.Move(stagingPath, RevisionPath(directory, book.Revision));
            ownsStage = false;
            return book;
        }
        finally
        {
            if (ownsStage)
                File.Delete(stagingPath);
        }
    }

    public BookRevision? Open(string workId, string editionId, int? revision = null)
    {
        var directory = EditionDirectory(workId, editionId);
        var selectedRevision = revision ?? Revisions(directory).LastOrDefault();
        return selectedRevision > 0 ? OpenInstalled(workId, editionId, selectedRevision).Book : null;
    }

    public Stream? OpenAudio(BookRevision book)
    {
        var audio = OpenInstalled(book.WorkId, book.EditionId, book.Revision, includeAudio: true).Audio;
        return audio is null ? null : new MemoryStream(audio, writable: false);
    }

    public Bookmark ResolveBookmark(Bookmark bookmark)
    {
        var original = Open(bookmark.WorkId, bookmark.EditionId, bookmark.Revision);
        if (original is null || !HasSentence(original, bookmark.SentenceId))
            return bookmark;
        var current = bookmark;
        var directory = EditionDirectory(bookmark.WorkId, bookmark.EditionId);
        foreach (var revision in Revisions(directory).Where(revision => revision > bookmark.Revision))
        {
            var book = Open(bookmark.WorkId, bookmark.EditionId, revision)!;
            var sentence = book.SentenceRemaps.GetValueOrDefault(current.SentenceId, current.SentenceId);
            if (!HasSentence(book, sentence))
                return bookmark;
            current = current with { Revision = revision, SentenceId = sentence };
        }
        return current;
    }

    private (BookRevision? Book, byte[]? Audio) OpenInstalled(
        string workId, string editionId, int revision, bool includeAudio = false)
    {
        var path = RevisionPath(EditionDirectory(workId, editionId), revision);
        FileStream source;
        try
        {
            source = File.OpenRead(path);
        }
        catch (FileNotFoundException) { return default; }
        catch (DirectoryNotFoundException) { return default; }
        using (source)
        {
            Require(source.Length <= MaxArchiveBytes, "Installed archive size limit exceeded.");
            var result = Read(source, includeAudio);
            Require(result.Book.WorkId == workId && result.Book.EditionId == editionId &&
                result.Book.Revision == revision, "Installed archive identity mismatch.");
            return result;
        }
    }

    private string EditionDirectory(string workId, string editionId) =>
        Path.Combine(_root, Hash(JsonSerializer.SerializeToUtf8Bytes(new[] { workId, editionId })));

    private static string RevisionPath(string directory, int revision) =>
        Path.Combine(directory, revision.ToString(CultureInfo.InvariantCulture) + ".readpack");

    private static IEnumerable<int> Revisions(string directory) =>
        Directory.Exists(directory)
            ? Directory.EnumerateFiles(directory, "*.readpack")
                .Select(path => int.TryParse(Path.GetFileNameWithoutExtension(path), NumberStyles.None,
                    CultureInfo.InvariantCulture, out var revision) ? revision : 0)
                .Where(revision => revision > 0)
                .Order()
            : [];

    private static bool HasSentence(BookRevision book, string id) =>
        book.Variants.Values.Any(variant => variant.Sentences.Any(sentence => sentence.Id == id));
}
