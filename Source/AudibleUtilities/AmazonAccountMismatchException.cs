using System;

namespace AudibleUtilities;

/// <summary>
/// Thrown when an interactive re-login completes against a different Amazon customer ID
/// (<c>CustomerInfo.UserId</c>) than the one previously recorded for the Libation <see cref="Account"/>.
/// Carries only non-secret string identifiers so structured logging cannot leak credentials.
/// </summary>
public sealed class AmazonAccountMismatchException : Exception
{
	public string AccountId { get; }
	public string? AccountName { get; }
	public string? LocaleName { get; }
	public string ExpectedAmazonAccountId { get; }
	public string ActualAmazonAccountId { get; }
	public string? MatchedOtherAccountId { get; }
	public string? MatchedOtherAccountName { get; }

	public AmazonAccountMismatchException(
		Account account,
		string expectedAmazonAccountId,
		string actualAmazonAccountId,
		Account? matchedOtherAccount = null)
		: base(formatMessage(account, matchedOtherAccount))
	{
		ArgumentNullException.ThrowIfNull(account);
		AccountId = account.AccountId;
		AccountName = account.AccountName;
		LocaleName = account.Locale?.Name;
		ExpectedAmazonAccountId = expectedAmazonAccountId;
		ActualAmazonAccountId = actualAmazonAccountId;
		MatchedOtherAccountId = matchedOtherAccount?.AccountId;
		MatchedOtherAccountName = matchedOtherAccount?.AccountName;
	}

	private static string formatMessage(Account account, Account? matchedOtherAccount)
	{
		var label = string.IsNullOrWhiteSpace(account.AccountName) || string.Equals(account.AccountName, account.AccountId, StringComparison.OrdinalIgnoreCase)
			? $"'{account.AccountId}'"
			: $"'{account.AccountName}' ({account.AccountId})";
		var locale = account.Locale?.Name ?? "unknown";

		var msg =
			$"Signed into a different Amazon account than expected for {label} ({locale}). " +
			"Your browser may already be signed into another Amazon account — try signing in again using a private/incognito window.";

		if (matchedOtherAccount is not null)
		{
			var otherLabel = string.IsNullOrWhiteSpace(matchedOtherAccount.AccountName) || string.Equals(matchedOtherAccount.AccountName, matchedOtherAccount.AccountId, StringComparison.OrdinalIgnoreCase)
				? $"'{matchedOtherAccount.AccountId}'"
				: $"'{matchedOtherAccount.AccountName}' ({matchedOtherAccount.AccountId})";
			msg += $" (This sign-in matched another Libation account: {otherLabel}.)";
		}

		return msg;
	}
}
