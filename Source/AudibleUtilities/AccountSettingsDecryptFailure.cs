using AudibleApi.Authorization;
using FileManager.Resources;

namespace AudibleUtilities;

/// <summary>
/// Libation-facing helpers when AccountsSettings.json contains encrypted tokens
/// that cannot be unlocked on this OS/machine (common when copying Windows config into Docker).
/// </summary>
public static class AccountSettingsDecryptFailure
{
	public static string LoadErrorCaption => CoreStrings.AccountDecrypt_ErrorLoading;

	public const string FaqUrl
		= "https://getlibation.com/docs/frequently-asked-questions#docker-finds-no-new-books-failed-to-decrypt-existingaccesstoken";

	private static string[] ThingsToTryBullets =>
	[
		CoreStrings.AccountDecrypt_KeepEncrypted,
		CoreStrings.AccountDecrypt_ConvertToPlaintext,
		CoreStrings.AccountDecrypt_ReAuthenticate,
		string.Format(CoreStrings.AccountDecrypt_Details, FaqUrl),
	];

	/// <summary>
	/// True when <paramref name="ex"/> (or an inner exception) is a decrypt failure from identity token JSON.
	/// </summary>
	public static bool TryFindInTree(Exception ex, out IdentityTokenDecryptException? match)
	{
		ArgumentNullException.ThrowIfNull(ex);
		IdentityTokenDecryptException? found = null;
		walk(ex);
		match = found;
		return found is not null;

		void walk(Exception? e)
		{
			if (e is null || found is not null)
				return;

			if (e is IdentityTokenDecryptException decryptEx)
			{
				found = decryptEx;
				return;
			}

			if (e is AggregateException agg)
			{
				foreach (var inner in agg.InnerExceptions)
					walk(inner);
			}

			walk(e.InnerException);
		}
	}

	public static IEnumerable<string> GetExplainerLines(Exception ex)
	{
		ArgumentNullException.ThrowIfNull(ex);

		yield return CoreStrings.AccountDecrypt_CouldNotDecrypt;
		yield return CoreStrings.AccountDecrypt_KeyDoesNotTravel;
		if (TryFindInTree(ex, out var decryptEx) && decryptEx is not null)
			yield return string.Format(CoreStrings.AccountDecrypt_UnderlyingError, decryptEx.Message.TrimEnd('.'));
		yield return string.Empty;
		yield return CoreStrings.ThingsToTry;
		foreach (var bullet in ThingsToTryBullets)
			yield return "• " + bullet;
	}

	public static string GetExplainerBody(Exception ex)
		=> string.Join("\r\n", GetExplainerLines(ex));

	/// <summary>
	/// Dialog body after backup-and-empty recovery when load failed due to token decrypt.
	/// </summary>
	public static string GetRecoveredDialogBody(Exception ex, string backupPath)
	{
		ArgumentNullException.ThrowIfNull(ex);
		ArgumentException.ThrowIfNullOrWhiteSpace(backupPath);

		return string.Format(CoreStrings.AccountDecrypt_Recovered, GetExplainerBody(ex), backupPath);
	}
}
