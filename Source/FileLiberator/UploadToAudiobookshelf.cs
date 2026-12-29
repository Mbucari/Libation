using ApplicationServices;
using DataLayer;
using Dinah.Core.ErrorHandling;
using FileManager.Resources;
using FileManager;
using LibationFileManager;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace FileLiberator;

public class UploadToAudiobookshelf : Processable, IProcessable<UploadToAudiobookshelf>
{
	internal enum UploadFailureKind { Cancellation, Network, Other }

	public override string Name => CoreStrings.Step_UploadToAudiobookshelf;

	public enum UploadOutcome { Uploaded, AlreadyExists, NoFilesFound, Failed, Cancelled }

	public sealed class UploadOutcomeEventArgs(UploadOutcome outcome, string message) : EventArgs
	{
		public UploadOutcome Outcome { get; } = outcome;
		public string Message { get; } = message;
	}

	/// <summary>
	/// Raised exactly once per processed book, classifying what happened and why.
	/// <para/>
	/// Upload failures are reported here rather than through the returned <see cref="StatusHandler"/>.
	/// A non-success StatusHandler marks the book as a bad book: the GUI process queue breaks its step
	/// loop and raises the Abort/Retry/Ignore dialog. Uploading is a courtesy step layered onto
	/// liberation and must never fail the book, so <see cref="ProcessAsync"/> always reports success.
	/// </summary>
	public event EventHandler<UploadOutcomeEventArgs>? OutcomeDetermined;

	private void OnOutcomeDetermined(UploadOutcome outcome, string message)
		=> OutcomeDetermined?.Invoke(this, new UploadOutcomeEventArgs(outcome, message));

	private CancellationTokenSource? CancellationTokenSource { get; set; }
	private volatile bool cancelRequested;

	/// <summary>
	/// Stops an upload in progress. Safe to call before processing starts or after it has finished:
	/// the request flag is picked up when the upload begins, and the upload's own token is cancelled
	/// once it is running.
	/// </summary>
	public async Task CancelAsync()
	{
		cancelRequested = true;

		var cts = CancellationTokenSource;
		if (cts is null)
			return;

		try
		{
			await cts.CancelAsync();
		}
		catch (ObjectDisposedException)
		{
			// The upload finished while cancellation was being requested.
		}
	}

	public override bool Validate(LibraryBook libraryBook)
	{
		if (!Configuration.AudiobookshelfEnabled)
			return false;

		if (string.IsNullOrWhiteSpace(Configuration.AudiobookshelfServerUrl)
			|| string.IsNullOrWhiteSpace(Configuration.AudiobookshelfApiToken)
			|| string.IsNullOrWhiteSpace(Configuration.AudiobookshelfLibraryId)
			|| string.IsNullOrWhiteSpace(Configuration.AudiobookshelfFolderId))
			return false;

		// Deliberately narrower than Book.AudioExists, which also accepts LiberatedStatus.Error.
		// An errored liberation may have left partial files; uploading those is worse than skipping.
		return libraryBook.Book.UserDefinedItem.BookStatus == LiberatedStatus.Liberated;
	}

	/// <summary>
	/// Same status rule as <see cref="Validate"/>, on its own so the GUI can decide which selected books
	/// are worth offering before it has a configured uploader to ask.
	/// </summary>
	public static bool IsUploadCandidate(LibraryBook libraryBook)
		=> libraryBook.Book.UserDefinedItem.BookStatus == LiberatedStatus.Liberated;

	/// <summary>
	/// The titles from a selection that can be uploaded from the copies already on disk: liberated only
	/// (an errored liberation may have left partial files), de-duplicated by product id, original order kept.
	/// </summary>
	public static LibraryBook[] GetUploadCandidates(IEnumerable<LibraryBook> libraryBooks)
		=> libraryBooks
			.Where(IsUploadCandidate)
			.DistinctBy(lb => lb.Book.AudibleProductId, StringComparer.OrdinalIgnoreCase)
			.ToArray();

