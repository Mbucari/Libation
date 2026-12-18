using AudibleUtilities;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;

namespace LibationCli.Tests;

[TestClass]
[DoNotParallelize]
public class CliInteractiveLoginTests
{
	private const string LoginUrl = "https://www.amazon.com/ap/signin?test=1";
	private const string ResponseUrl = "https://www.amazon.com/ap/maplanding?openid.oa2.authorization_code=abc";

	private Func<Account, AudibleApi.ILoginChoiceEager>? savedFactory;

	[TestInitialize]
	public void Initialize()
	{
		savedFactory = ApiExtended.LoginChoiceFactory;
		ApiExtended.LoginChoiceFactory = null;
	}

	[TestCleanup]
	public void Cleanup() => ApiExtended.LoginChoiceFactory = savedFactory;

	[TestMethod]
	public void TryEnable_NotRequested_LeavesFactoryUnsetAndSaysNothing()
	{
		var stderr = new StringWriter();

		var enabled = CliInteractiveLogin.TryEnable(requested: false, canPrompt: () => true, stderr);

		Assert.IsFalse(enabled);
		Assert.IsNull(ApiExtended.LoginChoiceFactory);
		Assert.AreEqual("", stderr.ToString());
	}

	[TestMethod]
	public void TryEnable_RequestedWithoutTerminal_StaysFailFastAndWarns()
	{
		var stderr = new StringWriter();

		var enabled = CliInteractiveLogin.TryEnable(requested: true, canPrompt: () => false, stderr);

		Assert.IsFalse(enabled);
		Assert.IsNull(ApiExtended.LoginChoiceFactory);
		StringAssert.Contains(stderr.ToString(), "--interactive-login was ignored");
		StringAssert.Contains(stderr.ToString(), "login-external");
	}

	[TestMethod]
	public void TryEnable_RequestedWithTerminal_InstallsCliLoginChoice()
	{
		var stderr = new StringWriter();

		var enabled = CliInteractiveLogin.TryEnable(requested: true, canPrompt: () => true, stderr);

		Assert.IsTrue(enabled);
		Assert.IsNotNull(ApiExtended.LoginChoiceFactory);
		Assert.IsInstanceOfType<CliLoginChoiceEager>(ApiExtended.LoginChoiceFactory(new Account("test@example.com")));
		Assert.AreEqual("", stderr.ToString());
	}

	[TestMethod]
	public void PromptForResponseUrl_ReturnsTrimmedPastedUrl()
	{
		var stdout = new StringWriter();

		var result = CliInteractiveLogin.PromptForResponseUrl(LoginUrl, new StringReader($"  {ResponseUrl}  \n"), stdout);

		Assert.AreEqual(ResponseUrl, result);
		StringAssert.Contains(stdout.ToString(), LoginUrl);
		StringAssert.Contains(stdout.ToString(), "Paste URL:");
	}

	[TestMethod]
	public void PromptForResponseUrl_EmptyInput_ReturnsNull()
	{
		Assert.IsNull(CliInteractiveLogin.PromptForResponseUrl(LoginUrl, new StringReader("\n"), new StringWriter()));
		Assert.IsNull(CliInteractiveLogin.PromptForResponseUrl(LoginUrl, new StringReader(""), new StringWriter()));
	}

	[TestMethod]
	public void PromptForResponseUrl_NotAUrl_Throws()
	{
		Assert.ThrowsExactly<ArgumentException>(
			() => CliInteractiveLogin.PromptForResponseUrl(LoginUrl, new StringReader("not a url\n"), new StringWriter()));
	}

	[TestMethod]
	public void PromptForResponseUrl_WithAccountLabel_NamesAccountAndOffersSkip()
	{
		var stdout = new StringWriter();

		CliInteractiveLogin.PromptForResponseUrl(LoginUrl, new StringReader(ResponseUrl), stdout, "'te**@example.com' (us)");

		StringAssert.Contains(stdout.ToString(), "'te**@example.com' (us)");
		StringAssert.Contains(stdout.ToString(), "skip this account");
	}
}
