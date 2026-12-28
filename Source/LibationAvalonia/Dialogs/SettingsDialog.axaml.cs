using Avalonia.Controls;
using FileManager;
using LibationAvalonia.ViewModels.Settings;
using LibationFileManager;
using LibationUiBase;
using LibationUiBase.Forms;
using System;
using System.Linq;
using System.Threading.Tasks;
using LibationUiBase.Resources;

namespace LibationAvalonia.Dialogs;

public partial class SettingsDialog : DialogWindow
{
	private readonly SettingsVM settingsDisp;

	private readonly Configuration config = Design.IsDesignMode ? Configuration.CreateMockInstance() : Configuration.Instance;
	public SettingsDialog()
	{
		InitializeComponent();

		DataContext = settingsDisp = new(config);
	}

	/// <summary>
	/// Conversion settings were imported directly into <see cref="Configuration"/> from the
	/// Important settings tab. Refresh the conversion-related page view models so saving this
	/// dialog does not overwrite the imported values with stale page state.
	/// </summary>
	public void ReloadConversionSettings()
		=> settingsDisp.ReloadConversionSettings(config);

	private async Task<bool> ValidateBooksLocationAsync()
	{
		if (string.IsNullOrWhiteSpace(settingsDisp.ImportantSettings.BooksDirectory))
		{
			await MessageBox.Show(this.GetParentWindow(), Strings.SettingsDialog_CannotSetBooksLocationToBlank, Strings.SettingsDialog_LocationIsBlank, MessageBoxButtons.OK, MessageBoxIcon.Error);
			return false;
		}

		// Inside Flatpak only a few folders are shared with the host; the rest of $HOME is a tmpfs that
		// is wiped when Libation exits, so accepting a Books path there would silently lose books.
		if (!Configuration.IsPathPersistentUnderFlatpak(settingsDisp.ImportantSettings.GetBooksDirectory()))
		{
			await MessageBox.Show(
				this.GetParentWindow(),
				string.Format(
					Strings.SettingsDialog_FlatpakOnlyKeepsSomeFolders,
					string.Join(Environment.NewLine, new[] { Configuration.MyMusic, Configuration.MyDocs, Configuration.UserProfile }.Distinct())),
				Strings.SettingsDialog_BooksLocationIsNotKeptByFlatpak,
				MessageBoxButtons.OK,
				MessageBoxIcon.Error);
			return false;
		}

		return true;
	}

	protected override async Task SaveAndCloseAsync()
	{
		#region validation

		if (!await ValidateBooksLocationAsync())
			return;

		#endregion

		var tokenDecision = await settingsDisp.ImportantSettings.PromptOnSaveAsync(this);
		if (tokenDecision == TokenStorageSaveDecision.Abort)
			return;

		settingsDisp.SaveSettings(config);

		if (tokenDecision == TokenStorageSaveDecision.SavePreferenceAndConvert)
		{
			var converted = await settingsDisp.ImportantSettings.ConvertAfterSaveAsync(this);
			if (!converted)
				return;
		}

		await MessageBox.VerboseLoggingWarning_ShowIfTrue();
		await base.SaveAndCloseAsync();
	}

	public async void SaveButton_Clicked(object sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		if (!await ValidateBooksLocationAsync())
			return;

		LongPath lonNewBooks = settingsDisp.ImportantSettings.GetBooksDirectory();
		IsEnabled = false;
		try
		{
			await Task.Run(() => DirectoryCreator.Create(lonNewBooks));
		}
		catch (Exception ex)
		{
			await MessageBox.Show(this, string.Format(Strings.SettingsDialog_ErrorCreatingBooksLocation, ex.Message), Strings.SettingsDialog_ErrorCreatingDirectory, MessageBoxButtons.OK, MessageBoxIcon.Error);
			return;
		}
		finally
		{
			IsEnabled = true;
		}

		// Closed while waiting for the folder
		if (!IsVisible)
			return;

		await SaveAndCloseAsync();
	}
}
