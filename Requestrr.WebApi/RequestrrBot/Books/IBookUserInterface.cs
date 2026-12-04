using System.Collections.Generic;
using System.Threading.Tasks;

namespace Requestrr.WebApi.RequestrrBot.Books
{
    public interface IBookUserInterface
    {
        Task ShowBookSelectionAsync(BookRequest request, IReadOnlyList<Book> books, string searchTerm);
        Task WarnNoBookFoundAsync(string searchTerm);
        Task WarnBookSearchFailedAsync(string searchTerm, string reason);
        Task ShowBookFormatSelectionAsync(BookRequest request, Book book);
        Task DisplayBookDetailsAsync(BookRequest request, Book book, IReadOnlyList<BookFormat> formats);
        Task DisplayBookRequestResultsAsync(Book book, IReadOnlyList<BookFormatRequestResult> results);
        Task WarnBookAlreadyInLibraryAsync(Book book, BookFormat format);
        Task WarnBookFormatUnavailableAsync(Book book, BookFormat inLibraryFormat, BookFormat missingFormat);
    }
}
