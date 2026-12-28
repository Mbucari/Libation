using LibationFileManager;
using LibationUiBase.Resources;
using System;
using System.Threading.Tasks;

namespace LibationUiBase;

/// <summary>
/// Shared copy and rules for the notice shown after books are moved to the Trash Bin
/// (issue #1070). Removing from the library is a soft delete; the notice explains where
/// the books went and how to restore them, and remembers whether to show itself again.
/// </summary>
public static class RemoveToTrashNoticeUi
{
	public static string DialogTitle => Strings.RemoveToTrashNoticeUi_DialogTitle;
	public static string ShowEveryTimeText => Strings.RemoveToTrashNoticeUi_ShowEveryTime;

	public static bool ShouldShow(int removedCount, bool showNoticeSetting)
		=> removedCount > 0 && showNoticeSetting;

	public static string Message(int removedCount)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(removedCount, 1);

		return string.Format(removedCount == 1 ? Strings.RemoveToTrashNoticeUi_RemovedOneBook : Strings.RemoveToTrashNoticeUi_RemovedBooks, removedCount);
	}

	/// <summary>
	/// Shows the notice once for the whole batch when the setting allows it.
	/// <paramref name="showDialog"/> returns whether the "show every time" checkbox was left ticked.
	/// </summary>
	public static async Task<bool> ShowIfNeededAsync(
		int removedCount,
		Configuration config,
		Func<string, string, string, bool, Task<bool>> showDialog)
	{
		if (!ShouldShow(removedCount, config.ShowRemoveToTrashNotice))
			return false;

		bool showEveryTime = await showDialog(DialogTitle, Message(removedCount), ShowEveryTimeText, true);
		config.ShowRemoveToTrashNotice = showEveryTime;
		return true;
	}
}