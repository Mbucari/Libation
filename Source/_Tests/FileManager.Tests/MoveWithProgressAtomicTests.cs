using FileManager;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace FileManager.Tests;

/// <summary>
/// The cross-device branch of <see cref="MoveWithProgress"/> used to copy straight to the final file name, so an
/// interrupted copy left a truncated file there. It now copies to a sibling partial file and renames.
/// </summary>
[TestClass]
public class MoveWithProgressAtomicTests
{
	private string root = string.Empty;
	private string srcDir = string.Empty;
	private string destDir = string.Empty;

	[TestInitialize]
	public void Initialize()
	{
		root = Path.Combine(Path.GetTempPath(), $"libation-move-tests-{Guid.NewGuid():N}");
		srcDir = Directory.CreateDirectory(Path.Combine(root, "src")).FullName;
		destDir = Directory.CreateDirectory(Path.Combine(root, "dest")).FullName;
	}

	[TestCleanup]
	public void Cleanup()
	{
		try { Directory.Delete(root, recursive: true); }
		catch (IOException) { }
	}

	private FileInfo Source(int size = 20 * 1024 * 1024)
	{
		var path = Path.Combine(srcDir, "B0TEST [B0TEST].m4b");
		var bytes = new byte[size];
		new Random(1).NextBytes(bytes);
		File.WriteAllBytes(path, bytes);
		return new FileInfo(path);
	}

	private FileInfo Dest => new(Path.Combine(destDir, "B0TEST [B0TEST].m4b"));
	private string[] PartialFiles() => Directory.GetFiles(destDir, "*" + FileUtility.PartialFileExtension);

	[TestMethod]
	public async Task copy_lands_complete_and_leaves_no_partial()
	{
		var src = Source();
		var expected = File.ReadAllBytes(src.FullName);

		var ok = await new MoveWithProgress().MoveByCopyAsync(src, Dest, overwrite: false, CancellationToken.None);

		Assert.IsTrue(ok);
		Assert.IsTrue(expected.AsSpan().SequenceEqual(File.ReadAllBytes(Dest.FullName)));
		Assert.IsFalse(File.Exists(src.FullName), "source removed after a successful move");
		Assert.AreEqual(0, PartialFiles().Length);
	}

	[TestMethod]
	public async Task progress_abort_leaves_neither_destination_nor_partial()
	{
		var src = Source();
		var mover = new MoveWithProgress();
		mover.MoveProgress += (_, e) => e.Continue = false;

		var ok = await mover.MoveByCopyAsync(src, Dest, overwrite: false, CancellationToken.None);

		Assert.IsFalse(ok);
		Assert.IsFalse(Dest.Exists);
		Assert.AreEqual(0, PartialFiles().Length);
		Assert.IsTrue(File.Exists(src.FullName), "source kept when the move did not complete");
	}

	[TestMethod]
	public async Task cancellation_mid_copy_leaves_no_truncated_destination()
	{
		var src = Source();
		using var cts = new CancellationTokenSource();
		var mover = new MoveWithProgress();
		string[] partialsSeenDuringCopy = [];
		mover.MoveProgress += (_, _) =>
		{
			partialsSeenDuringCopy = PartialFiles();
			cts.Cancel();
		};

		await Assert.ThrowsAsync<OperationCanceledException>(() => mover.MoveByCopyAsync(src, Dest, overwrite: false, cts.Token));

		Assert.AreEqual(1, partialsSeenDuringCopy.Length, "copy goes to a partial file, not the real name");
		Assert.IsFalse(Dest.Exists);
		Assert.AreEqual(0, PartialFiles().Length);
		Assert.IsTrue(File.Exists(src.FullName));
	}

	[TestMethod]
	public async Task failed_overwrite_keeps_existing_destination()
	{
		File.WriteAllText(Dest.FullName, "previous good copy");
		var src = Source();
		var mover = new MoveWithProgress();
		mover.MoveProgress += (_, e) => e.Continue = false;

		var ok = await mover.MoveByCopyAsync(src, Dest, overwrite: true, CancellationToken.None);

		Assert.IsFalse(ok);
		Assert.AreEqual("previous good copy", File.ReadAllText(Dest.FullName));
		Assert.AreEqual(0, PartialFiles().Length);
	}

	[TestMethod]
	public async Task existing_destination_without_overwrite_throws_and_writes_nothing()
	{
		File.WriteAllText(Dest.FullName, "keep");
		var src = Source(1024);

		await Assert.ThrowsExactlyAsync<IOException>(() => new MoveWithProgress().MoveByCopyAsync(src, Dest, overwrite: false, CancellationToken.None));

		Assert.AreEqual("keep", File.ReadAllText(Dest.FullName));
		Assert.AreEqual(0, PartialFiles().Length);
	}

	[TestMethod]
	public void write_all_bytes_atomic_replaces_file_and_leaves_no_partial()
	{
		var cover = Path.Combine(destDir, "cover.jpg");
		File.WriteAllText(cover, "old");

		FileUtility.WriteAllBytesAtomic(cover, [1, 2, 3]);

		CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, File.ReadAllBytes(cover));
		Assert.AreEqual(0, PartialFiles().Length);
	}

	[TestMethod]
	public void sibling_partial_path_is_in_same_directory_and_not_audio()
	{
		var dest = Path.Combine(destDir, new string('x', 240) + ".m4b");
		// LongPath adds the \\?\ prefix on Windows
		var partial = FileUtility.GetSiblingPartialPath(dest).PathWithoutPrefix;

		Assert.AreEqual(Path.GetFullPath(destDir), Path.GetFullPath(Path.GetDirectoryName(partial)!));
		Assert.IsTrue(Path.GetFileName(partial).StartsWith('.'));
		Assert.IsTrue(Path.GetFileName(partial).Length < 60, "independent of the destination's length");
		Assert.IsTrue(partial.EndsWith(FileUtility.PartialFileExtension));
	}

	[TestMethod]
	public async Task exdev_from_same_device_rename_falls_back_to_atomic_copy()
	{
		// Simulates Flatpak bind mounts sharing a device ID where rename(2) returns EXDEV.
		var src = Source();
		var expected = File.ReadAllBytes(src.FullName);
		var renameAttempted = false;
		var mover = new MoveWithProgress();

		var ok = await mover.MoveSameDeviceOrCopyAsync(
			src,
			Dest,
			overwrite: false,
			CancellationToken.None,
			(_, _, _) => { renameAttempted = true; return false; });

		Assert.IsTrue(renameAttempted);
		Assert.IsTrue(ok);
		Assert.IsTrue(expected.AsSpan().SequenceEqual(File.ReadAllBytes(Dest.FullName)));
		Assert.IsFalse(File.Exists(src.FullName));
		Assert.AreEqual(0, PartialFiles().Length);
	}

	[TestMethod]
	public async Task same_device_atomic_rename_succeeds_without_copying()
	{
		var src = Source(1024);
		var expected = File.ReadAllBytes(src.FullName);
		var mover = new MoveWithProgress();
		long reported = -1;
		mover.MoveProgress += (_, e) => reported = e.TotalBytesTransferred;

		var ok = await mover.MoveAsync(src.FullName, Dest.FullName, overwrite: false, CancellationToken.None);

		Assert.IsTrue(ok);
		Assert.IsTrue(expected.AsSpan().SequenceEqual(File.ReadAllBytes(Dest.FullName)));
		Assert.AreEqual(1024, reported);
		Assert.IsFalse(File.Exists(src.FullName));
	}
}
