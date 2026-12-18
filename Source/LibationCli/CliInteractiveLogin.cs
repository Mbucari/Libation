using AudibleApi;
using AudibleUtilities;
using Dinah.Core;
using System;
using System.IO;
using System.Threading.Tasks;

namespace LibationCli;

/// <summary>
/// Opt-in (<c>--interactive-login</c>) browser sign-in for commands that hit an expired or missing Audible login.
/// <para>
/// Off by default so unattended runs (cron, Docker without <c>-it</c>) keep failing fast with the
/// <c>login-external</c> hint instead of blocking on input nobody will type. Even when requested, it is only
/// enabled when stdin and stdout are both attached to a terminal.
/// </para>
/// </summary>
internal static class CliInteractiveLogin
{
	internal const string OptionName = "interactive-login";

	/// <summary>True when a person can see the prompt and answer it.</summary>
	internal static bool CanPromptInteractively()
		=> Environment.UserInteractive && !Console.IsInputRedirected && !Console.IsOutputRedirected;

	/// <summary>
	/// Installs the CLI login prompt as <see cref="ApiExtended.LoginChoiceFactory"/> when requested and possible.
	/// </summary>
	/// <returns>True when interactive sign-in is enabled for this run.</returns>
	internal static bool TryEnable(bool requested, Func<bool> canPrompt, TextWriter stderr)
	{
		if (!requested)
			return false;

		if (!canPrompt())
		{
			stderr.WriteLine(
				$"--{OptionName} was ignored: it needs an interactive terminal (for Docker, use 'docker exec -it'). " +
				"Accounts that need sign-in will be skipped; use 'libationcli login-external' to sign them in.");
			return false;
		}

		ApiExtended.LoginChoiceFactory = account => new CliLoginChoiceEager(account, Console.In, Console.Out);
		return true;
	}

	/// <summary>
	/// Prints the login URL and reads back the post-login URL.
	/// </summary>
	/// <returns>The pasted URL, or null when the user entered nothing.</returns>
	/// <exception cref="ArgumentException">The pasted text is not an absolute URL.</exception>
	internal static string? PromptForResponseUrl(string loginUrl, TextReader stdin, TextWriter stdout, string? accountLabel = null)
	{
		stdout.WriteLine();
		if (!string.IsNullOrWhiteSpace(accountLabel))
			stdout.WriteLine($"Audible sign-in is required for account {accountLabel}.");
		stdout.WriteLine("Open this URL in your web browser and sign in:");
		stdout.WriteLine(loginUrl);
		stdout.WriteLine();
		stdout.WriteLine(
			"After you finish signing in, copy the full URL from your browser's address bar and paste it below.");
		stdout.WriteLine("(It is normal if the page says it does not exist.)");
		if (!string.IsNullOrWhiteSpace(accountLabel))
			stdout.WriteLine("Press Enter without pasting to skip this account.");
		stdout.WriteLine();
		stdout.Write("Paste URL: ");
		stdout.Flush();

		var line = stdin.ReadLine()?.Trim();
		if (string.IsNullOrEmpty(line))
			return null;

		return ValidateResponseUrl(line);
	}

	internal static string ValidateResponseUrl(string url)
	{
		if (!Uri.TryCreate(url, UriKind.Absolute, out _))
			throw new ArgumentException("The response URL must be a valid absolute URL.");

		return url;
	}
}

/// <summary>
/// CLI counterpart of the GUI login dialogs: external-browser sign-in through the console.
/// </summary>
internal sealed class CliLoginChoiceEager : ILoginChoiceEager
{
	private readonly Account _account;
	private readonly TextReader _stdin;
	private readonly TextWriter _stdout;

	public CliLoginChoiceEager(Account account, TextReader stdin, TextWriter stdout)
	{
		_account = ArgumentValidator.EnsureNotNull(account, nameof(account));
		_stdin = ArgumentValidator.EnsureNotNull(stdin, nameof(stdin));
		_stdout = ArgumentValidator.EnsureNotNull(stdout, nameof(stdout));
	}

	public Task<string?> StartAsync(ChoiceIn choiceIn)
	{
		ArgumentValidator.EnsureNotNull(choiceIn, nameof(choiceIn));

		// stdout is teed into Serilog, so show the log-safe label rather than the raw email.
		var label = AccountSummary.From(_account)?.FormatLogSafeLabel();
		var responseUrl = CliInteractiveLogin.PromptForResponseUrl(choiceIn.LoginUrl, _stdin, _stdout, label);

		// Skipping is reported like any other account that needs sign-in, so the run continues and the summary
		// still tells the user how to sign in later.
		if (responseUrl is null)
			throw new AuthenticationRequiredException(_account, "Audible sign-in was skipped at the prompt.");

		return Task.FromResult<string?>(responseUrl);
	}
}
