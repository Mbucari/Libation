using System.Diagnostics;

namespace FileManager.Tests;

/// <summary>From issue #2322: creating a folder on a file system that never answers froze Libation for good.</summary>
[TestClass]
public class DirectoryCreatorTests
{
	private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(200);
	private static readonly TimeSpan LongTimeout = TimeSpan.FromSeconds(30);

	private static string NewPath() => Path.Combine(Path.GetTempPath(), "libation-" + Guid.NewGuid().ToString("N"));

	[TestMethod]
	public void Creates_the_folder()
	{
		var path = NewPath();
		try
		{
			Assert.AreEqual(path, DirectoryCreator.Create(path));
			Assert.IsTrue(Directory.Exists(path));

			Directory.Delete(path);
			DirectoryCreator.Create(path);
			Assert.IsTrue(Directory.Exists(path), "a folder that answered before is created again");
		}
		finally
		{
			Directory.Delete(path);
		}
	}

	[TestMethod]
	public void A_folder_that_does_not_answer_is_waited_for_once_and_works_when_it_answers()
	{
		var path = NewPath();
		using var answer = new ManualResetEventSlim();
		string Stalled(string p)
		{
			answer.Wait();
			return p;
		}

		Assert.ThrowsExactly<TimeoutException>(() => DirectoryCreator.Create(path, Timeout, Stalled));

		Assert.IsTrue(DirectoryCreator.IsNotResponding(path, Timeout));
		Assert.IsTrue(DirectoryCreator.IsNotResponding(Path.Combine(path, "book", "book.m4b"), Timeout));
		Assert.IsFalse(DirectoryCreator.IsNotResponding(path + "2"));

		Thread.Sleep(Timeout);
		var secondCall = Stopwatch.StartNew();
		Assert.ThrowsExactly<TimeoutException>(() => DirectoryCreator.Create(path, Timeout, _ => throw new InvalidOperationException("asked again while the first call was still waiting")));
		Assert.IsLessThan(Timeout, secondCall.Elapsed);

		var answered = DirectoryCreator.WhenAnswered(path);
		Assert.IsFalse(answered.IsCompleted);

		answer.Set();
		Assert.IsTrue(answered.Wait(LongTimeout));
		Assert.IsFalse(DirectoryCreator.IsNotResponding(path));
		Assert.AreEqual(path, DirectoryCreator.Create(path, LongTimeout, Stalled));
	}

	[TestMethod]
	[DataRow("/books", "/books", true)]
	[DataRow("/books/", "/books", true)]
	[DataRow("/books/author/book.m4b", "/books/", true)]
	[DataRow("/books2/book.m4b", "/books", false)]
	[DataRow("/author/book.m4b", "/", true)]
	[DataRow("/", "/books", false)]
	public void Finds_the_folder_a_file_is_in(string path, string directory, bool expected)
		=> Assert.AreEqual(expected, DirectoryCreator.IsSameOrInside(path, directory));

	[TestMethod]
	public void A_relative_folder_contains_its_files()
		=> Assert.IsTrue(DirectoryCreator.IsSameOrInside(Path.GetFullPath("Books/book.m4b"), "./Books"));

	[TestMethod]
	public void A_folder_that_stops_answering_later_is_noticed()
	{
		var path = NewPath();
		using var answer = new ManualResetEventSlim();
		DirectoryCreator.Create(path, LongTimeout, p => p);
		bool isNotResponding(string p) => DirectoryCreator.IsNotResponding(p, Timeout, _ => answer.Wait(), _ => Assert.Fail("only the known folder has to be read"));

		Assert.IsFalse(isNotResponding(path), "it has just answered");
		Thread.Sleep(1100);
		Assert.IsTrue(isNotResponding(Path.Combine(path, "book.m4b")));
		Assert.ThrowsExactly<TimeoutException>(() => DirectoryCreator.Create(path, Timeout, p => p));

		answer.Set();
		Assert.IsTrue(DirectoryCreator.WhenAnswered(path).Wait(LongTimeout));
		Assert.IsFalse(isNotResponding(path));
	}

	[TestMethod]
	public void The_closest_known_folder_is_the_one_that_is_checked()
	{
		var path = NewPath();
		var nested = Path.Combine(path, "nested");
		DirectoryCreator.Create(path, LongTimeout, p => p);
		DirectoryCreator.Create(nested, LongTimeout, p => p);
		Thread.Sleep(1100);

		string? read = null;
		Assert.IsFalse(DirectoryCreator.IsNotResponding(Path.Combine(nested, "book.m4b"), LongTimeout, p => read = p, _ => { }));
		Assert.AreEqual(nested, read);
	}

	[TestMethod]
	public void An_unset_folder_is_not_reported()
		=> Assert.IsFalse(DirectoryCreator.IsNotResponding(""));

	[TestMethod]
	public void An_unknown_folder_that_does_not_answer_is_waited_for_once()
	{
		var path = NewPath();
		var dead = Path.Combine(path, "dead");
		using var reached = new ManualResetEventSlim();
		using var answer = new ManualResetEventSlim();
		var asked = 0;
		void find(string p)
		{
			if (!DirectoryCreator.IsSameOrInside(p, dead)) return;
			Interlocked.Increment(ref asked);
			reached.Set();
			answer.Wait();
		}
		bool isNotResponding(string p, TimeSpan timeout) => DirectoryCreator.IsNotResponding(p, timeout, _ => { }, find);

		// A busy computer can take longer than Timeout to get to the dead folder, so wait for that first
		var first = Task.Run(() => isNotResponding(Path.Combine(dead, "one", "1.m4b"), LongTimeout));
		Assert.IsTrue(reached.Wait(LongTimeout));

		Assert.IsTrue(isNotResponding(Path.Combine(dead, "one", "1.m4b"), Timeout));
		Assert.IsTrue(isNotResponding(Path.Combine(dead, "two", "2.m4b"), Timeout));
		Assert.AreEqual(1, asked);
		Assert.IsFalse(isNotResponding(Path.Combine(path, "alive", "3.m4b"), LongTimeout));
		Assert.IsFalse(first.IsCompleted);

		answer.Set();
		Assert.IsTrue(DirectoryCreator.WhenAnswered(dead).Wait(LongTimeout));
		Assert.IsFalse(first.GetAwaiter().GetResult(), "it has answered in time");
	}

	[TestMethod]
	public void A_failure_is_reported_and_tried_again()
	{
		var path = NewPath();
		Assert.ThrowsExactly<UnauthorizedAccessException>(() => DirectoryCreator.Create(path, LongTimeout, _ => throw new UnauthorizedAccessException()));
		Assert.AreEqual(path, DirectoryCreator.Create(path, LongTimeout, p => p));
	}
}