	/// <summary>
	/// Describes everything missing from the Audiobookshelf settings, or an empty list when uploads can run.
	/// Shared by the CLI upload command and the GUI queue so both report an incomplete setup the same way.
	/// </summary>
	public static List<string> GetConfigurationErrors(Configuration config)
	{
		ArgumentNullException.ThrowIfNull(config);

		var errors = new List<string>();

		if (!config.AudiobookshelfEnabled)
			errors.Add(CoreStrings.Upload_TurnedOff);
		if (string.IsNullOrWhiteSpace(config.AudiobookshelfServerUrl))
			errors.Add(CoreStrings.Upload_NoServerUrl);
		if (string.IsNullOrWhiteSpace(config.AudiobookshelfApiToken))
			errors.Add(CoreStrings.Upload_NoApiToken);
		if (string.IsNullOrWhiteSpace(config.AudiobookshelfLibraryId))
			errors.Add(CoreStrings.Upload_NoLibrary);
		if (string.IsNullOrWhiteSpace(config.AudiobookshelfFolderId))
			errors.Add(CoreStrings.Upload_NoFolder);

		return errors;
	}

	public override async Task<StatusHandler> ProcessAsync(LibraryBook libraryBook)
	{
		OnBegin(libraryBook);
		var cts = new CancellationTokenSource();
		CancellationTokenSource = cts;
		var cancellationToken = cts.Token;
		try
		{
			if (cancelRequested)
				await cts.CancelAsync();
			cancellationToken.ThrowIfCancellationRequested();

			var files = GetFilesToUpload(libraryBook);
			if (files.Count == 0)
			{
				var message = CoreStrings.Upload_NoAudioFiles;
				OnStatusUpdate(message);
				Serilog.Log.Logger.Warning("No audio files found on disk to upload for {Book}", libraryBook.LogFriendly());
				OnOutcomeDetermined(UploadOutcome.NoFilesFound, message);
				return new StatusHandler();
			}

			OnStatusUpdate(string.Format(files.Count == 1 ? CoreStrings.Upload_UploadingOneFile : CoreStrings.Upload_UploadingFiles, files.Count));

			var title = libraryBook.Book.TitleWithSubtitle;
			var author = libraryBook.Book.AuthorNames;
			var series = libraryBook.Book.SeriesNames();

			var progress = new SynchronousProgress<(long bytesSent, long totalBytes)>(p =>
			{
				var progressPercent = p.totalBytes > 0 ? 100.0 * p.bytesSent / p.totalBytes : 100.0;
				OnStreamingProgressChanged(new Dinah.Core.Net.Http.DownloadProgress
				{
					ProgressPercentage = progressPercent,
					BytesReceived = p.bytesSent,
					TotalBytesToReceive = p.totalBytes
				});
			});

			var result = await AudiobookshelfApiService.UploadBookAsync(
				Configuration.AudiobookshelfServerUrl!,
				Configuration.AudiobookshelfApiToken!,
				Configuration.AudiobookshelfLibraryId!,
				Configuration.AudiobookshelfFolderId!,
				title,
				author,
				series,
				files,
				libraryBook.Book.AudibleProductId,
				progress,
				cancellationToken);
			cancellationToken.ThrowIfCancellationRequested();

			if (result == AudiobookshelfApiService.UploadResult.Success)
			{
				OnStreamingTimeRemaining(TimeSpan.Zero);
				var message = CoreStrings.Upload_Completed;
				OnStatusUpdate(message);
				OnOutcomeDetermined(UploadOutcome.Uploaded, message);
				return new StatusHandler();
			}
			else if (result == AudiobookshelfApiService.UploadResult.AlreadyExists)
			{
				var message = CoreStrings.Upload_AlreadyExists;
				OnStatusUpdate(message);
				Serilog.Log.Logger.Information("Book already exists on Audiobookshelf, skipping upload: {Book}", libraryBook.LogFriendly());
				OnOutcomeDetermined(UploadOutcome.AlreadyExists, message);
				return new StatusHandler();
			}
			else
			{
				OnStatusUpdate(CoreStrings.Upload_Failed);
				Serilog.Log.Logger.Error("Audiobookshelf upload failed for {Book}, but continuing as soft-failure", libraryBook.LogFriendly());
				// Soft-fail: log the error but do not mark the book as failed
				OnOutcomeDetermined(UploadOutcome.Failed, CoreStrings.Upload_FailedSeeLog);
				return new StatusHandler();
			}
		}
		catch (Exception) when (cancellationToken.IsCancellationRequested)
		{
			var message = CoreStrings.Upload_Cancelled;
			OnStatusUpdate(message);
			Serilog.Log.Logger.Information("Upload to Audiobookshelf cancelled for {Book}", libraryBook.LogFriendly());
			OnOutcomeDetermined(UploadOutcome.Cancelled, message);
			return new StatusHandler { "Cancelled" };
		}
		catch (Exception ex)
		{
			var message = FormatUploadFailure(ex);
			Serilog.Log.Logger.Error(ex, "Error uploading {Book} to Audiobookshelf; continuing as soft-failure", libraryBook.LogFriendly());
			OnStatusUpdate(message);
			// Soft-fail: log the error but do not mark the book as failed
			OnOutcomeDetermined(UploadOutcome.Failed, message);
			return new StatusHandler();
		}
		finally
		{
			OnCompleted(libraryBook);
			if (ReferenceEquals(CancellationTokenSource, cts))
				CancellationTokenSource = null;
			cts.Dispose();
		}
	}

