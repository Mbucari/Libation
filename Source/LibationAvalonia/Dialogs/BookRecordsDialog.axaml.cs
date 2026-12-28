using ApplicationServices;
using AudibleApi.Common;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using DataLayer;
using FileLiberator;
using LibationFileManager;
using LibationUiBase;
using LibationUiBase.Forms;
using ReactiveUI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using LibationUiBase.Resources;

namespace LibationAvalonia.Dialogs;

public partial class BookRecordsDialog : DialogWindow
{
	public DataGridCollectionView DataGridCollectionView { get; }
	private readonly AvaloniaList<BookRecordEntry> bookRecordEntries = new();
	private readonly LibraryBook libraryBook;
	public BookRecordsDialog()
	{
		InitializeComponent();
		libraryBook = MockLibraryBook.CreateBook();

		if (Design.IsDesignMode)
		{
			bookRecordEntries.Add(new BookRecordEntry(new Clip(DateTimeOffset.Now.AddHours(1), TimeSpan.FromHours(6.8667), "xxxxxxx", DateTimeOffset.Now.AddHours(1), TimeSpan.FromHours(6.8668), "Note 2", "title 2")));
			bookRecordEntries.Add(new BookRecordEntry(new Clip(DateTimeOffset.Now, TimeSpan.FromHours(4.5667), "xxxxxxx", DateTimeOffset.Now, TimeSpan.FromHours(4.5668), "Note", "title")));
		}

		DataGridCollectionView = new DataGridCollectionView(bookRecordEntries);
		DataContext = this;
	}

	public BookRecordsDialog(LibraryBook libraryBook) : this()
	{
		this.libraryBook = libraryBook;
		Title = string.Format(Strings.BookRecordsDialog_ClipsAndBookmarks, libraryBook.Book.TitleWithSubtitle);

		Loaded += BookRecordsDialog_Loaded;
	}

	private async void BookRecordsDialog_Loaded(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		try
		{
			var api = await libraryBook.GetApiAsync();
			var records = await api.GetRecordsAsync(libraryBook.Book.AudibleProductId);

			bookRecordEntries.AddRange(records.Select(r => new BookRecordEntry(r)));
		}
		catch (Exception ex)
		{
			Serilog.Log.Error(ex, "Failed to retrieve records for {libraryBook}", libraryBook);
		}
	}

	#region Buttons

