using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace LibationUiBase.Tests;

[TestClass]
[DoNotParallelize]
public class UiLanguageTests
{
	private readonly CultureInfo systemCulture = CultureInfo.CurrentUICulture;
	private readonly Func<IEnumerable<CultureInfo>> findTranslations = UiLanguage.GetTranslations;

	[TestInitialize]
	public void ShipGermanAndSimplifiedChinese()
		=> UiLanguage.GetTranslations = () => [CultureInfo.GetCultureInfo("de"), CultureInfo.GetCultureInfo("zh-Hans")];

	[TestCleanup]
	public void Restore()
	{
		CultureInfo.DefaultThreadCurrentUICulture = null;
		CultureInfo.CurrentUICulture = systemCulture;
		UiLanguage.SystemCulture = null;
		UiLanguage.GetTranslations = findTranslations;
	}

	[TestMethod]
	[DataRow("de", "de")]
	[DataRow("de-AT", "de")]
	[DataRow("zh-CN", "zh-Hans")]
	[DataRow("en-GB", "en")]
	[DataRow("fr-FR", "en")]
	public void A_setting_shows_the_closest_translation_or_English(string name, string shown)
		=> Assert.AreEqual(shown, UiLanguage.ShownFor(name).Name);

	[TestMethod]
	[DataRow("de-AT", "System default (Deutsch)")]
	[DataRow("fr-FR", "System default (English)")]
	[DataRow("", "System default (English)", DisplayName = "LANG=C")]
	public void System_default_names_the_language_it_leads_to(string system, string display)
	{
		CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(system);

		Assert.AreEqual(display, UiLanguage.Options().Single(o => o.Name == "").Display);
	}

	// Applying a language hides the system's, which "System default" still has to lead back to.
	[TestMethod]
	public void Going_back_to_the_system_language_offers_a_restart()
	{
		CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
		UiLanguage.Apply("de");

		Assert.IsTrue(UiLanguage.ChangeNeedsRestart("de", ""));
	}

	[TestMethod]
	[DataRow("en-US", "", "de", true)]
	[DataRow("de-DE", null, "en", true)]
	[DataRow("de-DE", "", "de", false, DisplayName = "the system language, now by name")]
	[DataRow("en-US", null, "", false, DisplayName = "saved for the first time, unchanged")]
	[DataRow("en-US", "de", "", false, DisplayName = "changed back before restarting")]
	[DataRow("en-US", "de", "de", false, DisplayName = "declined the restart, then saved something else")]
	public void A_restart_is_offered_only_for_a_language_that_is_not_showing(string running, string? previous, string chosen, bool offered)
	{
		CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(running);

		Assert.AreEqual(offered, UiLanguage.ChangeNeedsRestart(previous, chosen));
	}
}
