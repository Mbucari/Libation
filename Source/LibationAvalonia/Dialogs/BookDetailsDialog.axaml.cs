using ApplicationServices;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using DataLayer;
using Dinah.Core;
using LibationAvalonia.Controls;
using LibationAvalonia.ViewModels;
using LibationFileManager;
using LibationUiBase.GridView;
using ReactiveUI;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using LibationUiBase.Resources;

namespace LibationAvalonia.Dialogs;

public partial class BookDetailsDialog : DialogWindow
{
	private BookDetailsDialogViewModel? _viewModel;
	/// <summary>The grid row being edited. Its <see cref="GridEntry.LibraryBook"/> can be replaced while this dialog is open.</summary>
	public LibraryBookEntry? Entry
	{
		get => field;
		set
		{
			field = value;
			LibraryBook = field?.LibraryBook;
		}
	}
	private LibraryBook? LibraryBook
	{
		get => field;
		set
		{
			field = value;
			Title = field?.Book.TitleWithSubtitle;
			if (field is not null)
				DataContext = _viewModel = new BookDetailsDialogViewModel(field);
		}
	}

	// Null when the user left the value alone. A download can finish while this dialog is open, and saving the
	// values it opened with would undo that.
	public string? NewTags => _viewModel is { } vm && vm.Tags != vm.OriginalTags ? vm.Tags : null;
	public LiberatedStatus? BookLiberatedStatus => _viewModel is { } vm && vm.BookLiberatedSelectedItem != vm.OriginalBookItem ? vm.BookLiberatedSelectedItem?.Status : null;
	public LiberatedStatus? PdfLiberatedStatus => _viewModel is { } vm && vm.PdfLiberatedSelectedItem != vm.OriginalPdfItem ? vm.PdfLiberatedSelectedItem?.Status : null;

	public BookDetailsDialog()
	{
		InitializeComponent();
		ControlToFocusOnShow = tagsTbox;

		if (Design.IsDesignMode)
		{
			MainVM.Configure_NonUI();
			LibraryBook
				= MockLibraryBook
				.CreateBook(isSpatial: true)
				.AddAuthor("Author 2")
				.AddNarrator("Narrator 2")
				.AddSeries("Series Name", 1)
				.AddCategoryLadder("Parent", "Child Category")
				.AddCategoryLadder("Parent", "Child Category 2")
				.WithBookStatus(LiberatedStatus.NotLiberated)
				.WithPdfStatus(LiberatedStatus.Liberated);
		}
	}
	public BookDetailsDialog(LibraryBookEntry entry) : this()
	{
		Entry = entry;
	}

	protected override async Task SaveAndCloseAsync()
	{
		if (Entry is not null)
			await Entry.LibraryBook.UpdateUserDefinedItemAsync(NewTags, BookLiberatedStatus, PdfLiberatedStatus);
		await base.SaveAndCloseAsync();
	}

