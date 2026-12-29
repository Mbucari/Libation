using DataLayer;
using Dinah.Core;
using FileManager.Resources;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ApplicationServices;

/// <summary>What to tell the user about titles a run held back, instead of the full warning per title per run.</summary>
public static class DeferredDownloadUserMessage
{
	/// <summary>
	/// A compact breakdown for the log, eg:
	/// "Audible denied a download license: 3, Audible has no downloadable audio yet: 1".
	/// </summary>
	public static string BuildLogBreakdown(IEnumerable<DeferredDownload> deferred)
	{
		var breakdown = string.Join(", ", GroupByKind(deferred).Select(g => $"{g.First().KindLabel}: {g.Count()}"));
		return breakdown is "" ? "none" : breakdown;
	}

	/// <summary>
	/// The lines a CLI run prints in place of a full warning per title. Says how many were held back, why,
	/// when the soonest will be attempted again, and how to override.
	/// </summary>
	public static IEnumerable<string> BuildCliSkippedLines(IReadOnlyCollection<DeferredDownload> skipped, DateTimeOffset now)
	{
		if (skipped.Count == 0)
			yield break;

		yield return $"Skipped {"title".PluralizeWithCount(skipped.Count)} that recently failed to download. Libation will try again by itself.";

		foreach (var group in GroupByKind(skipped))
			yield return $"  {group.First().KindLabel}: {group.Count()} (next attempt {DescribeWhen(group.Min(d => d.RetryAfter), now)})";

		yield return "  To try one now: libationcli liberate <ASIN>. For all of them: libationcli liberate --force.";
	}

	/// <summary>"in about 3 hours" / "in about 12 days (9/14/2026)" - a summary should not need a clock to read.</summary>
	public static string DescribeWhen(DateTimeOffset when, DateTimeOffset now)
	{
		var wait = when - now;

		if (wait <= TimeSpan.Zero)
			return CoreStrings.DeferredDownload_OnTheNextRun;
		if (wait < TimeSpan.FromHours(1))
		{
			var minutes = Math.Max(1, (int)wait.TotalMinutes);
			return string.Format(minutes == 1 ? CoreStrings.DeferredDownload_InOneMinute : CoreStrings.DeferredDownload_InMinutes, minutes);
		}

		// Rounded to hours first, so a wait of exactly one day does not read as 23 or 24 hours depending on
		// how long the run took to reach this line.
		var hours = (int)Math.Round(wait.TotalHours);
		if (hours < 24)
			return string.Format(hours == 1 ? CoreStrings.DeferredDownload_InOneHour : CoreStrings.DeferredDownload_InHours, hours);

		var days = (int)Math.Round(hours / 24d);
		return string.Format(days == 1 ? CoreStrings.DeferredDownload_InOneDay : CoreStrings.DeferredDownload_InDays, days, when.ToLocalTime());
	}

	private static IEnumerable<IGrouping<DownloadFailureKind, DeferredDownload>> GroupByKind(IEnumerable<DeferredDownload> deferred)
		=> deferred.GroupBy(d => d.Kind).OrderBy(g => g.Key);
}
