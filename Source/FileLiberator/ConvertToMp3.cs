using AAXClean;
using AAXClean.Codecs;
using DataLayer;
using Dinah.Core.ErrorHandling;
using Dinah.Core.Net.Http;
using FileManager.Resources;
using FileManager;
using LibationFileManager;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace FileLiberator;

public class ConvertToMp3 : AudioDecodable, IProcessable<ConvertToMp3>
{
	public override string Name => CoreStrings.Step_ConvertToMp3;
	private Mp4Operation? Mp4Operation;
	private readonly AaxDecrypter.AverageSpeed averageSpeed = new();
	private static string Mp3FileName(string m4bPath) => Path.ChangeExtension(m4bPath ?? "", ".mp3");

	private CancellationTokenSource? CancellationTokenSource { get; set; }
	public override async Task CancelAsync()
	{
		if (CancellationTokenSource is not null)
			await CancellationTokenSource.CancelAsync();
		if (Mp4Operation is not null)
			await Mp4Operation.CancelAsync();
	}

	public static bool ValidateMp3(LibraryBook libraryBook)
	{
		var paths = AudibleFileStorage.Audio.GetPaths(libraryBook.Book.AudibleProductId);
		return paths.Any(path => path?.ToString()?.ToLower()?.EndsWith(".m4b") == true && !File.Exists(Mp3FileName(path)));
	}

	public override bool Validate(LibraryBook libraryBook) => ValidateMp3(libraryBook);

	public override async Task<StatusHandler> ProcessAsync(LibraryBook libraryBook)
	{
		OnBegin(libraryBook);
		var cancellationToken = (CancellationTokenSource = new()).Token;

		try
		{
			var m4bPaths = AudibleFileStorage.Audio.GetPaths(libraryBook.Book.AudibleProductId)
				.Where(m4bPath => File.Exists(m4bPath))
				.Select(m4bPath => new { m4bPath, proposedMp3Path = Mp3FileName(m4bPath), m4bSize = new FileInfo(m4bPath).Length })
				.Where(p => !File.Exists(p.proposedMp3Path))
				.ToArray();

			long totalInputSize = m4bPaths.Sum(p => p.m4bSize);
			long sizeOfCompletedFiles = 0L;
			foreach (var entry in m4bPaths)
			{
				cancellationToken.ThrowIfCancellationRequested();
				if (File.Exists(entry.proposedMp3Path) || !File.Exists(entry.m4bPath))
				{
					sizeOfCompletedFiles += entry.m4bSize;
					continue;
				}

				using var m4bFileStream = File.Open(entry.m4bPath, FileMode.Open, FileAccess.Read, FileShare.Read);
				var m4bBook = new Mp4File(m4bFileStream);

				if (m4bBook.MetadataItems.Title is string title)
					OnTitleDiscovered(title);
				if (m4bBook.MetadataItems.FirstAuthor is string firstAuthor)
					OnAuthorsDiscovered(firstAuthor);
				if (m4bBook.MetadataItems.Narrator is string narrator)
					OnNarratorsDiscovered(narrator);
				if (m4bBook.MetadataItems.Cover is byte[] cover)
					OnCoverImageDiscovered(cover);

				var lameConfig = DownloadOptions.GetLameOptions(Configuration);
				var chapters = m4bBook.GetChaptersFromMetadata();
				//Finishing configuring lame encoder.
				AaxDecrypter.MpegUtil.ConfigureLameOptions(
					m4bBook,
					lameConfig,
					Configuration.LameDownsampleMono,
					Configuration.LameMatchSourceBR,
					chapters);

				if (m4bBook.MetadataItems.TrackNumber is { } trackNum && lameConfig.ID3 is not null)
				{
					lameConfig.ID3.Track = trackNum.TotalTracks > 0 ? $"{trackNum.Track}/{trackNum.TotalTracks}" : trackNum.Track.ToString();
				}

				long currentFileNumBytesProcessed = 0;
				try
				{
					var realMp3Path = await WriteToTempThenMoveAsync(
						AudibleFileStorage.DecryptInProgressDirectory,
						async mp3File =>
						{
							Mp4Operation = m4bBook.ConvertToMp3Async(mp3File, lameConfig, chapters);
							Mp4Operation.ConversionProgressUpdate += m4bBook_ConversionProgressUpdate;
							await Mp4Operation;
						},
						tempPath => FileUtility.SaferMoveToValidPath(
							tempPath,
							entry.proposedMp3Path,
							Configuration.ReplacementCharacters,
							extension: "mp3",
							Configuration.OverwriteExisting),
						cancellationToken);

					SetFileTime(libraryBook, realMp3Path);
					if (Path.GetDirectoryName(realMp3Path) is string outputDir)
						SetDirectoryTime(libraryBook, outputDir);
					OnFileCreated(libraryBook, realMp3Path);
				}
				finally
				{
					if (Mp4Operation is not null)
						Mp4Operation.ConversionProgressUpdate -= m4bBook_ConversionProgressUpdate;

					sizeOfCompletedFiles += entry.m4bSize;
				}
				void m4bBook_ConversionProgressUpdate(object? sender, ConversionProgressEventArgs e)
				{
					currentFileNumBytesProcessed = (long)(e.FractionCompleted * entry.m4bSize);
					var bytesCompleted = sizeOfCompletedFiles + currentFileNumBytesProcessed;
					ConversionProgressUpdate(totalInputSize, bytesCompleted);
				}
			}
			return new StatusHandler();
		}
		catch (Exception ex)
		{
			if (!cancellationToken.IsCancellationRequested)
			{
				Serilog.Log.Error(ex, "AAXClean error");
				return new StatusHandler { CoreStrings.ConvertToMp3_Failed };
			}
			return new StatusHandler { "Cancelled" };
		}
		finally
		{
			OnCompleted(libraryBook);
			CancellationTokenSource.Dispose();
			CancellationTokenSource = null;
		}
	}

