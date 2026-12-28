using LibationFileManager;
using LibationUiBase.Forms;
using LibationUiBase.Resources;
using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace LibationUiBase;

/// <summary>
/// Shared copy and file workflows for exporting/importing the portable file-conversion settings.
/// </summary>
public static class ConversionSettingsUi
{
	public static string SectionLabel => Strings.ConversionSettingsUi_SectionLabel;

	public static string SectionDescription => Strings.ConversionSettingsUi_SectionDescription;

	public static string ExportButtonText => Strings.ConversionSettingsUi_ExportButtonText;
	public static string ImportButtonText => Strings.ConversionSettingsUi_ImportButtonText;

	public static string ExportButtonToolTip => Strings.ConversionSettingsUi_ExportButtonToolTip;

	public static string ImportButtonToolTip => Strings.ConversionSettingsUi_ImportButtonToolTip;

	public static string ExportCaption => Strings.ConversionSettingsUi_ExportCaption;
	public static string ExportSucceededCaption => Strings.ConversionSettingsUi_ExportSucceededCaption;
	public static string ExportFailedCaption => Strings.ConversionSettingsUi_ExportFailedCaption;

	public static string ImportCaption => Strings.ConversionSettingsUi_ImportCaption;
	public static string ImportSucceededCaption => Strings.ConversionSettingsUi_ImportSucceededCaption;
	public static string ImportFailedCaption => Strings.ConversionSettingsUi_ImportFailedCaption;

	public static string ImportConfirmBody => Strings.ConversionSettingsUi_ImportConfirmBody;

	public static string ExportSucceededMessage(string filePath)
		=> string.Format(Strings.ConversionSettingsUi_ExportSucceeded, filePath);

	public static string ImportSucceededMessage(string filePath, ConversionSettingsImportResult result)
	{
		var message = new StringBuilder(string.Format(Strings.ConversionSettingsUi_ImportSucceeded, filePath));

		if (result.Notes.Count > 0)
		{
			message.Append("\r\n\r\n").Append(Strings.ConversionSettingsUi_Notes);
			foreach (var note in result.Notes)
				message.Append("\r\n- ").Append(note);
		}
		if (result.Warnings.Count > 0)
		{
			message.Append("\r\n\r\n").Append(Strings.ConversionSettingsUi_Warnings);
			foreach (var warning in result.Warnings)
				message.Append("\r\n- ").Append(warning);
		}
		return message.ToString();
	}

	/// <summary>Ask the user to confirm replacing their conversion settings. Returns true when they choose Yes.</summary>
	public static async Task<bool> ConfirmImportAsync(object? owner)
	{
		var confirm = await MessageBoxBase.Show(
			owner,
			ImportConfirmBody,
			ImportCaption,
			MessageBoxButtons.YesNo,
			MessageBoxIcon.Warning,
			defaultButton: MessageBoxDefaultButton.Button2);

		return confirm == DialogResult.Yes;
	}

	/// <summary>
	/// Export the conversion settings from <paramref name="config"/> to <paramref name="filePath"/>.
	/// Shows success/error. Caller obtains <paramref name="filePath"/> via a save-file dialog.
	/// </summary>
	public static async Task<bool> ExportToFileAsync(object? owner, Configuration config, string filePath)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

		try
		{
			var json = ConversionSettingsTransfer.ExportToJson(config);
			File.WriteAllText(filePath, json);
		}
		catch (Exception ex)
		{
			Serilog.Log.Logger.Warning(ex, "Conversion settings export failed");
			await MessageBoxBase.Show(
				owner,
				string.Format(Strings.ConversionSettingsUi_CouldNotExport, ex.Message),
				ExportFailedCaption,
				MessageBoxButtons.OK,
				MessageBoxIcon.Error);
			return false;
		}

		await MessageBoxBase.Show(
			owner,
			ExportSucceededMessage(filePath),
			ExportSucceededCaption,
			MessageBoxButtons.OK,
			MessageBoxIcon.Information);
		return true;
	}

	/// <summary>
	/// Import conversion settings from <paramref name="filePath"/> into <paramref name="config"/>.
	/// The file is fully validated before anything is written; on failure the configuration is unchanged.
	/// Shows success/error. Returns true when the import applied, so the caller can refresh its UI.
	/// </summary>
	public static async Task<bool> ImportFromFileAsync(object? owner, Configuration config, string filePath)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

		ConversionSettingsImportResult result;
		try
		{
			var json = File.ReadAllText(filePath);
			result = ConversionSettingsTransfer.ImportFromJson(config, json);
		}
		catch (InvalidConversionSettingsException ex)
		{
			Serilog.Log.Logger.Warning(ex, "Conversion settings import rejected");
			await MessageBoxBase.Show(
				owner,
				string.Format(Strings.ConversionSettingsUi_CouldNotImport, ex.Message),
				ImportFailedCaption,
				MessageBoxButtons.OK,
				MessageBoxIcon.Error);
			return false;
		}
		catch (Exception ex)
		{
			Serilog.Log.Logger.Warning(ex, "Conversion settings import failed");
			await MessageBoxBase.Show(
				owner,
				string.Format(Strings.ConversionSettingsUi_CouldNotReadFile, ex.Message),
				ImportFailedCaption,
				MessageBoxButtons.OK,
				MessageBoxIcon.Error);
			return false;
		}

		await MessageBoxBase.Show(
			owner,
			ImportSucceededMessage(filePath, result),
			ImportSucceededCaption,
			MessageBoxButtons.OK,
			result.HasWarnings ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
		return true;
	}
}