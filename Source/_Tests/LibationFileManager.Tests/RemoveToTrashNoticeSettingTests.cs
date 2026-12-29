using LibationFileManager;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LibationFileManager.Tests;

[TestClass]
[DoNotParallelize]
public class RemoveToTrashNoticeSettingTests
{
	[TestCleanup]
	public void Cleanup() => Configuration.RestoreSingletonInstance();

	[TestMethod]
	public void DefaultsToTrue()
	{
		var config = Configuration.CreateMockInstance();

		Assert.IsFalse(config.Exists(nameof(Configuration.ShowRemoveToTrashNotice)));
		Assert.IsTrue(config.ShowRemoveToTrashNotice);
	}

	[TestMethod]
	public void SettingRoundTrips()
	{
		var config = Configuration.CreateMockInstance();

		config.ShowRemoveToTrashNotice = false;
		Assert.IsFalse(config.ShowRemoveToTrashNotice);
		Assert.IsTrue(config.Exists(nameof(Configuration.ShowRemoveToTrashNotice)));

		config.ShowRemoveToTrashNotice = true;
		Assert.IsTrue(config.ShowRemoveToTrashNotice);
	}

	[TestMethod]
	public void HasHelpTextForSettingsUi()
	{
		Assert.IsFalse(string.IsNullOrWhiteSpace(Configuration.GetHelpText(nameof(Configuration.ShowRemoveToTrashNotice))));
	}
}