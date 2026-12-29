using ApplicationServices;
using DataLayer;
using Dinah.Core.ErrorHandling;
using FileLiberator;
using LibationFileManager;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace LibationCli.Tests;

/// <summary>A script can only tell that a book failed from the exit code, so one failed book must change it.</summary>
[TestClass]
[DoNotParallelize]
public class FailedBookExitCodeTests
{
	private const string GoodBook = "B0GOODBOOK";
	private const string BadBook = "B0BADBOOK1";

	private string tempLibationFiles = string.Empty;
	private int originalExitCode;

	[TestInitialize]
	public void Initialize()
	{
		tempLibationFiles = Path.Combine(Path.GetTempPath(), $"libation-exit-code-tests-{Guid.NewGuid():N}");
		Directory.CreateDirectory(tempLibationFiles);
		Environment.SetEnvironmentVariable(LibationFiles.LIBATION_FILES_DIR, tempLibationFiles);
		MigratedDatabase.CreateIn(tempLibationFiles);
		Configuration.CreateMockInstance();
		SeedLibrary(BadBook, GoodBook);

		originalExitCode = Environment.ExitCode;
		Environment.ExitCode = 0;
	}

	[TestCleanup]
	public void Cleanup()
	{
		Environment.ExitCode = originalExitCode;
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

	[TestMethod]
	public async Task A_book_that_reports_an_error_fails_the_run()
		=> Assert.AreEqual(ExitCode.RunTimeError, await RunAsync(() => new StatusHandler { "Decrypt failed" }));

	[TestMethod]
	public async Task A_book_that_throws_fails_the_run()
		=> Assert.AreEqual(ExitCode.RunTimeError, await RunAsync(() => throw new IOException("Disk error")));

	[TestMethod]
	public async Task A_named_book_missing_from_the_library_fails_the_run()
		=> Assert.AreEqual(ExitCode.RunTimeError, await RunAsync(() => new StatusHandler(), GoodBook, "B0NOTHERE1"));

	[TestMethod]
	public async Task A_run_without_failures_succeeds()
		=> Assert.AreEqual(ExitCode.ProcessCompletedSuccessfully, await RunAsync(() => new StatusHandler()));

	[TestMethod]
	public async Task A_named_book_with_nothing_to_do_succeeds()
	{
		var processable = new FakeProcessable { Configuration = Configuration.Instance, BadBookResult = () => throw new IOException(), IsValid = false };
		await new TestableRun { Asins = [BadBook] }.Go(processable);
		Assert.AreEqual(ExitCode.ProcessCompletedSuccessfully, (ExitCode)Environment.ExitCode);
	}

	/// <summary>The upload verb reports failures in its summary and is documented to exit 0 regardless.</summary>
	[TestMethod]
	public async Task An_upload_run_succeeds_even_when_a_named_book_is_skipped()
	{
		var config = Configuration.Instance;
		config.Books = tempLibationFiles;
		config.AudiobookshelfEnabled = true;
		config.AudiobookshelfServerUrl = "http://localhost:13378";
		config.AudiobookshelfApiToken = "token";
		config.AudiobookshelfLibraryId = "library";
		config.AudiobookshelfFolderId = "folder";

		// Neither reaches the server: one title is not liberated and the other is not in the library.
		await new UploadRun { Asins = [GoodBook, "B0NOTHERE1"] }.Go();

		Assert.AreEqual(ExitCode.ProcessCompletedSuccessfully, (ExitCode)Environment.ExitCode);
	}

	private static async Task<ExitCode> RunAsync(Func<StatusHandler> badBookResult, params string[] asins)
	{
		var processable = new FakeProcessable { Configuration = Configuration.Instance, BadBookResult = badBookResult };
		await new TestableRun { Asins = asins }.Go(processable);
		return (ExitCode)Environment.ExitCode;
	}

	private static void SeedLibrary(params string[] asins)
	{
		var author = new Contributor("Test Author");
		var narrator = new Contributor("Test Narrator");

		using var context = DbContexts.GetContext();
		context.LibraryBooks.AddRange(asins.Select(asin => new LibraryBook(
			new Book(new AudibleProductId(asin), asin, "", "", 600, ContentType.Product, [author], [narrator], "us"),
			new DateTime(2026, 1, 1),
			"test-account")));
		context.SaveChanges();
	}

	private sealed class FakeProcessable : Processable
	{
		public required Func<StatusHandler> BadBookResult { get; init; }
		public bool IsValid { get; init; } = true;
		public override string Name => nameof(FakeProcessable);
		public override bool Validate(LibraryBook libraryBook) => IsValid;
		public override Task<StatusHandler> ProcessAsync(LibraryBook libraryBook)
			=> Task.FromResult(libraryBook.Book.AudibleProductId == BadBook ? BadBookResult() : new StatusHandler());
	}

	private sealed class TestableRun : ProcessableOptionsBase
	{
		protected override Task ProcessAsync() => Task.CompletedTask;
		public Task Go(Processable processable) => RunAsync(processable);
	}

	private sealed class UploadRun : AbsUploadOptions
	{
		public Task Go() => ProcessAsync();
	}
}
