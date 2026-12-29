using FileManager.Resources;

namespace LibationFileManager;

public partial class Configuration
{
	/// <summary>Tooltip for the Import Audible Plus books checkbox. Use from WinForms and Avalonia import settings so both stay aligned.</summary>
	public static string ImportPlusTitlesToolTip => GetHelpText(nameof(ImportPlusTitles));

	/// <summary>The longer explanation of a setting or command: its "Help_" entry in CoreStrings.resx, or "" if it has none.</summary>
	public static string GetHelpText(string? settingName)
		=> CoreStrings.ResourceManager.GetString($"Help_{settingName}", CoreStrings.Culture) ?? "";
}
