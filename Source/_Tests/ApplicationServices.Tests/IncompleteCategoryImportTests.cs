using AudibleApi.Common;
using AudibleUtilities;
using DataLayer;
using DtoImporterService;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ApplicationServices.Tests;

/// <summary>One category without an id or a name must not cost the user the whole import.</summary>
[TestClass]
public class IncompleteCategoryImportTests
{
	private const string Asin = "B0CATEGORY";

	private string dbPath = null!;

	[TestInitialize]
	public void CreateDatabase()
	{
		dbPath = Path.Combine(Path.GetTempPath(), $"IncompleteCategoryImportTests-{Guid.NewGuid():N}.db");
		MigratedDatabase.CreateAt(dbPath);
	}

	[TestCleanup]
	public void DeleteDatabase() => File.Delete(dbPath);

	private LibationContext OpenDatabase() => LibationContextFactory.CreateSqlite($"Data Source={dbPath};Pooling=False");

	private static Item ItemWith(params Ladder?[][] ladders)
		=> new()
		{
			Asin = Asin,
			Title = "Title",
			ContentType = "Product",
			CategoryLadders = [.. ladders.Select(l => new AudibleApi.Common.CategoryLadder { Ladder = l })]
		};

	private string[] ImportAndGetLadders(Item item)
	{
		using (var context = OpenDatabase())
		{
			new LibraryBookImporter(context, new HashSet<string>()).Import([new ImportItem(item, "me@example.com", "us")]);
			context.SaveChanges();
		}

		using (var context = OpenDatabase())
			return [.. context.GetLibraryBook_Flat_NoTracking(Asin)!.Book.Categories.Select(c => c.CategoryLadder.ToString()).Order()];
	}

	private static IEnumerable<object?[]> IncompleteCategories =>
	[
		[new Ladder { Id = "", Name = "No id" }],
		[new Ladder { Id = null, Name = "No id" }],
		[new Ladder { Id = "2", Name = "" }],
		[new Ladder { Id = "2", Name = " " }],
		[new Ladder { Id = "2", Name = null }],
		[null],
	];

	[TestMethod]
	[DynamicData(nameof(IncompleteCategories))]
	public void An_incomplete_category_is_left_out(Ladder? incomplete)
	{
		var item = ItemWith([incomplete, new Ladder { Id = "1", Name = "Fiction" }], [incomplete]);

		// The scan throws everything away if a validator objects
		Assert.IsEmpty(IValidator.GetAllValidators().SelectMany(v => v.Validate([item])).ToList());
		CollectionAssert.AreEqual(new[] { "Fiction" }, ImportAndGetLadders(item));
	}

	[TestMethod]
	public void Complete_categories_are_kept()
	{
		var item = ItemWith(
			[new Ladder { Id = "1", Name = "Fiction" }, new Ladder { Id = "2", Name = "Horror" }],
			[new Ladder { Id = "3", Name = "Classics" }]);

		CollectionAssert.AreEqual(new[] { "Classics", "Fiction > Horror" }, ImportAndGetLadders(item));
	}

	[TestMethod]
	public void A_later_scan_keeps_equal_categories_and_replaces_changed_ones()
	{
		Ladder fiction = new() { Id = "1", Name = "Fiction" }, horror = new() { Id = "2", Name = "Horror" }, classics = new() { Id = "3", Name = "Classics" };

		CollectionAssert.AreEqual(new[] { "Classics", "Fiction > Horror" }, ImportAndGetLadders(ItemWith([fiction, horror], [classics])));
		CollectionAssert.AreEqual(new[] { "Classics", "Fiction > Horror" }, ImportAndGetLadders(ItemWith([classics], [fiction, horror])));
		CollectionAssert.AreEqual(new[] { "Fiction", "Fiction > Horror" }, ImportAndGetLadders(ItemWith([fiction, horror], [fiction])));
		CollectionAssert.AreEqual(new[] { "Fiction" }, ImportAndGetLadders(ItemWith([fiction])));
	}
}