	private async Task setControlEnabled(object control, bool enabled)
	{
		if (control is InputElement c)
			await Dispatcher.UIThread.InvokeAsync(() => c.IsEnabled = enabled);
	}
	public async void ExportChecked_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		await setControlEnabled(sender, false);
		await saveRecords(bookRecordEntries.Where(r => r.IsChecked).Select(r => r.Record));
		await setControlEnabled(sender, true);
	}
	public async void ExportAll_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		await setControlEnabled(sender, false);
		await saveRecords(bookRecordEntries.Select(r => r.Record));
		await setControlEnabled(sender, true);
	}

	public void CheckAll()
	{
		foreach (var record in bookRecordEntries)
			record.IsChecked = true;
	}
	public void UncheckAll()
	{
		foreach (var record in bookRecordEntries)
			record.IsChecked = false;
	}
	public async void DeleteChecked_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		var records = bookRecordEntries.Where(r => r.IsChecked).Select(r => r.Record).ToList();

		if (!records.Any()) return;

		await setControlEnabled(sender, false);

		bool success = false;
		try
		{
			var api = await libraryBook.GetApiAsync();
			success = await api.DeleteRecordsAsync(libraryBook.Book.AudibleProductId, records);
			records = await api.GetRecordsAsync(libraryBook.Book.AudibleProductId);

			var removed = bookRecordEntries.ExceptBy(records, r => r.Record).ToList();

			foreach (var r in removed)
				bookRecordEntries.Remove(r);
		}
		catch (Exception ex)
		{
			Serilog.Log.Error(ex, ex.Message);
		}
		finally { await setControlEnabled(sender, true); }

		if (!success)
			await MessageBox.Show(this, string.Format(Strings.BookRecordsDialog_LibationWasUnableToDeleteThe, records.Count), Strings.BookRecordsDialog_DeletionFailed, MessageBoxButtons.OK, MessageBoxIcon.Error);
	}

	public async void ReloadAll_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		await setControlEnabled(sender, false);
		try
		{
			var api = await libraryBook.GetApiAsync();
			var records = await api.GetRecordsAsync(libraryBook.Book.AudibleProductId);

			bookRecordEntries.Clear();
			bookRecordEntries.AddRange(records.Select(r => new BookRecordEntry(r)));
		}
		catch (Exception ex)
		{
			Serilog.Log.Error(ex, ex.Message);
			await MessageBox.Show(this, Strings.BookRecordsDialog_LibationWasUnableToReloadRecords, Strings.BookRecordsDialog_ReloadFailed, MessageBoxButtons.OK, MessageBoxIcon.Error);
		}
		finally { await setControlEnabled(sender, true); }
	}

	#endregion

	private async Task saveRecords(IEnumerable<IRecord> records)
	{
		if (!records.Any()) return;

		try
		{
			var config = Configuration.Instance;
			var defaultFormat = BookRecordsExportDefaults.GetDefaultFormat(config);
			var defaultDirectory = await Task.Run(() => BookRecordsExportDefaults.GetDefaultDirectory(libraryBook, config));
			var startLocation = defaultDirectory is null ? null : await StorageProvider.TryGetFolderFromPathAsync(defaultDirectory);

			var xlsxFileType = new FilePickerFileType(Strings.BookRecordsDialog_ExcelWorkbookXlsx)
			{
				Patterns = new[] { "*.xlsx" },
				AppleUniformTypeIdentifiers = new[] { "org.openxmlformats.spreadsheetml.sheet" }
			};
			var csvFileType = new FilePickerFileType(Strings.BookRecordsDialog_CSVFilesCsv)
			{
				Patterns = new[] { "*.csv" },
				AppleUniformTypeIdentifiers = new[] { "public.comma-separated-values-text" }
			};
			var jsonFileType = new FilePickerFileType(Strings.BookRecordsDialog_JSONFilesJson)
			{
				Patterns = new[] { "*.json" },
				AppleUniformTypeIdentifiers = new[] { "public.json" }
			};
			var allFilesFileType = new FilePickerFileType(Strings.BookRecordsDialog_AllFiles) { Patterns = new[] { "*.*" } };

			var defaultFileType = defaultFormat switch
			{
				Configuration.ClipBookmarkFormat.Xlsx => xlsxFileType,
				Configuration.ClipBookmarkFormat.CSV => csvFileType,
				Configuration.ClipBookmarkFormat.Json => jsonFileType,
				_ => xlsxFileType
			};

			var suggestedFileName = BookRecordsExportDefaults.GetSuggestedFileName(libraryBook, defaultFormat, config);
			var saveFileDialog =
			await Dispatcher.UIThread.InvokeAsync(() => new FilePickerSaveOptions
			{
				Title = Strings.BookRecordsDialog_WhereToExportBookRecords,
				SuggestedFileName = suggestedFileName,
				SuggestedStartLocation = startLocation,
				DefaultExtension = BookRecordsExportDefaults.GetExtension(defaultFormat),
				SuggestedFileType = defaultFileType,
				ShowOverwritePrompt = true,
				FileTypeChoices = new[] { xlsxFileType, csvFileType, jsonFileType, allFilesFileType }
			});

			var result = await StorageProvider.SaveFilePickerWithResultAsync(saveFileDialog);
			if (result.File?.TryGetLocalPath() is not string selectedPath) return;

			var pickedFormat = result.SelectedFileType?.Patterns?.FirstOrDefault() is string pattern
				? BookRecordsExportDefaults.GetFormat(pattern) ?? defaultFormat
				: defaultFormat;
			var (selectedFile, format) = BookRecordsExportDefaults.ResolveTarget(selectedPath, suggestedFileName, pickedFormat, canRename: !Configuration.IsFlatpakPortalPath(selectedPath));

			// The dialog did not ask about this name.
			if (selectedFile != selectedPath && System.IO.File.Exists(selectedFile)
				&& await MessageBox.Show(this, string.Format(Strings.BookRecordsDialog_ThisFileAlreadyExistsReplaceIt, selectedFile), Strings.BookRecordsDialog_ReplaceFile, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
				return;

			switch (format)
			{
				case Configuration.ClipBookmarkFormat.Xlsx:
				default:
					await Task.Run(() => RecordExporter.ToXlsx(selectedFile, records));
					break;
				case Configuration.ClipBookmarkFormat.CSV:
					await Task.Run(() => RecordExporter.ToCsv(selectedFile, records));
					break;
				case Configuration.ClipBookmarkFormat.Json:
					await Task.Run(() => RecordExporter.ToJson(selectedFile, libraryBook, records));
					break;
			}
		}
		catch (Exception ex)
		{
			await MessageBox.ShowAdminAlert(this, Strings.BookRecordsDialog_ErrorAttemptingToExportYourLibrary, Strings.BookRecordsDialog_ErrorExporting, ex);
		}
	}

	#region DataGrid Bindings

	public class BookRecordEntry : ViewModels.ViewModelBase
	{
		private const string DateFormat = "yyyy-MM-dd HH\\:mm";
		public IRecord Record { get; }
		public bool IsChecked { get => field; set => this.RaiseAndSetIfChanged(ref field, value); }
		public string Type => Record.GetType().Name;
		public string Start => formatTimeSpan(Record.Start);
		public string Created => Record.Created.ToString(DateFormat);
		public string Modified => Record is IAnnotation annotation ? annotation.Created.ToString(DateFormat) : string.Empty;
		public string End => Record is IRangeAnnotation range ? formatTimeSpan(range.End) : string.Empty;
		public string Note => (Record as IRangeAnnotation)?.Text ?? string.Empty;
		public string Title => (Record as Clip)?.Title ?? string.Empty;
		public BookRecordEntry(IRecord record) => Record = record;

		private static string formatTimeSpan(TimeSpan timeSpan)
		{
			int h = (int)timeSpan.TotalHours;
			int m = timeSpan.Minutes;
			int s = timeSpan.Seconds;
			int ms = timeSpan.Milliseconds;

			return ms == 0 ? $"{h:d2}:{m:d2}:{s:d2}" : $"{h:d2}:{m:d2}:{s:d2}.{ms:d3}";
		}
	}

	#endregion
}