	/// <summary>
	/// Writes a conversion to a uniquely named scratch file in <paramref name="scratchDirectory"/> (Libation's
	/// DecryptInProgress folder, so it lives under the user's InProgress setting rather than the system temp
	/// folder) and hands it to <paramref name="moveIntoPlace"/> once complete. The scratch file is deleted on every
	/// path that does not end with it moved: a conversion error, a failed move, or cancellation.
	/// </summary>
	/// <returns>The final path returned by <paramref name="moveIntoPlace"/>.</returns>
	internal static async Task<LongPath> WriteToTempThenMoveAsync(
		LongPath? scratchDirectory,
		Func<Stream, Task> writeAsync,
		Func<LongPath, LongPath> moveIntoPlace,
		CancellationToken cancellationToken)
	{
		if (scratchDirectory is null)
			throw new DirectoryNotFoundException(CoreStrings.ConvertToMp3_NoInProgress);

		LongPath tempPath = Path.Combine(scratchDirectory, $"{Guid.NewGuid():N}.mp3.tmp");
		bool moved = false;
		try
		{
			using (var tempStream = File.Open(tempPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read))
				await writeAsync(tempStream);

			cancellationToken.ThrowIfCancellationRequested();

			var finalPath = moveIntoPlace(tempPath);
			moved = true;
			return finalPath;
		}
		finally
		{
			if (!moved && File.Exists(tempPath) && FileUtility.TrySaferDelete(tempPath))
				try { Serilog.Log.Logger.Information("Removed MP3 conversion scratch file {File}", tempPath); } catch { }
		}
	}

	private void ConversionProgressUpdate(long totalInputSize, long bytesCompleted)
	{
		averageSpeed.AddPosition(bytesCompleted);

		var remainingBytes = (totalInputSize - bytesCompleted);
		var estTimeRemaining = remainingBytes / averageSpeed.Average;

		if (double.IsNormal(estTimeRemaining))
			OnStreamingTimeRemaining(TimeSpan.FromSeconds(estTimeRemaining));

		double progressPercent = 100 * bytesCompleted / totalInputSize;

		OnStreamingProgressChanged(
			new DownloadProgress
			{
				ProgressPercentage = progressPercent,
				BytesReceived = bytesCompleted,
				TotalBytesToReceive = totalInputSize
			});
	}
	public static ConvertToMp3 Create(Configuration config) => new() { Configuration = config };
	private ConvertToMp3() { }
}