	internal static UploadFailureKind ClassifyUploadFailure(Exception ex)
	{
		// Cancellation must win over a SocketException/HttpRequestException nested in a wrapper.
		if (ContainsException<OperationCanceledException>(ex))
			return UploadFailureKind.Cancellation;

		for (var current = ex; current is not null; current = current.InnerException)
		{
			if (current is SocketException socket
				&& IsConnectionSocketError(socket.SocketErrorCode))
				return UploadFailureKind.Network;

			if (current is HttpRequestException request
				&& IsConnectionHttpError(request.HttpRequestError))
				return UploadFailureKind.Network;

			if (current is HttpIOException http
				&& IsConnectionHttpError(http.HttpRequestError))
				return UploadFailureKind.Network;
		}

		return UploadFailureKind.Other;
	}

	internal static string FormatUploadFailure(Exception ex)
	{
		var format = ClassifyUploadFailure(ex) switch
		{
			UploadFailureKind.Cancellation => CoreStrings.Upload_CancelledOrTimedOut,
			UploadFailureKind.Network => CoreStrings.Upload_NetworkFailure,
			_ => CoreStrings.Upload_Failure
		};

		var detail = ex.GetBaseException().Message.ReplaceLineEndings(" ").Trim();
		return string.Format(format, detail);
	}

	private static bool ContainsException<T>(Exception ex) where T : Exception
	{
		for (var current = ex; current is not null; current = current.InnerException)
			if (current is T)
				return true;
		return false;
	}

	private static bool IsConnectionSocketError(SocketError error)
		=> error is SocketError.ConnectionAborted
			or SocketError.ConnectionRefused
			or SocketError.ConnectionReset
			or SocketError.HostDown
			or SocketError.HostNotFound
			or SocketError.HostUnreachable
			or SocketError.NetworkDown
			or SocketError.NetworkReset
			or SocketError.NetworkUnreachable
			or SocketError.NoData
			or SocketError.NotConnected
			or SocketError.NotInitialized
			or SocketError.Shutdown
			or SocketError.TimedOut
			or SocketError.TryAgain;

	private static bool IsConnectionHttpError(HttpRequestError error)
		=> error is HttpRequestError.ConnectionError
			or HttpRequestError.NameResolutionError
			or HttpRequestError.SecureConnectionError
			or HttpRequestError.ProxyTunnelError
			or HttpRequestError.ResponseEnded
			or HttpRequestError.HttpProtocolError
			or HttpRequestError.InvalidResponse;

