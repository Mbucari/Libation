using DataLayer;
using System;
using System.IO;

/// <summary>Migrating a new database is slow, so it is done once per test run and each test gets a copy.</summary>
internal static class MigratedDatabase
{
	private static readonly Lazy<byte[]> contents = new(() =>
	{
		var path = Path.Combine(Path.GetTempPath(), $"libation-migrated-{Guid.NewGuid():N}.db");
		try
		{
			using (var context = LibationContextFactory.CreateSqlite($"Data Source={path};Pooling=False"))
				LibationContextFactory.ApplyMigrations(context, path);
			return File.ReadAllBytes(path);
		}
		finally
		{
			File.Delete(path);
		}
	});

	/// <summary>Puts an empty, migrated library database where Libation looks for it.</summary>
	public static void CreateIn(string libationFiles)
		=> CreateAt(Path.Combine(libationFiles, "LibationContext.db"));

	public static void CreateAt(string path) => File.WriteAllBytes(path, contents.Value);
}
