using DataLayer;
using LibationFileManager;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;

namespace FileLiberator.Tests;

/// <summary>
/// Which titles each liberation step selects out of a library. Reported in issue #1947: the CLI had never
/// downloaded PDFs. The cause is here - the audiobook step selects on audio alone, so a title that needs
/// nothing but its PDF is not in the set a plain run iterates.
/// </summary>
[TestClass]
public class PdfBackFillSelectionTests
{
	private static LibraryBook Book(string title, LiberatedStatus bookStatus, LiberatedStatus? pdfStatus, bool hasSupplement = true)
	{
		var libraryBook = MockLibraryBook.CreateBook(title: title, subtitle: "", bookStatus: bookStatus);
		libraryBook.WithPdfStatus(pdfStatus ?? LiberatedStatus.NotLiberated);

		if (hasSupplement)
			libraryBook.Book.SetSupplementDownloadUrl("https://example.com/supplement.pdf");

		return libraryBook;
	}

	private static LibraryBook[] Library() =>
	[
		Book("Needs Audio And Pdf", LiberatedStatus.NotLiberated, LiberatedStatus.NotLiberated),
		Book("Needs Only Its Pdf", LiberatedStatus.Liberated, LiberatedStatus.NotLiberated),
		Book("Needs Nothing", LiberatedStatus.Liberated, LiberatedStatus.Liberated),
		Book("Has No Supplement", LiberatedStatus.Liberated, LiberatedStatus.NotLiberated, hasSupplement: false),
		Book("Pdf Written Off", LiberatedStatus.Liberated, LiberatedStatus.Error),
		Book("Audiobook Written Off", LiberatedStatus.Error, LiberatedStatus.Liberated),
	];

	private static string[] Selected<T>(LibraryBook[] library) where T : Processable, IProcessable<T>
		=> [.. T.Create(Configuration.CreateMockInstance())
			.GetValidLibraryBooks(library)
			.Select(lb => lb.Book.Title)];

	[TestCleanup]
	public void Cleanup() => Configuration.RestoreSingletonInstance();

	[TestMethod]
	public void The_audiobook_step_passes_over_a_title_that_needs_only_its_pdf()
	{
		// Not a bug in itself: this step has nothing to do for such a title. The bug was that a plain
		// liberate run iterated only this set, so nothing else got a look at it either.
		CollectionAssert.AreEqual(new[] { "Needs Audio And Pdf" }, Selected<DownloadDecryptBook>(Library()));
	}

	[TestMethod]
	public void The_pdf_step_selects_every_title_missing_a_pdf_it_can_fetch()
	{
		// Error means "don't retry" for either half. The audiobook step has always honoured it through
		// AudioExists; the PDF step selected on PdfExists, which does not, so it asked Audible again every run.
		CollectionAssert.AreEqual(
			new[] { "Needs Audio And Pdf", "Needs Only Its Pdf" },
			Selected<DownloadPdf>(Library()));
	}
}
