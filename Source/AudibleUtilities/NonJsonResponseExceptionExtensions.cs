using AudibleApi;
using FileManager.Resources;
using System;
using System.Collections.Generic;

namespace AudibleUtilities;

/// <summary>
/// Libation-facing helpers when Audible returns HTML instead of JSON (library scan, catalog, etc.).
/// </summary>
public static class NonJsonResponseExceptionExtensions
{
	public static string LibraryScanFailedCaption => CoreStrings.HtmlResponse_LibraryScanFailed;

	private static string[] ThingsToTryBullets =>
	[
		CoreStrings.HtmlResponse_ScanAgain,
		CoreStrings.HtmlResponse_SignInInABrowser,
		CoreStrings.HtmlResponse_DisableVpn,
		CoreStrings.HtmlResponse_ReAddAccount,
		CoreStrings.HtmlResponse_CheckTheLog,
	];

	public static IEnumerable<string> GetExplainerLines(this NonJsonResponseException ex)
	{
		ArgumentNullException.ThrowIfNull(ex);
		yield return getIntro(ex);
		yield return string.Empty;
		yield return CoreStrings.ThingsToTry;
		foreach (var bullet in ThingsToTryBullets)
			yield return "• " + bullet;
	}

	public static string GetExplainerBody(this NonJsonResponseException ex)
		=> string.Join("\r\n", ex.GetExplainerLines());

	public static bool TryFindInTree(Exception ex, out NonJsonResponseException? match)
	{
		ArgumentNullException.ThrowIfNull(ex);
		NonJsonResponseException? found = null;
		walk(ex);
		match = found;
		return found is not null;

		void walk(Exception? e)
		{
			if (e is null || found is not null)
				return;

			if (e is NonJsonResponseException nonJson)
				found = nonJson;

			if (found is not null)
				return;

			if (e is AggregateException agg)
			{
				foreach (var inner in agg.InnerExceptions)
					walk(inner);
			}

			walk(e.InnerException);
		}
	}

	private static string getIntro(NonJsonResponseException ex)
		=> ex.HtmlTitle is null
			? CoreStrings.HtmlResponse_Intro
			: string.Format(CoreStrings.HtmlResponse_IntroWithTitle, ex.HtmlTitle);
}