	/// <summary>
	/// Resolves a book's audio files by both the path cache and a live scan of the Books directory.
	/// <para/>
	/// Must not use <see cref="FilePathCache"/> alone. A book can be liberated - and so pass
	/// <see cref="Validate"/>, which reads a database status - while having no cache entry at all.
	/// </summary>
	internal static List<string> GetAudioFilesOnDisk(string productId)
		=> AudibleFileStorage.Audio.GetPaths(productId)
		.Select(p => (string)p)
		.Where(File.Exists)
		.ToList();

	/// <summary>
	/// Composes the final upload payload from one preferred audio format, in deterministic order,
	/// followed by cover art and optional PDFs at most once.
	/// </summary>
	internal static List<string> BuildUploadFileList(IEnumerable<string> audioPaths, string? coverPath, IEnumerable<string>? pdfPaths = null)
	{
		var audioFiles = audioPaths
			.Where(p => !string.IsNullOrWhiteSpace(p))
			.Where(p => FileTypes.GetFileTypeFromPath(p) == FileType.Audio)
			.Distinct(StringComparer.Ordinal)
			.ToList();

		if (audioFiles.Count == 0)
			return [];

		var m4bFiles = audioFiles
			.Where(p => p.EndsWith(".m4b", StringComparison.OrdinalIgnoreCase))
			.ToList();
		var preferredAudioFiles = m4bFiles.Count > 0
			? m4bFiles
			: audioFiles.Any(p => p.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
				? audioFiles.Where(p => p.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)).ToList()
				: audioFiles;

		var files = preferredAudioFiles
			.OrderBy(p => p, StringComparer.Ordinal)
			.Where(p => !string.Equals(p, coverPath, StringComparison.Ordinal))
			.ToList();

		if (!string.IsNullOrWhiteSpace(coverPath))
			files.Add(coverPath);

		files.AddRange((pdfPaths ?? [])
			.Where(p => !string.IsNullOrWhiteSpace(p) && FileTypes.GetFileTypeFromPath(p) == FileType.PDF)
			.OrderBy(p => p, StringComparer.Ordinal));

		return files.Distinct(StringComparer.Ordinal).ToList();
	}

	internal List<string> GetFilesToUpload(LibraryBook libraryBook)
	{
		var audioFiles = GetAudioFilesOnDisk(libraryBook.Book.AudibleProductId);
		if (audioFiles.Count == 0)
			return [];

		var pdfFiles = Configuration.AudiobookshelfIncludePdfs
			? FilePathCache.GetFiles(libraryBook.Book.AudibleProductId)
				.Where(f => f.fileType == FileType.PDF)
				.Select(f => (string)f.path)
				.Where(File.Exists)
			: Enumerable.Empty<string>();

		return BuildUploadFileList(audioFiles, GetCoverArtPath(libraryBook, audioFiles.FirstOrDefault()), pdfFiles);
	}

	private static string? GetCoverArtPath(LibraryBook libraryBook, string? firstAudioFile)
	{
		if (firstAudioFile is null || Path.GetDirectoryName(firstAudioFile) is not string dir)
			return null;

		// Same naming as DownloadDecryptBook.DownloadCoverArt
		var expectedPath = AudibleFileStorage.Audio.GetCustomDirFilename(
			libraryBook,
			dir,
			".jpg",
			returnFirstExisting: true);

		return FindSavedCover(libraryBook.Book.AudibleProductId, expectedPath);
	}

	/// <summary>
	/// The cover recorded for this book when it was saved or, without a record, the one at
	/// <paramref name="expectedPath"/>. That path must contain the id: a template without it can give
	/// two books the same name, and a wrong cover is worse than none.
	/// </summary>
	internal static string? FindSavedCover(string productId, string expectedPath)
		=> FilePathCache.GetFiles(productId)
			.Select(f => (string)f.path)
			.Where(p => p.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
			.Concat(expectedPath.Contains(productId, StringComparison.OrdinalIgnoreCase) ? [expectedPath] : [])
			.FirstOrDefault(File.Exists);

	public static UploadToAudiobookshelf Create(Configuration config) => new() { Configuration = config };
	private UploadToAudiobookshelf() { }
}
