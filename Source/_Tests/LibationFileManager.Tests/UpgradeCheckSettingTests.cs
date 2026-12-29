using AssertionHelper;
using LibationFileManager;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UpgradeCheckSettingTests;

[TestClass]
[DoNotParallelize]
public class UpgradeCheckSettingTests
{
	[TestCleanup]
	public void Cleanup()
	{
		Configuration.RestoreSingletonInstance();
	}

	// The update check is opt-out, so every install that predates the setting has to keep checking
	// without anything having written the key.
	[TestMethod]
	public void Default_when_missing_is_enabled()
	{
		var config = Configuration.CreateMockInstance();

		config.Exists(nameof(Configuration.CheckForUpgradesAtStartup)).Should().BeFalse();
		Assert.IsTrue(config.CheckForUpgradesAtStartup);
	}

	[TestMethod]
	public void Round_trips_off_and_on()
	{
		var config = Configuration.CreateMockInstance();

		config.CheckForUpgradesAtStartup = false;
		Assert.IsFalse(config.CheckForUpgradesAtStartup);
		Assert.IsFalse(config.CreateEphemeralCopy().CheckForUpgradesAtStartup);

		config.CheckForUpgradesAtStartup = true;
		Assert.IsTrue(config.CheckForUpgradesAtStartup);
		Assert.IsTrue(config.CreateEphemeralCopy().CheckForUpgradesAtStartup);
	}
}
