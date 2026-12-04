using DSharpPlus;
using DSharpPlus.Entities;
using Requestrr.WebApi.RequestrrBot.Books;
using Requestrr.WebApi.RequestrrBot.Locale;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Requestrr.WebApi.RequestrrBot.ChatClients.Discord
{
    public class DiscordBookUserInterface : IBookUserInterface
    {
        private readonly DiscordInteraction _interactionContext;

        public DiscordBookUserInterface(DiscordInteraction interactionContext)
        {
            _interactionContext = interactionContext;
        }


        public async Task ShowBookSelectionAsync(BookRequest request, IReadOnlyList<Book> books, string searchTerm)
        {
            // Discord allows 25 options; the title gets the whole label and the author/year go on the line under it.
            List<DiscordSelectComponentOption> options = books.Take(25).Select(x => new DiscordSelectComponentOption(LimitStringSize(x.Title), $"{request.CategoryId}/{x.ForeignBookId}", GetBookOptionDescription(x))).ToList();
            DiscordSelectComponent select = new DiscordSelectComponent($"BkRS/{_interactionContext.User.Id}/{request.CategoryId}", LimitStringSize(Language.Current.DiscordCommandBookRequestHelpDropdown), options);

            await _interactionContext.EditOriginalResponseAsync(new DiscordWebhookBuilder().AddComponents(select).WithContent(Language.Current.DiscordCommandBookRequestHelp.ReplaceTokens(LanguageTokens.SearchTerm, searchTerm)));
        }


        public async Task WarnNoBookFoundAsync(string searchTerm)
        {
            DiscordWebhookBuilder builder = await AddPreviousDropdownsAsync(new DiscordWebhookBuilder(), null);
            await _interactionContext.EditOriginalResponseAsync(builder.WithContent(Language.Current.DiscordCommandBookNotFound.ReplaceTokens(LanguageTokens.BookTitle, searchTerm)));
        }


        public async Task WarnBookSearchFailedAsync(string searchTerm, string reason)
        {
            string content = Language.Current.DiscordCommandBookSearchFailed
                .ReplaceTokens(LanguageTokens.SearchTerm, searchTerm)
                .ReplaceTokens(LanguageTokens.Error, string.IsNullOrWhiteSpace(reason) ? "unknown error" : reason);

            await _interactionContext.EditOriginalResponseAsync(new DiscordWebhookBuilder().WithContent(content));
        }


        public async Task ShowBookFormatSelectionAsync(BookRequest request, Book book)
        {
            List<BookFormat> requestable = book.AvailableFormats.Where(f => !book.InLibrary(f)).ToList();

            var options = requestable
                .Select(f => new DiscordSelectComponentOption(GetFormatName(f), $"{request.CategoryId}/{book.ForeignBookId}/{(int)f}"))
                .ToList();

            if (requestable.Count > 1)
            {
                options.Add(new DiscordSelectComponentOption(GetFormatsName(requestable), $"{request.CategoryId}/{book.ForeignBookId}/{BookFormatCodes.Both}"));
            }

            DiscordSelectComponent select = new DiscordSelectComponent($"BkRF/{_interactionContext.User.Id}/{request.CategoryId}", LimitStringSize(Language.Current.DiscordCommandBookFormatHelpDropdown), options);

            string content = Language.Current.DiscordCommandBookFormatHelp.ReplaceTokens(LanguageTokens.BookTitle, book.Title);
            DiscordWebhookBuilder builder = await AddPreviousDropdownsAsync(new DiscordWebhookBuilder(), book);
            await _interactionContext.EditOriginalResponseAsync(builder.AddComponents(select).WithContent(content));
        }


        public async Task DisplayBookDetailsAsync(BookRequest request, Book book, IReadOnlyList<BookFormat> formats)
        {
            DiscordButtonComponent requestButton = new DiscordButtonComponent(ButtonStyle.Primary, $"BkRC/{_interactionContext.User.Id}/{request.CategoryId}/{BookFormatCodes.ToCode(formats)}/{book.ForeignBookId}", Language.Current.DiscordCommandRequestButton);
            string content = Language.Current.DiscordCommandBookRequestConfirm
                .ReplaceTokens(LanguageTokens.BookTitle, book.Title)
                .ReplaceTokens(LanguageTokens.BookFormat, GetFormatsName(formats));

            DiscordWebhookBuilder builder = await AddPreviousDropdownsAsync(new DiscordWebhookBuilder().AddEmbed(GenerateBookDetails(book)), book, formats);
            await _interactionContext.EditOriginalResponseAsync(builder.AddComponents(requestButton).WithContent(content));
        }


        public async Task DisplayBookRequestResultsAsync(Book book, IReadOnlyList<BookFormatRequestResult> results)
        {
            string content = results.Count == 1
                ? GetResultMessage(book, results[0])
                : string.Join("\n", results.Select(r => $"**{GetFormatName(r.Format)}:** {GetResultMessage(book, r)}"));

            DiscordButtonComponent button;

            if (results.All(r => !r.Result.WasSuccess))
                button = new DiscordButtonComponent(ButtonStyle.Danger, "0/1/0", Language.Current.DiscordCommandRequestButtonDenied);
            else if (results.All(r => r.Result.WasSuccess && r.Result.WasPending))
                button = new DiscordButtonComponent(ButtonStyle.Primary, "0/1/0", GetFormatsName(results.Select(r => r.Format).ToList()), true);
            else
                button = new DiscordButtonComponent(ButtonStyle.Success, "0/1/0", Language.Current.DiscordCommandRequestButtonSuccess);

            // Like movies, keep the book dropdown so another book from the same search can be requested.
            DiscordWebhookBuilder builder = await AddPreviousDropdownsAsync(new DiscordWebhookBuilder().AddEmbed(GenerateBookDetails(book)), book);
            await _interactionContext.EditOriginalResponseAsync(builder.AddComponents(button).WithContent(content));
        }


        private static string GetResultMessage(Book book, BookFormatRequestResult formatResult)
        {
            BookRequestResult result = formatResult.Result;

            if (!result.WasSuccess)
            {
                return Language.Current.DiscordCommandBookRequestDenied
                    .ReplaceTokens(LanguageTokens.BookTitle, book.Title)
                    .ReplaceTokens(LanguageTokens.Error, string.IsNullOrWhiteSpace(result.Error) ? "unknown error" : result.Error);
            }

            if (result.WasPending)
            {
                return Language.Current.DiscordCommandBookRequestPending.ReplaceTokens(LanguageTokens.BookTitle, book.Title);
            }

            return Language.Current.DiscordCommandBookRequestSuccess
                .ReplaceTokens(LanguageTokens.BookTitle, book.Title)
                .ReplaceTokens(LanguageTokens.BookFormat, GetFormatName(formatResult.Format));
        }


        public async Task WarnBookFormatUnavailableAsync(Book book, BookFormat inLibraryFormat, BookFormat missingFormat)
        {
            string content = Language.Current.DiscordCommandBookFormatUnavailable
                .ReplaceTokens(LanguageTokens.BookTitle, book.Title)
                .ReplaceTokens(LanguageTokens.BookFormat, GetFormatName(inLibraryFormat))
                .ReplaceTokens(LanguageTokens.MissingBookFormat, GetFormatName(missingFormat));
            DiscordWebhookBuilder builder = await AddPreviousDropdownsAsync(new DiscordWebhookBuilder().AddEmbed(GenerateBookDetails(book)), book);
            await _interactionContext.EditOriginalResponseAsync(builder.WithContent(content));
        }


        public async Task WarnBookAlreadyInLibraryAsync(Book book, BookFormat format)
        {
            string content = Language.Current.DiscordCommandBookAlreadyInLibrary.ReplaceTokens(LanguageTokens.BookTitle, book.Title);
            DiscordWebhookBuilder builder = await AddPreviousDropdownsAsync(new DiscordWebhookBuilder().AddEmbed(GenerateBookDetails(book)), book);
            await _interactionContext.EditOriginalResponseAsync(builder.WithContent(content));
        }


        public static DiscordEmbed GenerateBookDetails(Book book)
        {
            DiscordEmbedBuilder embedBuilder = new DiscordEmbedBuilder()
                .WithTitle(book.Title)
                .WithTimestamp(DateTime.Now)
                .WithFooter("Powered by Requestrr");

            if (!string.IsNullOrWhiteSpace(book.AuthorName))
                embedBuilder.AddField($"__{Language.Current.DiscordEmbedBookAuthor}__", book.AuthorName, true);

            if (!string.IsNullOrWhiteSpace(book.Narrator))
                embedBuilder.AddField($"__{Language.Current.DiscordEmbedBookNarrator}__", book.Narrator, true);

            if (book.AvailableFormats.Any())
                embedBuilder.AddField($"__{Language.Current.DiscordEmbedBookFormat}__", string.Join(", ", book.AvailableFormats.Select(GetFormatName)), true);

            if (!string.IsNullOrWhiteSpace(book.Overview))
                embedBuilder.WithDescription(book.Overview.Substring(0, Math.Min(book.Overview.Length, 255)) + "(...)");

            if (!string.IsNullOrWhiteSpace(book.RemoteCover) && book.RemoteCover.StartsWith("http", StringComparison.InvariantCultureIgnoreCase))
                embedBuilder.WithImageUrl(book.RemoteCover);

            return embedBuilder.Build();
        }


        /// <summary>
        /// Keeps the book dropdown (and the format dropdown when it belongs to the same book) on the message,
        /// so the user can pick again until they confirm with the Request button.
        /// </summary>
        private async Task<DiscordWebhookBuilder> AddPreviousDropdownsAsync(DiscordWebhookBuilder builder, Book book, IReadOnlyList<BookFormat> formats = null)
        {
            List<DiscordSelectComponent> selectors = (await _interactionContext.GetOriginalResponseAsync()).FilterComponents<DiscordSelectComponent>().ToList();

            DiscordSelectComponent bookSelector = selectors.FirstOrDefault(x => x.CustomId.StartsWith("BkRS", StringComparison.OrdinalIgnoreCase));

            if (bookSelector != null)
            {
                string placeholder = book != null ? GetFormattedBookName(book) : bookSelector.Placeholder;
                builder.AddComponents(new DiscordSelectComponent(bookSelector.CustomId, placeholder, bookSelector.Options));
            }

            if (book != null && formats != null)
            {
                DiscordSelectComponent formatSelector = selectors.FirstOrDefault(x =>
                    x.CustomId.StartsWith("BkRF", StringComparison.OrdinalIgnoreCase) &&
                    x.Options.Any(o => o.Value.Contains($"/{book.ForeignBookId}/")));

                if (formatSelector != null)
                {
                    builder.AddComponents(new DiscordSelectComponent(formatSelector.CustomId, GetFormatsName(formats), formatSelector.Options));
                }
            }

            return builder;
        }


        private string GetFormattedBookName(Book book)
        {
            string name = book.Title;

            if (!string.IsNullOrWhiteSpace(book.AuthorName))
                name = $"{name} — {book.AuthorName}";

            return LimitStringSize(name);
        }


        private string GetBookOptionDescription(Book book)
        {
            var parts = new List<string>();

            if (!string.IsNullOrWhiteSpace(book.AuthorName))
                parts.Add(book.AuthorName);

            if (book.ReleaseDate.HasValue)
                parts.Add(book.ReleaseDate.Value.Year.ToString());

            return parts.Any() ? LimitStringSize(string.Join(" • ", parts)) : null;
        }


        private static string GetFormatName(BookFormat format)
        {
            return format == BookFormat.Audiobook ? "Audiobook" : "Ebook";
        }


        private static string GetFormatsName(IReadOnlyList<BookFormat> formats)
        {
            return string.Join(" + ", formats.Select(GetFormatName));
        }


        private string LimitStringSize(string value, int limit = 100)
        {
            return value.Count() > limit ? value[..(limit - 3)] + "..." : value;
        }
    }
}
