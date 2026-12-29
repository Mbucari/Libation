using AudibleApi;
using AudibleUtilities;
using DataLayer;
using FileManager.Resources;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AppScaffolding;

/// <summary>Shared, offline recovery instructions for Audible license refusals.</summary>
public static class LicenseRecoveryGuidance
{
	public const string ReleasesUrl = LibationScaffolding.RepositoryUrl + "/releases/latest";
	public const string DocumentationUrl = LibationScaffolding.WebsiteUrl + "/docs/advanced/device-registration#how-to-register-an-account-again";
	public static string Explanation => CoreStrings.LicenseRecovery_Explanation;
	public static string Fallback => CoreStrings.LicenseRecovery_Fallback;

	public static (Locale? Locale, bool HasAdditionalMarketplaces) GetAccountContext(LibraryBook book)
	{
		try
		{
			using var persister = AudibleApiStorage.GetAccountsSettingsPersister();
			return GetAccountContext(persister.AccountsSettings, book.Account, book.Book.Locale);
		}
		catch (Exception ex)
		{
			Serilog.Log.Logger.Warning(ex, "Unable to determine account region for license recovery guidance");
			return (null, false);
		}
	}

	public static Locale? GetRegistrationLocale(AccountsSettings accounts, string accountId, string bookLocale)
		=> GetAccountContext(accounts, accountId, bookLocale).Locale;

	public static (Locale? Locale, bool HasAdditionalMarketplaces) GetAccountContext(AccountsSettings accounts, string accountId, string bookLocale)
	{
		var account = accounts.GetAccount(accountId, bookLocale);
		return (account?.Locale, account?.AdditionalLocales.Count > 0);
	}

	public static string DeviceManagementUrl(Locale? locale)
		=> $"https://www.amazon.{(string.IsNullOrWhiteSpace(locale?.CountryCode) || string.IsNullOrWhiteSpace(locale.TopDomain) ? "com" : locale.TopDomain)}/hz/mycd/digital-console/devicedetails?deviceFamily=AUDIBLE_APP";

	public static string BuildSteps(Locale? locale, VersionCheckOutcome updateStatus, bool cli = false, bool hasAdditionalMarketplaces = false)
	{
		var steps = new List<string>();
		if (updateStatus != VersionCheckOutcome.UpToDate)
			steps.Add(string.Format(
				updateStatus == VersionCheckOutcome.UpdateAvailable
				? CoreStrings.LicenseRecovery_UpgradeToTheLatest
				: CoreStrings.LicenseRecovery_IfNotOnTheLatest,
				ReleasesUrl));
		if (cli)
		{
			var localeParam = string.IsNullOrWhiteSpace(locale?.Name) ? "<registration-region>" : locale.Name;
			var extra = hasAdditionalMarketplaces
				? " (Your library and configured additional marketplaces will be preserved automatically.)"
				: " (This preserves your library and account configuration.)";
			steps.Add($"Run login-external --account <email> --locale {localeParam} to re-authenticate and establish a fresh device registration.{extra}");
			steps.Add("Run scan, then retry with liberate <ASIN>.");
		}
		else
		{
			steps.Add(hasAdditionalMarketplaces
				? CoreStrings.LicenseRecovery_UncheckSignedInMarketplaces
				: CoreStrings.LicenseRecovery_UncheckSignedIn);
			steps.Add(CoreStrings.LicenseRecovery_ScanAndSignIn);
			steps.Add(CoreStrings.LicenseRecovery_RetryTheDownload);
		}
		return string.Join(Environment.NewLine + Environment.NewLine, steps.Select((step, index) => $"{index + 1}. {step}"));
	}
}
