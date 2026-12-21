using Reader.Domain;

namespace Reader.Application;

public interface IBookStore
{
    BookRevision? Open(string workId, string editionId, int? revision = null);
    Stream? OpenAudio(BookRevision book);
    Bookmark ResolveBookmark(Bookmark bookmark);
}
