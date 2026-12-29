using DataLayer;
using FileManager.Resources;
using LibationFileManager;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ApplicationServices;

public class BulkSetDownloadStatus
{
	private List<(string message, LiberatedStatus newStatus, IEnumerable<LibraryBook> LibraryBooks, bool isPdf)> actionSets { get; } = new();

	public int Count => actionSets.Count;

	public IEnumerable<string> Messages => actionSets.Select(a => a.message);
	public string AggregateMessage => string.Format(CoreStrings.BulkSetDownloadStatus_AreYouSure, Messages.Aggregate((a, b) => string.Format(CoreStrings.BulkSetDownloadStatus_And, a, b)));

	private readonly List<LibraryBook> _libraryBooks;
	private readonly bool _setDownloaded;
	private readonly bool _setNotDownloaded;
	private readonly Func<string, bool> _audioExists;
	private readonly Func<string, bool> _pdfExists;
	private readonly Func<string, bool> _isUnreachable;

	public BulkSetDownloadStatus(List<LibraryBook> libraryBooks, bool setDownloaded, bool setNotDownloaded)
		: this(
			libraryBooks,
			setDownloaded,
			setNotDownloaded,
			productId => AudibleFileStorage.Audio.GetPath(productId) is not null,
			productId => AudibleFileStorage.Supplement.GetPath(productId) is not null,
			productId => AudibleFileStorage.BooksDirectory is null || FilePathCache.IsUnreachable(productId))
	{ }

	/// <summary>Takes the file lookups as arguments, so tests need no Books directory.</summary>
	internal BulkSetDownloadStatus(List<LibraryBook> libraryBooks, bool setDownloaded, bool setNotDownloaded, Func<string, bool> audioExists, Func<string, bool> pdfExists, Func<string, bool> isUnreachable)
	{
		_libraryBooks = libraryBooks;
		_setDownloaded = setDownloaded;
		_setNotDownloaded = setNotDownloaded;
		_audioExists = audioExists;
		_pdfExists = pdfExists;
		_isUnreachable = isUnreachable;
	}

	public int Discover()
	{
		var bookExistsList = _libraryBooks
			.Select(libraryBook => new
			{
				LibraryBook = libraryBook,
				FileExists = _audioExists(libraryBook.Book.AudibleProductId),
				// A book without a supplement has no PDF status to set, so its folder is not searched for one.
				PdfExists = libraryBook.Book.UserDefinedItem.PdfStatus is not null && _pdfExists(libraryBook.Book.AudibleProductId)
			})
			.ToList();

		if (_setDownloaded)
		{
			var books2change = bookExistsList
				.Where(a => a.FileExists && a.LibraryBook.Book.UserDefinedItem.BookStatus != LiberatedStatus.Liberated)
				.Select(a => a.LibraryBook)
				.ToList();

			if (books2change.Any())
				actionSets.Add((
					string.Format(books2change.Count == 1 ? CoreStrings.BulkSetDownloadStatus_OneBookToDownloaded : CoreStrings.BulkSetDownloadStatus_BooksToDownloaded, books2change.Count),
					LiberatedStatus.Liberated,
					books2change,
					false));

			// The PDF download goes by status alone, so a library rebuilt from the files on disk would otherwise
			// fetch every PDF it already has.
			var pdfs2change = bookExistsList
				.Where(a => a.PdfExists && a.LibraryBook.Book.UserDefinedItem.PdfStatus != LiberatedStatus.Liberated)
				.Select(a => a.LibraryBook)
				.ToList();

			if (pdfs2change.Any())
				actionSets.Add((
					string.Format(pdfs2change.Count == 1 ? CoreStrings.BulkSetDownloadStatus_OnePdfToDownloaded : CoreStrings.BulkSetDownloadStatus_PdfsToDownloaded, pdfs2change.Count),
					LiberatedStatus.Liberated,
					pdfs2change,
					true));
		}

		if (_setNotDownloaded)
		{
			// A file in a folder that isn't responding is not found either, but it isn't missing
			var foundOrMissing = bookExistsList
				.Where(a => (a.FileExists && a.PdfExists) || !_isUnreachable(a.LibraryBook.Book.AudibleProductId))
				.ToList();

			if (foundOrMissing.Count < bookExistsList.Count)
				Serilog.Log.Logger.Warning("Left the status of {count} books alone, because their folder is not responding", bookExistsList.Count - foundOrMissing.Count);

			var books2change = foundOrMissing
				.Where(a => !a.FileExists && a.LibraryBook.Book.UserDefinedItem.BookStatus != LiberatedStatus.NotLiberated)
				.Select(a => a.LibraryBook)
				.ToList();

			if (books2change.Any())
				actionSets.Add((
					string.Format(books2change.Count == 1 ? CoreStrings.BulkSetDownloadStatus_OneBookToPending : CoreStrings.BulkSetDownloadStatus_BooksToPending, books2change.Count),
					LiberatedStatus.NotLiberated,
					books2change,
					false));

			// Only a PDF marked downloaded is set back. Error records that Audible has no PDF to give, which a
			// missing file does nothing to contradict, and setting it pending would have the next liberate ask
			// Audible for it again (issue #1973).
			var pdfs2change = foundOrMissing
				.Where(a => !a.PdfExists && a.LibraryBook.Book.UserDefinedItem.PdfStatus == LiberatedStatus.Liberated)
				.Select(a => a.LibraryBook)
				.ToList();

			if (pdfs2change.Any())
				actionSets.Add((
					string.Format(pdfs2change.Count == 1 ? CoreStrings.BulkSetDownloadStatus_OnePdfToPending : CoreStrings.BulkSetDownloadStatus_PdfsToPending, pdfs2change.Count),
					LiberatedStatus.NotLiberated,
					pdfs2change,
					true));
		}

		return Count;
	}

	public async Task ExecuteAsync()
	{
		foreach (var a in actionSets)
		{
			if (a.isPdf)
				await a.LibraryBooks.UpdatePdfStatusAsync(a.newStatus);
			else
				await a.LibraryBooks.UpdateBookStatusAsync(a.newStatus);
		}
	}
}
