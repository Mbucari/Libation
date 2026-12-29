using Avalonia.Controls;
using Dinah.Core;
using FileManager;
using LibationUiBase;
using LibationUiBase.Forms;
using LibationUiBase.Resources;
using System;

namespace LibationAvalonia.Dialogs;

public partial class MessageBoxAlertAdminDialog : DialogWindow
{
	public string ErrorDescription { get; set; } = "[Error message]\n[Error message]\n[Error message]";
	public string ExceptionMessage { get; set; } = "EXCEPTION MESSAGE!";

	public MessageBoxAlertAdminDialog()
	{
		InitializeComponent();
		ControlToFocusOnShow = this.FindControl<Button>(nameof(OkButton));

		if (Design.IsDesignMode)
			DataContext = this;
	}

	public MessageBoxAlertAdminDialog(string text, string caption, Exception exception) : this()
	{
		ErrorDescription = text;
		this.Title = caption;
		ExceptionMessage = ExceptionDisplay.FormatMessageAndStackTrace(exception);
		DataContext = this;
	}

	/// <summary>
	/// Shows the dialog's own text in the UI language. The crash handler doesn't call this and gets the English in the
	/// XAML, because it must work even when Strings can't be loaded. See issue #2001.
	/// </summary>
	public void ShowInUiLanguage()
	{
		ReportSteps.Text = Strings.MessageBoxAlertAdminDialog_ReportSteps;
		GithubLink.Text = Strings.MessageBoxAlertAdminDialog_GoToGithub;
		LogsLink.Text = Strings.MessageBoxAlertAdminDialog_OpenLogFilesFolder;
		OkButton.Content = Strings.MessageBox_OK;
	}

	private async void GoToGithub_Tapped(object sender, Avalonia.Input.TappedEventArgs e)
	{
		var url = "https://github.com/LibationOrg/Libation/issues";
		try
		{
			Go.To.Url(url);
		}
		catch
		{
			await MessageBox.Show(this, $"Error opening url\r\n{url}", "Error opening url", MessageBoxButtons.OK, MessageBoxIcon.Error);
		}
	}

	private async void GoToLogs_Tapped(object sender, Avalonia.Input.TappedEventArgs e)
	{
		try
		{
			Go.To.File(LibationFileManager.LogFileFilter.LogFilePath);
		}
		catch
		{
			LongPath dir = "";
			try
			{
				dir = LibationFileManager.Configuration.Instance.LibationFiles.Location;
				Go.To.Folder(dir.ShortPathName);
			}
			catch
			{
				await MessageBox.Show(this, $"Error opening folder\r\n{dir}", "Error opening folder", MessageBoxButtons.OK, MessageBoxIcon.Error);
			}
		}
	}

	public void OkButton_Clicked(object sender, Avalonia.Interactivity.RoutedEventArgs e)
	{
		SaveAndClose();
	}
}
