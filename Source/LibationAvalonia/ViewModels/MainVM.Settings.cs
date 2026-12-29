using Avalonia.Controls;
using LibationFileManager;
using LibationUiBase;
using LibationUiBase.Forms;
using ReactiveUI;
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Input;
using LibationUiBase.Resources;

namespace LibationAvalonia.ViewModels;

partial class MainVM
{
	public string FindBetterQualityBooksTip => Configuration.GetHelpText("FindBetterQualityBooks");
	public bool MenuBarVisible { get => field; set => this.RaiseAndSetIfChanged(ref field, value); } = !Configuration.IsMacOs;
	public ICommand LaunchHangover { get; private set; } = null!;

	private void Configure_Settings()
	{
		LaunchHangover = ReactiveCommand.CreateFromTask(LaunchHangoverAsync);

		if (App.Current is Avalonia.Application app &&
			NativeMenu.GetMenu(app)?.Items[0] is NativeMenuItem aboutMenu)
			aboutMenu.Command = ReactiveCommand.CreateFromTask(ShowAboutAsync);
	}

	public Task ShowAboutAsync() => new LibationAvalonia.Dialogs.AboutDialog().ShowDialog(MainWindow);
	public Task ShowAccountsAsync() => new LibationAvalonia.Dialogs.AccountsDialog().ShowDialog(MainWindow);
	public Task ShowSettingsAsync() => OfferRestartAfterAsync(() => new LibationAvalonia.Dialogs.SettingsDialog().ShowDialog(MainWindow));

	private int openLanguageFlows;
	private string? languageBeforeFlows;

	/// <summary>
	/// Runs something in which the user can change the UI language, then offers to restart if they did. Settings can
	/// be opened while the guided tour or the startup dialogs are still going, so only the last one to finish asks.
	/// </summary>
	public async Task OfferRestartAfterAsync(Func<Task> flow)
	{
		if (openLanguageFlows++ == 0)
			languageBeforeFlows = Configuration.Instance.UiLanguage;

		try
		{
			await flow();
		}
		finally
		{
			openLanguageFlows--;
		}

		if (openLanguageFlows == 0)
			await OfferRestartIfLanguageChangedAsync(languageBeforeFlows);
	}

	/// <summary>
	/// The UI language only changes at startup, so offer to restart once the user has picked another one. Not while
	/// the queue is running: restarting would stop its downloads. The queue is checked again after the answer,
	/// because a library scan can start it on its own.
	/// </summary>
	private async Task OfferRestartIfLanguageChangedAsync(string? previousLanguage)
	{
		var language = Configuration.Instance.UiLanguage;
		if (!UiLanguage.ChangeNeedsRestart(previousLanguage, language))
			return;

		// An in-app upgrade is waiting for Libation to close, and then starts it again by itself.
		if (File.Exists(InstallUpgradeManager.GetPendingStatePath(Configuration.ProcessDirectory)))
			return;

		var languageName = UiLanguage.ShownFor(language).NativeName;
		if (!ProcessQueue.Running)
		{
			var answer = await MessageBox.Show(
				MainWindow,
				string.Format(Strings.UiLanguage_RestartNow, languageName),
				Strings.UiLanguage_RestartCaption,
				MessageBoxButtons.YesNo,
				MessageBoxIcon.Question);

			if (answer is not DialogResult.Yes)
				return;
		}

		if (ProcessQueue.Running)
		{
			await MessageBox.Show(
				MainWindow,
				string.Format(Strings.UiLanguage_RestartLater, languageName),
				Strings.UiLanguage_RestartCaption,
				MessageBoxButtons.OK,
				MessageBoxIcon.Information);
			return;
		}

		App.Restart();
	}

	public async Task ShowTrashBinAsync()
	{
		await new LibationAvalonia.Dialogs.TrashBinDialog().ShowDialog(MainWindow);
		//Restoring or permanently deleting inside the dialog changes the count behind it.
		await RefreshBooksInTrashAsync();
	}
	public Task ShowFindBetterQualityBooksAsync() => new LibationAvalonia.Dialogs.FindBetterQualityBooksDialog().ShowDialog(MainWindow);

	private async Task LaunchHangoverAsync()
	{
		try
		{
			HangoverLauncher.Launch();
		}
		catch (Exception ex)
		{
			Serilog.Log.Logger.Error(ex, "Failed to launch Hangover");
			await MessageBox.Show(
				MainWindow,
				HangoverLauncher.GetLaunchFailureMessage(ex),
				Strings.MainVM_LaunchHangover,
				MessageBoxButtons.OK,
				MessageBoxIcon.Warning);
		}
	}

	public async Task StartWalkthroughAsync()
	{
		MenuBarVisible = true;
		await OfferRestartAfterAsync(() => new Walkthrough(MainWindow).RunAsync());
		MenuBarVisible = !Configuration.IsMacOs;
	}
}
