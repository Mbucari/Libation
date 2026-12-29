using AudibleApi;
using AudibleApi.Authorization;
using AudibleApi.Common;
using AudibleUtilities;
using DataLayer;
using DtoImporterService;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace ApplicationServices.Tests;

/// <summary>
/// A scan where one marketplace or account can't be read. Reported in issue #2197: 298 uk books were found and then
/// discarded because the account's us marketplace refused the request.
/// </summary>
[TestClass]
public class PartialScanTests
{
	private const string AccountId = "me@example.com";
	private const string MissingBook = "B0MISSING1";

	private string dbPath = null!;

	[TestInitialize]
	public void CreateDatabase()
	{
		dbPath = Path.Combine(Path.GetTempPath(), $"PartialScanTests-{Guid.NewGuid():N}.db");
		MigratedDatabase.CreateAt(dbPath);
	}

	[TestCleanup]
	public void DeleteDatabase() => File.Delete(dbPath);

	private LibationContext OpenDatabase() => LibationContextFactory.CreateSqlite($"Data Source={dbPath};Pooling=False");

	private static ImportItem Scanned(string asin, string locale = "uk", DateTimeOffset? issueDate = null, string accountId = AccountId)
		=> new(new Item { Asin = asin, Title = asin, ContentType = "Product", IssueDate = issueDate }, accountId, locale);

	private void Import(IEnumerable<ImportItem> items, params string[] incompleteAccountIds)
	{
		using var context = OpenDatabase();
		new LibraryBookImporter(context, incompleteAccountIds.ToHashSet()).Import(items);
		context.SaveChanges();
	}

	private bool IsAbsent(string asin)
	{
		using var context = OpenDatabase();
		return context.LibraryBooks.Single(lb => lb.Book.AudibleProductId == asin).AbsentFromLastScan;
	}

	[TestMethod]
	public async Task A_marketplace_that_fails_does_not_discard_the_others()
	{
		var account = new Account(AccountId);
		var failedAccounts = new List<Account>();

		var (items, errors) = await LibraryCommands.collectFetchesAsync(
			[
				new(account, Localization.Get("us"), Task.FromException<List<ImportItem>>(new InvalidOperationException("ADP token is null"))),
				new(account, Localization.Get("uk"), Task.FromResult<List<ImportItem>>([Scanned("B0UKBOOK01")])),
			],
			failedAccounts);

		Assert.AreEqual("B0UKBOOK01", items.Single().DtoItem.Asin);
		Assert.AreSame(account, failedAccounts.Single());
		StringAssert.Contains(errors.Single().Message, "us marketplace");
		// auto-scan pauses and asks for a login only if it can still recognize the cause
		Assert.IsTrue(AuthenticationExceptionHelper.IsAuthenticationFailure(errors.Single()));
	}

	[TestMethod]
	public async Task An_account_that_cannot_sign_in_does_not_stop_the_accounts_after_it()
	{
		// What auto-scan does. Neither account can sign in, so reaching the second one is visible in the error.
		var accounts = new[] { "first@example.com", "second@example.com" }
			.Select(id => new Account(id) { IdentityTokens = new Identity(Localization.Get("us")), RequiresReRegistration = true })
			.ToArray();

		var ex = await Assert.ThrowsExactlyAsync<AggregateException>(
			() => LibraryCommands.ImportAccountAsync(accounts, allowInteractiveLogin: false));

		Assert.HasCount(2, ex.InnerExceptions);
		Assert.IsNotNull(AuthenticationExceptionHelper.FindAuthenticationRequired(ex));
	}

	[TestMethod]
	public void A_cancelled_login_does_not_hide_a_failure()
	{
		var cancelled = new OperationCanceledException();
		var failure = new Exception("Could not read the us marketplace");
		static LibraryCommands.ImportAccountResult ResultWith(params Exception[] errors) => new(0, 0, [], [], [], errors);

		// Both UIs stay quiet about a cancelled login and show anything else
		Assert.AreSame(cancelled, Assert.ThrowsExactly<OperationCanceledException>(ResultWith(cancelled).ThrowIfAnyFailed));
		Assert.AreSame(failure, Assert.ThrowsExactly<Exception>(ResultWith(cancelled, failure).ThrowIfAnyFailed));
		ResultWith().ThrowIfAnyFailed();
	}

	// The importer finds missing books differently above 100 items
	[TestMethod]
	[DataRow(1)]
	[DataRow(101)]
	public void Books_missing_from_an_incomplete_scan_are_not_marked_absent(int scannedCount)
	{
		var scanned = Enumerable.Range(0, scannedCount).Select(i => Scanned($"B0{i:D8}")).ToList();
		Import([Scanned(MissingBook, "us")]);

		Import(scanned, AccountId);
		Assert.IsFalse(IsAbsent(MissingBook), "after an incomplete scan");

		Import(scanned);
		Assert.IsTrue(IsAbsent(MissingBook), "after a complete scan");
	}

	[TestMethod]
	[DataRow(AccountId)]
	[DataRow("other@example.com")]
	public void An_unavailable_copy_does_not_hide_the_one_that_could_not_be_read(string accountWithUnavailableCopy)
	{
		Import([Scanned("B0BOTHSTOR", "us")]);
		var unavailable = Scanned("B0BOTHSTOR", "uk", DateTimeOffset.UtcNow.AddYears(1), accountWithUnavailableCopy);

		Import([unavailable], AccountId);
		Assert.IsFalse(IsAbsent("B0BOTHSTOR"), "after an incomplete scan");

		Import([unavailable]);
		Assert.IsTrue(IsAbsent("B0BOTHSTOR"), "after a complete scan");
	}
}
