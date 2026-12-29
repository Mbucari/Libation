using DataLayer;
using LibationFileManager;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;

namespace ApplicationServices.Tests;

/// <summary>The whole library is counted without loading it, which must not change the numbers.</summary>
[TestClass]
[DoNotParallelize]
public class LibraryCountsTests
{
	private string directory = string.Empty;
	private string? previousDirectory;

	[TestInitialize]
	public void Initialize()
	{
		directory = Path.Combine(Path.GetTempPath(), $"libation-count-tests-{Guid.NewGuid():N}");
		Directory.CreateDirectory(directory);
		previousDirectory = Environment.GetEnvironmentVariable(LibationFiles.LIBATION_FILES_DIR);
		Environment.SetEnvironmentVariable(LibationFiles.LIBATION_FILES_DIR, directory);
		MigratedDatabase.CreateIn(directory);
		Configuration.CreateMockInstance();
	}

	[TestCleanup]
	public void Cleanup()
	{
		Configuration.RestoreSingletonInstance();
		Environment.SetEnvironmentVariable(LibationFiles.LIBATION_FILES_DIR, previousDirectory);
		Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
		try { Directory.Delete(directory, recursive: true); }
		catch (IOException) { }
	}

	private static LibraryBook NewBook(string id, LiberatedStatus status, LiberatedStatus? pdf = null, bool absent = false, bool deleted = false, ContentType type = ContentType.Product)
	{
		var book = new Book(new AudibleProductId(id), id, "", "", 600, type, [new Contributor(id + " author")], [new Contributor(id + " narrator")], "us");
		book.UserDefinedItem.BookStatus = status;
		if (pdf is not null)
		{
			book.SetSupplementDownloadUrl($"https://example.com/{id}.pdf");
			book.UserDefinedItem.PdfStatus = pdf;
		}
		return new LibraryBook(book, new DateTime(2026, 8, 15), "account") { AbsentFromLastScan = absent, IsDeleted = deleted };
	}

	[TestMethod]
	public void Counting_the_database_and_counting_loaded_books_agree()
	{
		using (var context = DbContexts.GetContext())
		{
			context.LibraryBooks.AddRange(
				NewBook("B0DONE", LiberatedStatus.Liberated, pdf: LiberatedStatus.Liberated),
				NewBook("B0DONEABSENT", LiberatedStatus.Liberated, absent: true),
				NewBook("B0NEW1", LiberatedStatus.NotLiberated, pdf: LiberatedStatus.NotLiberated),
				NewBook("B0NEW2", LiberatedStatus.NotLiberated, type: ContentType.Episode),
				NewBook("B0NEWABSENT", LiberatedStatus.NotLiberated, pdf: LiberatedStatus.NotLiberated, absent: true),
				NewBook("B0ERROR", LiberatedStatus.Error, pdf: LiberatedStatus.Error),
				NewBook("B0TRASH", LiberatedStatus.NotLiberated, pdf: LiberatedStatus.NotLiberated, deleted: true),
				NewBook("B0PODCAST", LiberatedStatus.NotLiberated, pdf: LiberatedStatus.NotLiberated, type: ContentType.Parent));
			context.SaveChanges();
		}

		var fromDatabase = LibraryCommands.GetCounts();
		var fromBooks = LibraryCommands.GetCounts(DbContexts.GetLibrary_Flat_NoTracking(includeParents: true));

		Assert.AreEqual(fromBooks with { CountedBooks = null }, fromDatabase);
		Assert.AreEqual(new LibraryCommands.LibraryStats(
			booksFullyBackedUp: 2, booksDownloadedOnly: 0, booksNoProgress: 2, booksError: 1, booksUnavailable: 1,
			pdfsDownloaded: 1, pdfsNotDownloaded: 1, pdfsUnavailable: 2, CountedBooks: null), fromDatabase);
		Assert.AreEqual(6, fromDatabase.GetLibraryBooks().Count());
	}
}
