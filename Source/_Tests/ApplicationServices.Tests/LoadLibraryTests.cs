using DataLayer;
using LibationFileManager;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;

namespace ApplicationServices.Tests;

/// <summary>Books, authors, series and categories are read separately and connected by hand.</summary>
[TestClass]
[DoNotParallelize]
public class LoadLibraryTests
{
	private string directory = string.Empty;
	private string? previousDirectory;

	[TestInitialize]
	public void Initialize()
	{
		directory = Path.Combine(Path.GetTempPath(), $"libation-load-tests-{Guid.NewGuid():N}");
		Directory.CreateDirectory(directory);
		previousDirectory = Environment.GetEnvironmentVariable(LibationFiles.LIBATION_FILES_DIR);
		Environment.SetEnvironmentVariable(LibationFiles.LIBATION_FILES_DIR, directory);
		MigratedDatabase.CreateIn(directory);
		Configuration.CreateMockInstance();

		var (shared, second, narrator) = (new Contributor("Shared Author", "A1"), new Contributor("Second Author"), new Contributor("Narrator"));
		var (series, otherSeries) = (new Series(new AudibleSeriesId("S1"), "Series"), new Series(new AudibleSeriesId("S2"), "Other"));
		var (fiction, fantasy) = (new Category(new AudibleCategoryId("C1"), "Fiction"), new Category(new AudibleCategoryId("C2"), "Fantasy"));
		var (shortLadder, longLadder) = (new CategoryLadder([fiction]), new CategoryLadder([fiction, fantasy]));

		// The order of the authors is not the order they are stored in.
		var full = new Book(new AudibleProductId("B0FULL"), "Full", "Subtitle", "Description", 600, ContentType.Product, [second, shared], [narrator], "us");
		full.ReplacePublisher(new Contributor("Publisher"));
		full.UpsertSeries(series, "2");
		full.UpsertSeries(otherSeries, "7");
		full.SetCategoryLadders([longLadder, shortLadder]);
		full.SetSupplementDownloadUrl("https://example.com/full.pdf");
		full.UpdateProductRating(4, 3, 2);
		full.UserDefinedItem.Tags = "a_tag";

		var plain = new Book(new AudibleProductId("B0PLAIN"), "Plain", "", "", 60, ContentType.Product, [shared], [narrator], "us");
		var trashed = new Book(new AudibleProductId("B0TRASH"), "Trash", "", "", 60, ContentType.Product, [shared], [narrator], "us");
		trashed.UpsertSeries(series, "1");
		var parent = new Book(new AudibleProductId("B0SHOW"), "Show", "", "", 60, ContentType.Parent, [shared], [narrator], "us");

		using var context = DbContexts.GetContext();
		context.LibraryBooks.AddRange(new[] { full, plain, trashed, parent }.Select(b => new LibraryBook(b, new DateTime(2026, 8, 15), "account") { IsDeleted = b == trashed }));
		context.SaveChanges();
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

	private static string[] Ids(System.Collections.Generic.IEnumerable<LibraryBook> books) => [.. books.Select(lb => lb.Book.AudibleProductId).Order()];

	[TestMethod]
	public void A_loaded_book_has_everything_that_belongs_to_it()
	{
		var library = DbContexts.GetLibrary_Flat_NoTracking();
		var (full, plain) = (library.Single(lb => lb.Book.AudibleProductId == "B0FULL").Book, library.Single(lb => lb.Book.AudibleProductId == "B0PLAIN").Book);

		Assert.AreEqual("Second Author, Shared Author", full.AuthorNames);
		Assert.AreEqual("Narrator", full.NarratorNames);
		Assert.AreEqual("Publisher", full.Publisher);
		Assert.AreEqual("Other (#7), Series (#2)", full.SeriesNames(includeIndex: true));
		CollectionAssert.AreEquivalent(new[] { "Fiction", "Fiction > Fantasy" }, full.Categories.Select(c => c.CategoryLadder.ToString()).ToArray());
		Assert.AreEqual("https://example.com/full.pdf", full.Supplements.Single().Url);
		Assert.AreEqual(new Rating(4, 3, 2), full.Rating);
		Assert.AreEqual("a_tag", full.UserDefinedItem.Tags);
		Assert.AreSame(full, full.UserDefinedItem.Book);

		Assert.AreEqual(0, plain.SeriesLink.Count());
		Assert.AreEqual(0, plain.Categories.Count);
		Assert.AreEqual(0, plain.Supplements.Count());
		Assert.IsNull(plain.Publisher);
	}

	[TestMethod]
	public void Books_share_their_authors_and_series_and_those_know_only_the_loaded_books()
	{
		var library = DbContexts.GetLibrary_Flat_NoTracking();
		var (full, plain) = (library.Single(lb => lb.Book.AudibleProductId == "B0FULL").Book, library.Single(lb => lb.Book.AudibleProductId == "B0PLAIN").Book);

		var shared = plain.Authors.Single();
		Assert.AreSame(shared, full.Authors.Last());
		CollectionAssert.AreEquivalent(new[] { full, plain }, shared.BooksLink.Select(l => l.Book).ToArray());
		Assert.AreSame(full, full.SeriesLink.Single(l => l.Series.Name == "Series").Series.BooksLink.Single().Book);
	}

	[TestMethod]
	public void Each_list_has_its_own_books()
	{
		CollectionAssert.AreEqual(new[] { "B0FULL", "B0PLAIN" }, Ids(DbContexts.GetLibrary_Flat_NoTracking()));
		CollectionAssert.AreEqual(new[] { "B0FULL", "B0PLAIN", "B0SHOW" }, Ids(DbContexts.GetLibrary_Flat_NoTracking(includeParents: true)));
		CollectionAssert.AreEqual(new[] { "B0FULL", "B0PLAIN" }, Ids(DbContexts.GetUnliberated_Flat_NoTracking()));
		CollectionAssert.AreEqual(new[] { "B0SHOW", "B0TRASH" }, Ids(DbContexts.GetDeletedLibraryBooks()));
	}
}
