using ApplicationServices;
using AssertionHelper;
using DataLayer;
using LibationFileManager;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace LibationCli.Tests;

/// <summary>
/// <c>list-failures</c> is how a Docker or cron user finds out which titles failed and gets their ASINs out
/// for a retry elsewhere (issue #1166). Drives the verb against a real SQLite database.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ListFailuresOptionsTests
{
	private const string Account = "reader@example.com";

	private string tempLibationFiles = string.Empty;
	private TextWriter originalOut = Console.Out;
	private TextWriter originalError = Console.Error;
	private StringWriter capturedOut = new();
	private StringWriter capturedError = new();

	[TestInitialize]
	public void Initialize()
	{
		tempLibationFiles = Path.Combine(Path.GetTempPath(), $"libation-cli-list-failures-tests-{Guid.NewGuid():N}");
		Directory.CreateDirectory(tempLibationFiles);

		Environment.SetEnvironmentVariable(LibationFiles.LIBATION_FILES_DIR, tempLibationFiles);
		MigratedDatabase.CreateIn(tempLibationFiles);
		Configuration.CreateMockInstance();
		Environment.ExitCode = 0;

		originalOut = Console.Out;
		originalError = Console.Error;
		capturedOut = new StringWriter();
		capturedError = new StringWriter();
		Console.SetOut(capturedOut);
		Console.SetError(capturedError);
	}

	[TestCleanup]
	public void Cleanup()
	{
		Console.SetOut(originalOut);
		Console.SetError(originalError);
		Environment.ExitCode = 0;
		Configuration.RestoreSingletonInstance();
		Environment.SetEnvironmentVariable(LibationFiles.LIBATION_FILES_DIR, null);

		try
		{
			Directory.Delete(tempLibationFiles, recursive: true);
		}
		catch (IOException)
		{
			// A leftover temp directory is not worth failing a test over.
		}
	}

	private string Output => capturedOut.ToString();
	private string ErrorOutput => capturedError.ToString();

	private static string TableTime(DateTimeOffset when)
		=> when.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

	private static string BareTime(DateTimeOffset when)
		=> when.ToLocalTime().ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);

	private static LibraryBook Seed(string productId, string title)
	{
		var book = new Book(
			new AudibleProductId(productId),
			title,
			"",
			"",
			600,
			DataLayer.ContentType.Product,
			[new Contributor("Test Author")],
			[new Contributor("Test Narrator")],
			"us");
		book.UserDefinedItem.BookStatus = LiberatedStatus.NotLiberated;

		using (var context = DbContexts.GetContext())
		{
			context.LibraryBooks.Add(new LibraryBook(book, new DateTime(2026, 1, 1), Account));
			context.SaveChanges();
		}

		return DbContexts.GetLibraryBook_Flat_NoTracking(productId, account: Account)!;
	}

	private static LibraryBook Fail(string productId, string title, DownloadFailureKind kind, string reason, DateTimeOffset? failedAt = null)
	{
		var book = Seed(productId, title);
		DownloadAttemptFailureStore.Record(book, kind, reason, failedAt);
		return book;
	}

	[TestMethod]
	public async Task Table_lists_each_failed_download_with_its_asin_title_reason_and_times()
	{
		var failedAt = new DateTimeOffset(2026, 12, 24, 9, 30, 0, TimeSpan.Zero);
		Fail("B0FAILED01", "Refused Title", DownloadFailureKind.LicenseDenied, "Ownership: Customer does not have Ownership rights", failedAt);

		await new TestableListFailuresOptions().RunAsync();

		StringAssert.Contains(Output, "ASIN");
		StringAssert.Contains(Output, "Title");
		StringAssert.Contains(Output, "B0FAILED01");
		StringAssert.Contains(Output, "Refused Title");
		StringAssert.Contains(Output, "Audible denied a download license");
		StringAssert.Contains(Output, "Ownership: Customer does not have Ownership rights");
		StringAssert.Contains(Output, TableTime(failedAt));
		StringAssert.Contains(Output, TableTime(failedAt.AddDays(1)));
		StringAssert.Contains(Output, Account);
		Assert.IsFalse(Output.Contains("No failed downloads", StringComparison.Ordinal));
		Assert.AreEqual(0, Environment.ExitCode);
	}

	[TestMethod]
	public async Task Bare_prints_tab_separated_rows_with_the_asin_first_for_scripts()
	{
		var failedAt = new DateTimeOffset(2026, 12, 24, 9, 30, 0, TimeSpan.Zero);
		Fail("B0DENIED01", "Denied Title", DownloadFailureKind.LicenseDenied, "Ownership: not owned", failedAt);
		Fail("B0PREORDER", "Preorder Title", DownloadFailureKind.AssetUnavailable, "no audio yet", failedAt);

		await new TestableListFailuresOptions { Bare = true }.RunAsync();

		var lines = Output.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
		Assert.AreEqual(2, lines.Length);

		// The preorder comes back after six hours, sooner than the denied license's day, so it is listed first.
		var first = lines[0].Split('\t');
		CollectionAssert.AreEqual(
			new[] { "B0PREORDER", "Preorder Title", "AssetUnavailable", "no audio yet", BareTime(failedAt), BareTime(failedAt.AddHours(6)), Account },
			first);

		var second = lines[1].Split('\t');
		Assert.AreEqual("B0DENIED01", second[0]);
		Assert.AreEqual("LicenseDenied", second[2]);
		Assert.AreEqual(BareTime(failedAt.AddDays(1)), second[5]);

		Assert.IsFalse(Output.Contains('│'), "bare output should have no table borders");
		Assert.IsFalse(Output.Contains("ASIN\t", StringComparison.Ordinal), "bare output should have no header row");
	}

	[TestMethod]
	public async Task An_empty_list_says_so_in_table_mode_and_prints_nothing_in_bare_mode()
	{
		await new TestableListFailuresOptions().RunAsync();
		Assert.AreEqual("No failed downloads.", Output.Trim());
		Assert.AreEqual(0, Environment.ExitCode);

		capturedOut.GetStringBuilder().Clear();
		await new TestableListFailuresOptions { Bare = true }.RunAsync();
		Assert.AreEqual(string.Empty, Output);
		Assert.AreEqual(0, Environment.ExitCode);
	}

	[TestMethod]
	public async Task A_failure_whose_title_was_deleted_by_an_older_version_is_left_out()
	{
		// Deleting a title used to leave its record behind.
		var missing = MockLibraryBook.CreateBook(title: "Gone From Library", account: Account, bookStatus: LiberatedStatus.NotLiberated);
		DownloadAttemptFailureStore.Record(missing, DownloadFailureKind.ServiceInterruption, "Audible returned an error", DateTimeOffset.Now.AddDays(-3));

		await new TestableListFailuresOptions().RunAsync();

		Assert.AreEqual("No failed downloads.", Output.Trim());
	}

	[TestMethod]
	public async Task A_trashed_title_is_left_out_until_it_is_restored_and_forgotten_when_deleted_for_good()
	{
		Fail("B0STAYS001", "Stays", DownloadFailureKind.LicenseDenied, "refused");
		LibraryBook[] trashed = [Fail("B0TRASHED1", "Trashed", DownloadFailureKind.LicenseDenied, "refused")];

		async Task<string[]> ListedAsinsAsync()
		{
			capturedOut.GetStringBuilder().Clear();
			await new TestableListFailuresOptions { Bare = true }.RunAsync();
			return Output.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Select(l => l.Split('\t')[0]).Order().ToArray();
		}

		await trashed.RemoveBooksAsync();
		CollectionAssert.AreEqual(new[] { "B0STAYS001" }, await ListedAsinsAsync());

		await trashed.RestoreBooksAsync();
		CollectionAssert.AreEqual(new[] { "B0STAYS001", "B0TRASHED1" }, await ListedAsinsAsync());

		await trashed.RemoveBooksAsync();
		await trashed.PermanentlyDeleteBooksAsync();
		Assert.AreEqual("B0STAYS001", DownloadAttemptFailureStore.GetAll().Single().AudibleProductId);
	}

	[TestMethod]
	public async Task Long_or_multiline_reasons_are_shortened_in_the_table_and_kept_full_in_bare()
	{
		var reason = "First line\nSecond\tline " + new string('x', 200);
		Fail("B0LONG0001", "Long Reason", DownloadFailureKind.LicenseDenied, reason);

		await new TestableListFailuresOptions().RunAsync();

		// One line for the row, with tabs and line breaks turned into spaces, and the cell capped at 80 chars.
		StringAssert.Contains(Output, "First line Second line " + new string('x', 54) + "...");
		Assert.IsFalse(Output.Contains(new string('x', 55), StringComparison.Ordinal), "table cell should be shortened");

		capturedOut.GetStringBuilder().Clear();
		await new TestableListFailuresOptions { Bare = true }.RunAsync();

		var bareLine = Output.TrimEnd('\r', '\n');
		Assert.IsFalse(bareLine.Contains('\r'), "bare record should stay on one line");
		Assert.IsFalse(bareLine.Contains('\n'), "bare record should stay on one line");
		var fields = bareLine.Split('\t');
		Assert.AreEqual(7, fields.Length);
		Assert.AreEqual("First line Second line " + new string('x', 200), fields[3]);
	}

	[TestMethod]
	public async Task A_listing_that_cannot_read_the_database_fails_instead_of_claiming_there_are_no_failures()
	{
		Configuration.Instance.PostgresqlConnectionString
			= "Host=/no-such-socket;Database=nope;Username=nobody;Password=nothing;Timeout=1;Command Timeout=1";

		await new TestableListFailuresOptions().RunAsync();

		Assert.AreEqual((int)ExitCode.RunTimeError, Environment.ExitCode);
		StringAssert.Contains(ErrorOutput, "Could not read download failures");
		Assert.IsFalse(Output.Contains("No failed downloads", StringComparison.Ordinal));
	}

	[TestMethod]
	public void List_failures_verb_parses_with_and_without_bare()
	{
		using var error = new StringWriter();

		var plain = Program.ParseInvocation(["list-failures"], error);
		Assert.IsNull(plain.ExitCode);
		var options = plain.Result?.Value as ListFailuresOptions;
		Assert.IsNotNull(options);
		Assert.IsFalse(options.Bare);

		var bare = Program.ParseInvocation(["list-failures", "-b"], error);
		Assert.IsTrue(((ListFailuresOptions)bare.Result!.Value!).Bare);
	}

	[TestMethod]
	public void List_failures_help_describes_the_bare_columns()
	{
		using var error = new StringWriter();

		var outcome = Program.ParseInvocation(["list-failures", "--help"], error);

		Assert.AreEqual(ExitCode.ProcessCompletedSuccessfully, outcome.ExitCode);
		StringAssert.Contains(error.ToString(), "--bare");
		StringAssert.Contains(error.ToString(), "tab-separated values without table borders");
		StringAssert.Contains(error.ToString(), "last failed, retry after");
	}

	private sealed class TestableListFailuresOptions : ListFailuresOptions
	{
		public Task RunAsync() => ProcessAsync();
	}
}