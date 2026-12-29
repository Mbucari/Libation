using FileManager.Resources;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Globalization;

namespace FileManager.Tests;

[TestClass]
public class CoreStringsTests
{
	/// <summary>Classic, the CLI and Hangover ship next to Chardonnay's translations but stay English.</summary>
	[TestMethod]
	public void Shared_text_is_english_unless_an_app_asks_for_translations()
		=> Assert.AreEqual(CultureInfo.InvariantCulture, CoreStrings.Culture);
}
