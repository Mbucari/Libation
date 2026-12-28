using Avalonia.Controls;
using Avalonia.Threading;
using LibationFileManager;
using LibationUiBase;
using LibationUiBase.Forms;
using System.Threading.Tasks;

namespace LibationAvalonia.Dialogs;

public partial class RemoveToTrashDialog : DialogWindow
{
	public bool ShowEveryTime { get; private set; } = true;

	public RemoveToTrashDialog()
	{
		InitializeComponent();
		ControlToFocusOnShow = okButton;
	}

	public RemoveToTrashDialog(string title, string message, string checkboxText, bool initialChecked) : this()
	{
		Title = title;
		messageTextBlock.Text = message;
		showEveryTimeTextBlock.Text = checkboxText;
		showEveryTimeCheckBox.IsChecked = initialChecked;
	}

	private void OkButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
		=> SaveAndClose();

	protected override void SaveAndClose()
	{
		ShowEveryTime = showEveryTimeCheckBox.IsChecked == true;
		Close(DialogResult.OK);
	}

	public static Task<bool> ShowAsync(Window? owner, string title, string message, string checkboxText, bool initialChecked)
		=> Dispatcher.UIThread.InvokeAsync(async () =>
		{
			owner = owner?.IsLoaded is true ? owner : null;
			var dialog = new RemoveToTrashDialog(title, message, checkboxText, initialChecked);
			await MessageBox.DisplayWindow(dialog, owner);
			return dialog.ShowEveryTime;
		});

	public static Task<bool> ShowIfNeededAsync(Window? owner, int removedCount)
		=> RemoveToTrashNoticeUi.ShowIfNeededAsync(removedCount, Configuration.Instance,
			(title, message, checkboxText, initialChecked) => ShowAsync(owner, title, message, checkboxText, initialChecked));
}