using AudibleApi;
using LibationFileManager;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;

namespace DeviceRegistrationKindConfigurationTests;

[TestClass]
[DoNotParallelize]
public class DeviceRegistrationKindConfigurationTests
{
	[TestCleanup]
	public void Cleanup()
	{
		Configuration.RestoreSingletonInstance();
	}

	[TestMethod]
	public void Always_thunks_to_CurrentAndroid()
	{
		var config = Configuration.CreateMockInstance();
		foreach (var kind in Enum.GetValues<DeviceRegistrationKind>())
		{
			config.DeviceRegistrationKind = kind;
			Assert.AreEqual(DeviceRegistrationKind.CurrentAndroid, config.DeviceRegistrationKind);
			Assert.AreEqual(DeviceRegistrationKind.CurrentAndroid, config.CreateEphemeralCopy().DeviceRegistrationKind);
			Assert.AreEqual(DeviceRegistrationKind.CurrentAndroid, config.GetDeviceRegistrationProfile().Kind);
		}

		// Legacy Mkb79IPhone stored directly in JSON also thunks back to CurrentAndroid.
		config.SetNonString(DeviceRegistrationKind.Mkb79IPhone, nameof(Configuration.DeviceRegistrationKind));
		Assert.AreEqual(DeviceRegistrationKind.CurrentAndroid, config.DeviceRegistrationKind);
		Assert.AreEqual(DeviceRegistrationKind.CurrentAndroid, config.GetDeviceRegistrationProfile().Kind);
	}
}
