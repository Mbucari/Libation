using DataLayer;
using FileLiberator;
using FileManager;
using LibationFileManager;
using LibationUiBase.Resources;

namespace LibationUiBase;

/// <summary>
/// Defaults for the manual Clips and Bookmarks export dialog in both frontends. They mirror the
/// automatic clips/bookmarks download: start in the book's own folder and, when that download is on, use
/// its format (issue #1396).
/// </summary>
public static class BookRecordsExportDefaults
{
	/// <summary>Formats in the order both export dialogs list them.</summary>
	public static IReadOnlyList<Configuration.ClipBookmarkFormat> Formats { get; } =
	[
		Configuration.ClipBookmarkFormat.Xlsx,
		Configuration.ClipBookmarkFormat.CSV,
		Configuration.ClipBookmarkFormat.Json,
	];

	/// <summary>
	/// The format the automatic download uses, or Excel when that download is off. The stored format is not in use
	/// then, and it is CSV for everyone who never picked one.
	/// </summary>
	public static Configuration.ClipBookmarkFormat GetDefaultFormat(Configuration config)
		=> config.DownloadClipsBookmarks ? config.ClipsBookmarksFileFormat : Configuration.ClipBookmarkFormat.Xlsx;

	/// <summary>The format that matches the extension of the chosen file, or null for any other extension.</summary>
	public static Configuration.ClipBookmarkFormat? GetFormat(string filePath)
		=> System.IO.Path.GetExtension(filePath).ToLowerInvariant() switch
		{
			".xlsx" => Configuration.ClipBookmarkFormat.Xlsx,
			".csv" => Configuration.ClipBookmarkFormat.CSV,
			".json" => Configuration.ClipBookmarkFormat.Json,
			_ => null
		};

	/// <summary>
	/// File name to suggest, with its extension. On Linux an extension is otherwise added after the dialog has asked
	/// about replacing an existing file, and not at all when the title contains a dot, as in "Vol. 2".
	/// Characters a file name can't have, like the colon before a subtitle on Windows, are replaced as in the book's files.
	/// </summary>
	public static string GetSuggestedFileName(LibraryBook libraryBook, Configuration.ClipBookmarkFormat format, Configuration config)
		=> string.Format(Strings.BookRecordsDialog_Records, config.ReplacementCharacters.ReplaceFilenameChars(libraryBook.Book.TitleWithSubtitle)) + $".{GetExtension(format)}";

	/// <summary>
	/// The file to write and its format, for save dialogs that don't change the extension when another format is picked.
	/// A typed .xlsx, .csv or .json wins. Otherwise the file gets the extension of the format picked in the dialog.
	/// </summary>
	/// <param name="canRename">False when only the exact file the user chose may be written.</param>
	public static (string FilePath, Configuration.ClipBookmarkFormat Format) ResolveTarget(string selectedPath, string suggestedFileName, Configuration.ClipBookmarkFormat pickedFormat, bool canRename)
	{
		var formatOfName = GetFormat(selectedPath);
		// The extension of an unchanged suggestion is ours, so it doesn't say what the user wants.
		var isUnchangedSuggestion = System.IO.Path.GetFileName(selectedPath) == suggestedFileName;
		if (formatOfName is { } format && (format == pickedFormat || !isUnchangedSuggestion || !canRename))
			return (selectedPath, format);
		if (!canRename)
			return (selectedPath, pickedFormat);

		var extension = "." + GetExtension(pickedFormat);
		return (formatOfName is null ? selectedPath + extension : System.IO.Path.ChangeExtension(selectedPath, extension), pickedFormat);
	}

	/// <summary>File extension for a clips/bookmarks format, without the leading dot.</summary>
	public static string GetExtension(Configuration.ClipBookmarkFormat format) => format switch
	{
		Configuration.ClipBookmarkFormat.Xlsx => "xlsx",
		Configuration.ClipBookmarkFormat.CSV => "csv",
		Configuration.ClipBookmarkFormat.Json => "json",
		_ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unsupported clips and bookmarks format")
	};

	/// <summary>1-based WinForms SaveFileDialog.FilterIndex for the format, following <see cref="Formats"/>.</summary>
	public static int GetFilterIndex(Configuration.ClipBookmarkFormat format)
	{
		var index = Formats.ToList().IndexOf(format);
		if (index < 0)
			throw new ArgumentOutOfRangeException(nameof(format), format, "Unsupported clips and bookmarks format");
		return index + 1;
	}

	/// <summary>
	/// Folder the export dialog should open in: the folder that holds the book's audio file, or else the
	/// folder the current naming template gives it. A book that has not been downloaded yet falls back
	/// to the Books directory, or null to leave the dialog's own default when Books is not set.
	/// </summary>
	public static string? GetDefaultDirectory(LibraryBook libraryBook, Configuration? config = null)
	{
		config ??= Configuration.Instance;

		string? bookDirectory = null;
		try
		{
			// The audio file may be somewhere else than the current template says, if the template changed or the book was moved.
			bookDirectory
				= FolderPickerInitialPath.GetExistingDirectoryOrNull(System.IO.Path.GetDirectoryName(AudibleFileStorage.Audio.GetPath(libraryBook.Book.AudibleProductId)))
				?? FolderPickerInitialPath.GetExistingDirectoryOrNull(AudibleFileStorage.Audio.GetDestinationDirectory(libraryBook, config));
		}
		catch (Exception ex)
		{
			Serilog.Log.Logger.Warning(ex, "Could not determine the clips and bookmarks directory for {Book}", libraryBook.Book.TitleWithSubtitle);
		}

		return bookDirectory ?? FolderPickerInitialPath.GetExistingDirectoryOrNull(config.Books?.Path);
	}
}