	public void BookStatus_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (sender is not WheelComboBox { SelectedItem: liberatedComboBoxItem { Status: LiberatedStatus.Error } } &&
			_viewModel?.BookLiberatedItems.SingleOrDefault(s => s.Status == LiberatedStatus.Error) is liberatedComboBoxItem errorItem)
		{
			_viewModel.BookLiberatedItems.Remove(errorItem);
		}
	}

	public async void SaveButton_Clicked(object sender, Avalonia.Interactivity.RoutedEventArgs e)
		=> await SaveAndCloseAsync();
	public class liberatedComboBoxItem
	{
		public LiberatedStatus Status { get; set; }
		public string? Text { get; set; }
		public override string? ToString() => Text;
	}

	public class BookDetailsDialogViewModel : ViewModelBase
	{
		public Bitmap Cover { get; set; }
		public string DetailsText { get; set; }
		public string Tags { get; set; }
		public string OriginalTags { get; }
		public bool IsSpatial { get; }

		public bool HasPDF => PdfLiberatedItems?.Count > 0;
		public AvaloniaList<liberatedComboBoxItem> BookLiberatedItems { get; } = new();
		public List<liberatedComboBoxItem> PdfLiberatedItems { get; } = new();
		public liberatedComboBoxItem? PdfLiberatedSelectedItem { get; set; }
		public liberatedComboBoxItem? BookLiberatedSelectedItem { get; set; }
		public liberatedComboBoxItem? OriginalPdfItem { get; }
		public liberatedComboBoxItem? OriginalBookItem { get; }
		public ICommand OpenInAudibleCommand { get; }

		public BookDetailsDialogViewModel(LibraryBook libraryBook)
		{
			var Book = libraryBook.Book;

			var locale = AudibleApi.Localization.Get(libraryBook.Book.Locale);
			var link = $"https://www.audible.{locale.TopDomain}/pd/{libraryBook.Book.AudibleProductId}";
			OpenInAudibleCommand = ReactiveCommand.Create(() => Go.To.Url(link));
			IsSpatial = libraryBook.Book.IsSpatial;

			//init tags
			Tags = OriginalTags = libraryBook.Book.UserDefinedItem.Tags;

			//init cover image
			byte[]? picture = libraryBook.Book.PictureId is not string picId ? null
				: PictureStorage.GetPictureSynchronously(new PictureDefinition(picId, PictureSize._80x80));
			Cover = AvaloniaUtils.TryLoadImageOrDefault(picture, PictureSize._80x80);

			var title = string.IsNullOrEmpty(Book.Subtitle) ? Book.Title : $"{Book.Title}\r\n        {Book.Subtitle}";

			//init book details
			var length = Book.LengthInMinutes == 0 ? "" : string.Format(Strings.BookDetailsDialog_HrMin, Book.LengthInMinutes / 60, Book.LengthInMinutes % 60);
			DetailsText = string.Format(
				Strings.BookDetailsDialog_Details,
				title,
				Book.AuthorNames,
				Book.NarratorNames,
				length,
				string.Join(", ", Book.LowestCategoryNames()),
				libraryBook.DateAdded,
				Book.Language,
				Book.AudibleProductId);

			var seriesNames = libraryBook.Book.SeriesNames();
			if (!string.IsNullOrWhiteSpace(seriesNames))
				DetailsText += string.Format(Strings.BookDetailsDialog_Series, seriesNames);

			var bookRating = libraryBook.Book.Rating?.ToStarString();
			if (!string.IsNullOrWhiteSpace(bookRating))
				DetailsText += string.Format(Strings.BookDetailsDialog_BookRating, bookRating);

			var myRating = libraryBook.Book.UserDefinedItem.Rating?.ToStarString();
			if (!string.IsNullOrWhiteSpace(myRating))
				DetailsText += string.Format(Strings.BookDetailsDialog_MyRating, myRating);


			//init book status
			{
				var status = libraryBook.Book.UserDefinedItem.BookStatus;

				BookLiberatedItems.Add(new() { Status = LiberatedStatus.Liberated, Text = Strings.BookDetailsDialog_Downloaded });
				BookLiberatedItems.Add(new() { Status = LiberatedStatus.NotLiberated, Text = Strings.BookDetailsDialog_DownloadPending });

				if (status == LiberatedStatus.Error)
					BookLiberatedItems.Add(new() { Status = LiberatedStatus.Error, Text = Strings.BookDetailsDialog_Error });

				BookLiberatedSelectedItem = OriginalBookItem = BookLiberatedItems.SingleOrDefault(s => s.Status == status);
			}

			//init pdf status
			{
				var status = libraryBook.Book.UserDefinedItem.PdfStatus;

				if (status is not null)
				{
					PdfLiberatedItems.Add(new() { Status = LiberatedStatus.Liberated, Text = Strings.BookDetailsDialog_Downloaded });
					PdfLiberatedItems.Add(new() { Status = LiberatedStatus.NotLiberated, Text = Strings.BookDetailsDialog_DownloadPending });

					PdfLiberatedSelectedItem = OriginalPdfItem = PdfLiberatedItems.SingleOrDefault(s => s.Status == status);
				}
			}
		}
	}
}
