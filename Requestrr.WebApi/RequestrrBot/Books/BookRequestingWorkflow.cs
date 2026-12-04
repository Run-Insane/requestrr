using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Requestrr.WebApi.RequestrrBot.Books
{
    public class BookRequestingWorkflow
    {
        private readonly int _categoryId;
        private readonly BookUserRequester _user;
        private readonly IBookSearcher _bookSearcher;
        private readonly IBookRequester _requester;
        private readonly IBookUserInterface _userInterface;

        public BookRequestingWorkflow(
            BookUserRequester user,
            int categoryId,
            IBookSearcher searcher,
            IBookRequester requester,
            IBookUserInterface userInterface
        )
        {
            _categoryId = categoryId;
            _user = user;
            _bookSearcher = searcher;
            _requester = requester;
            _userInterface = userInterface;
        }


        public async Task SearchBooksAsync(string searchTerm, string provider = null)
        {
            searchTerm = searchTerm.Replace(".", " ");
            IReadOnlyList<Book> books;

            try
            {
                books = await _bookSearcher.SearchBooksAsync(new BookRequest(_user, _categoryId), searchTerm, provider);
            }
            catch (Exception ex)
            {
                await _userInterface.WarnBookSearchFailedAsync(searchTerm, ex.Message);
                return;
            }

            if (!books.Any())
            {
                await _userInterface.WarnNoBookFoundAsync(searchTerm);
                return;
            }

            if (books.Count > 1)
            {
                await _userInterface.ShowBookSelectionAsync(new BookRequest(_user, _categoryId), books, searchTerm);
                return;
            }

            await HandleBookSelectionAsync(books.Single().ForeignBookId);
        }


        public async Task HandleBookSelectionAsync(string foreignBookId)
        {
            Book book = await _bookSearcher.SearchBookByIdAsync(new BookRequest(_user, _categoryId), foreignBookId);

            if (book == null)
            {
                await _userInterface.WarnNoBookFoundAsync(foreignBookId);
                return;
            }

            var requestable = book.AvailableFormats.Where(f => !book.InLibrary(f)).ToList();

            if (requestable.Count == 0)
            {
                // Every format Chaptarr has is downloaded; say so if the other format simply does not exist.
                var missing = Enum.GetValues<BookFormat>().Where(f => !book.AvailableFormats.Contains(f)).ToList();

                if (missing.Any())
                    await _userInterface.WarnBookFormatUnavailableAsync(book, book.AvailableFormats.First(), missing.First());
                else
                    await _userInterface.WarnBookAlreadyInLibraryAsync(book, book.AvailableFormats.FirstOrDefault());

                return;
            }

            if (requestable.Count == 1)
            {
                await _userInterface.DisplayBookDetailsAsync(new BookRequest(_user, _categoryId), book, requestable);
                return;
            }

            await _userInterface.ShowBookFormatSelectionAsync(new BookRequest(_user, _categoryId), book);
        }


        public async Task HandleBookFormatSelectionAsync(string foreignBookId, IReadOnlyList<BookFormat> formats)
        {
            Book book = await GetRequestableBookAsync(foreignBookId, formats);

            if (book != null)
            {
                await _userInterface.DisplayBookDetailsAsync(new BookRequest(_user, _categoryId), book, formats);
            }
        }


        public async Task RequestBookAsync(string foreignBookId, IReadOnlyList<BookFormat> formats)
        {
            Book book = await GetRequestableBookAsync(foreignBookId, formats);

            if (book == null)
                return;

            var results = new List<BookFormatRequestResult>();

            // One add per format; each format has its own root folder and profiles in Chaptarr.
            foreach (BookFormat format in formats)
            {
                results.Add(new BookFormatRequestResult
                {
                    Format = format,
                    Result = await _requester.RequestBookAsync(new BookRequest(_user, _categoryId), book, format)
                });
            }

            await _userInterface.DisplayBookRequestResultsAsync(book, results);
        }


        private async Task<Book> GetRequestableBookAsync(string foreignBookId, IReadOnlyList<BookFormat> formats)
        {
            Book book = await _bookSearcher.SearchBookByIdAsync(new BookRequest(_user, _categoryId), foreignBookId);

            if (book == null || formats.Any(f => !book.AvailableFormats.Contains(f)))
            {
                await _userInterface.WarnNoBookFoundAsync(foreignBookId);
                return null;
            }

            BookFormat? inLibrary = formats.Where(f => book.InLibrary(f)).Select(f => (BookFormat?)f).FirstOrDefault();

            if (inLibrary.HasValue)
            {
                await _userInterface.WarnBookAlreadyInLibraryAsync(book, inLibrary.Value);
                return null;
            }

            return book;
        }
    }
}
