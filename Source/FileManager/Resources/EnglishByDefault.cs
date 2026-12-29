using System.Globalization;
using System.Runtime.CompilerServices;

namespace FileManager.Resources;

internal static class EnglishByDefault
{
	/// <summary>
	/// Classic, the CLI and Hangover share these projects with Chardonnay and are not translated, so the shared text is
	/// English until an app sets <see cref="CoreStrings.Culture"/> to null, which makes it follow the UI language.
	/// </summary>
#pragma warning disable CA2255 // Meant for apps, but every host of this library would otherwise need the same line
	[ModuleInitializer]
#pragma warning restore CA2255
	internal static void Set() => CoreStrings.Culture = CultureInfo.InvariantCulture;
}
