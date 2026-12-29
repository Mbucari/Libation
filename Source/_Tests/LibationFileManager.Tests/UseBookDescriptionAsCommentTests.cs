using AssertionHelper;
using LibationFileManager;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LibationFileManager.Tests;

[TestClass]
[DoNotParallelize]
public class UseBookDescriptionAsCommentTests
{
	[TestCleanup]
	public void Cleanup() => Configuration.RestoreSingletonInstance();

	[TestMethod]
	public void DefaultsToFalse()
	{
		var config = Configuration.CreateMockInstance();

		Assert.IsFalse(config.Exists(nameof(Configuration.UseBookDescriptionAsComment)));
		Assert.IsFalse(config.UseBookDescriptionAsComment);
	}

	[TestMethod]
	public void SettingRoundTrips()
	{
		var config = Configuration.CreateMockInstance();

		config.UseBookDescriptionAsComment = true;

		Assert.IsTrue(config.UseBookDescriptionAsComment);
		Assert.IsTrue(config.Exists(nameof(Configuration.UseBookDescriptionAsComment)));
	}
}
