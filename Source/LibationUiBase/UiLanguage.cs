using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using LibationUiBase.Resources;

namespace LibationUiBase;

/// <summary>A choice in the language picker. An empty <see cref="Name"/> follows the system language.</summary>
public record UiLanguageOption(string Name, string Display)
{
	public override string ToString() => Display;
}

/// <summary>The languages the UI can show, and applying the chosen one at startup.</summary>
public static class UiLanguage
{
	/// <summary>Not a static field: without ICU there is no "en", and that must not stop <see cref="Apply"/> at startup.</summary>
	private static CultureInfo English => CultureInfo.GetCultureInfo("en");

	/// <summary>The system language, which <see cref="Apply"/> hides. Null until then.</summary>
	internal static CultureInfo? SystemCulture { get; set; }

	/// <summary>The translations shipped next to the app. Replaceable so tests don't depend on which ones exist.</summary>
	internal static Func<IEnumerable<CultureInfo>> GetTranslations { get; set; } = FindTranslations;

	/// <summary>
	/// Sets the UI language for the whole process. Call once at startup, before any window opens: text read into
	/// static fields keeps the language it was read in, so a change takes effect on the next start.
	/// An empty or unknown name keeps the system language. Number and date formats always follow the system.
	/// </summary>
	public static void Apply(string? name)
	{
		SystemCulture ??= CultureInfo.CurrentUICulture;
		if (TryGetCulture(name) is not { } culture)
			return;

		CultureInfo.DefaultThreadCurrentUICulture = culture;
		CultureInfo.CurrentUICulture = culture;
	}

	/// <summary>"System default", English, then every language with a translation shipped next to the app.</summary>
	public static UiLanguageOption[] Options()
	{
		return
		[
			new("", string.Format(Strings.UiLanguage_SystemDefaultWithLanguage, ShownFor("").NativeName)),
			.. GetTranslations()
				.Prepend(English)
				.OrderBy(c => c.NativeName, StringComparer.CurrentCultureIgnoreCase)
				.Select(c => new UiLanguageOption(c.Name, c.NativeName))
		];
	}

	/// <summary>The language the UI is in after a start with this setting: a shipped translation, or English.</summary>
	public static CultureInfo ShownFor(string? name)
		=> ShownFor(TryGetCulture(name) ?? SystemCulture ?? CultureInfo.CurrentUICulture);

	/// <summary>
	/// Whether the user picked a language that the running UI is not in. False when only the setting differs, such as
	/// going from "System default" to the language the system already uses.
	/// </summary>
	public static bool ChangeNeedsRestart(string? previousName, string? newName)
		=> (previousName ?? "") != (newName ?? "")
		&& !ShownFor(newName).Equals(ShownFor(CultureInfo.CurrentUICulture));

	/// <summary>Follows the same fallback as the resource lookup: de-AT, then de, then English.</summary>
	private static CultureInfo ShownFor(CultureInfo culture)
	{
		var translations = GetTranslations().ToHashSet();
		for (; !culture.Equals(CultureInfo.InvariantCulture); culture = culture.Parent)
		{
			if (translations.Contains(culture))
				return culture;
		}

		return English;
	}

	private static IEnumerable<CultureInfo> FindTranslations()
		=> Directory.EnumerateDirectories(AppContext.BaseDirectory)
		.Where(dir => File.Exists(Path.Combine(dir, "LibationUiBase.resources.dll")))
		.Select(dir => TryGetCulture(Path.GetFileName(dir)))
		.OfType<CultureInfo>();

	private static CultureInfo? TryGetCulture(string? name)
	{
		if (string.IsNullOrWhiteSpace(name))
			return null;

		try
		{
			return CultureInfo.GetCultureInfo(name);
		}
		catch (CultureNotFoundException)
		{
			return null;
		}
	}
}
