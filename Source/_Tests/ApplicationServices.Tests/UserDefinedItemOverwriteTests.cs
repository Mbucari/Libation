using ApplicationServices;
using DataLayer;
using LibationFileManager;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace ApplicationServices.Tests;

// Saves go through detached copies, and the grid, the queue and the details dialog can each hold their own copy of
// the same book. A save must not put back what another copy has saved since.
[TestClass]
[DoNotParallelize]
public class UserDefinedItemOverwriteTests
{
	private const string Asin = "B0OVERWRIT";
	private string directory = string.Empty;
	private string? previousDirectory;

	[TestInitialize]
	public void Initialize()
	{
		directory = Path.Combine(Path.GetTempPath(), $"libation-udi-overwrite-{Guid.NewGuid():N}");
		Directory.CreateDirectory(directory);
		previousDirectory = Environment.GetEnvironmentVariable(LibationFiles.LIBATION_FILES_DIR);
		Environment.SetEnvironmentVariable(LibationFiles.LIBATION_FILES_DIR, directory);
		MigratedDatabase.CreateIn(directory);
		Configuration.CreateMockInstance();
		using var context = DbContexts.GetContext();
		var book = new Book(new AudibleProductId(Asin), "Title", "", "", 600,
			ContentType.Product, [new Contributor("Author")], [new Contributor("Narrator")], "us");
		book.UserDefinedItem.PdfStatus = LiberatedStatus.Liberated;
		context.LibraryBooks.Add(new LibraryBook(book, DateTime.UtcNow, "account"));
		context.SaveChanges();
	}

	[TestCleanup]
	public void Cleanup()
	{
		Configuration.RestoreSingletonInstance();
		Environment.SetEnvironmentVariable(LibationFiles.LIBATION_FILES_DIR, previousDirectory);
		Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
		try { Directory.Delete(directory, recursive: true); } catch (IOException) { }
	}

	private static LibraryBook Load() => DbContexts.GetLibraryBook_Flat_NoTracking(Asin)!;

	[TestMethod]
	public async Task a_forced_download_that_was_not_saved_does_not_reach_the_search_index()
	{
		await Load().UpdateBookStatusAsync(LiberatedStatus.Liberated);
		SearchEngineCommands.FullReIndex();

		var grid = Load();
		grid.Book.UserDefinedItem.BookStatus = LiberatedStatus.NotLiberated;
		await grid.UpdateTagsAsync("edited");
		SearchEngineCommands.UpdateBooks([grid]);

		Assert.AreEqual(1, SearchEngineCommands.Search("liberated AND tags:edited").Docs.Count());
	}

	[TestMethod]
	public async Task a_finished_download_keeps_tags_edited_while_it_was_queued()
	{
		var queued = Load();
		var grid = Load();

		await grid.UpdateTagsAsync("edited_while_queued");
		await queued.UpdateBookStatusAsync(LiberatedStatus.Liberated, null, null, "1");

		Assert.AreEqual("edited_while_queued", Load().Book.UserDefinedItem.Tags);
		// the grid and the search index show the copy that was saved last
		Assert.AreEqual("edited_while_queued", queued.Book.UserDefinedItem.Tags);
	}

	[TestMethod]
	public async Task editing_tags_keeps_a_download_that_finished_meanwhile()
	{
		var details = Load();
		var queued = Load();
		await queued.UpdateBookStatusAsync(LiberatedStatus.Liberated, new(14, 6, 0), null, "1");
		await details.UpdateUserDefinedItemAsync(tags: "from_details");

		var saved = Load().Book.UserDefinedItem;
		Assert.AreEqual("from_details", saved.Tags);
		Assert.AreEqual(LiberatedStatus.Liberated, saved.BookStatus);
		Assert.IsNotNull(saved.LastDownloaded);
	}

	[TestMethod]
	public async Task last_downloaded_is_saved_when_the_copy_already_has_it()
	{
		var queued = Load();
		// DownloadDecryptBook sets these early so the naming templates can use them.
		queued.Book.UserDefinedItem.SetLastDownloaded(new(14, 6, 0), null, "1");

		await queued.UpdateBookStatusAsync(LiberatedStatus.Liberated, new(14, 6, 0), null, "1");

		var saved = Load().Book.UserDefinedItem;
		Assert.AreEqual(new(14, 6, 0), saved.LastDownloadedVersion);
		Assert.AreEqual("1", saved.LastDownloadedFileVersion);
	}

	[TestMethod]
	public async Task a_forced_download_still_has_its_pdf_pending_after_the_audio_is_saved()
	{
		var queued = Load();
		// A forced download marks its copy pending without saving that, and the PDF step reads it from there.
		queued.Book.UserDefinedItem.SetPdfStatus(LiberatedStatus.NotLiberated);

		await queued.UpdateBookStatusAsync(LiberatedStatus.Liberated, null, null, "1");
		Assert.AreEqual(LiberatedStatus.NotLiberated, queued.Book.UserDefinedItem.PdfStatus);

		await queued.UpdatePdfStatusAsync(LiberatedStatus.NotLiberated);
		Assert.AreEqual(LiberatedStatus.NotLiberated, Load().Book.UserDefinedItem.PdfStatus);
	}

	[TestMethod]
	public async Task saving_a_rating_changes_only_the_rating()
	{
		var stale = Load();
		await Load().UpdateTagsAsync("a_tag");

		await stale.UpdateUserDefinedItemAsync(rating: new Rating(5, 4, 3));

		var saved = Load().Book.UserDefinedItem;
		Assert.AreEqual(new Rating(5, 4, 3), saved.Rating);
		Assert.AreEqual("a_tag", saved.Tags);
	}

	[TestMethod]
	public async Task a_copy_rebuilt_by_the_grid_is_still_refreshed_and_can_be_removed()
	{
		// GridEntry wraps the Book of whichever copy was saved last in a new LibraryBook.
		var saved = Load();
		var row = new LibraryBook(saved.Book, saved.DateAdded, saved.Account);

		await Load().UpdateTagsAsync("newer");
		await row.UpdateBookStatusAsync(LiberatedStatus.Liberated);
		Assert.AreEqual("newer", row.Book.UserDefinedItem.Tags);

		await new[] { row }.RemoveBooksAsync();
		Assert.IsNull(DbContexts.GetLibraryBook_Flat_NoTracking(Asin));
	}
}
