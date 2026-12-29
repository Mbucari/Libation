using AaxDecrypter;
using FileManager.Resources;
using FileManager;
using LibationFileManager.Templates;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace LibationFileManager;

/// <summary>
/// Portable JSON export/import for the file-conversion settings: naming templates, replacement
/// characters, audio quality and fix-up options. Paths, accounts, tokens, Audiobookshelf
/// credentials, window/grid layout and other machine-specific settings are never included.
/// </summary>
public static class ConversionSettingsTransfer
{
	public const string FormatName = "Libation.ConversionSettings";
	public const int FormatVersion = 1;
	public const string DefaultFileName = "libation-conversion-settings.json";

	private const string FormatProperty = "format";
	private const string VersionProperty = "version";
	private const string SettingsProperty = "settings";

	/// <summary>Upper bound for <see cref="ReplacementCharacters.Replacements"/> entries accepted on import.</summary>
	public const int MaxReplacementEntries = 100;

	private const int MinMinimumFileDuration = 0;
	/// <summary>Both settings UIs cap the minimum chapter duration at 120 seconds.</summary>
	private const int MaxMinimumFileDuration = 120;
	private const int MinMaximumFileDuration = 0;
	/// <summary>Both settings UIs cap the maximum chapter duration at 7200 seconds.</summary>
	private const int MaxMaximumFileDuration = 7200;
	private const int MinLameBitrate = 16;
	private const int MaxLameBitrate = 320;
	private const int MinLameVBRQuality = 0;
	private const int MaxLameVBRQuality = 9;

	public static string ExportToJson(Configuration config)
	{
		ArgumentNullException.ThrowIfNull(config);

		var settings = new JObject();
		foreach (var setting in SettingDefinitions)
			settings[setting.Name] = setting.ToToken(setting.Read(config));

		var root = new JObject
		{
			[FormatProperty] = FormatName,
			[VersionProperty] = FormatVersion,
			[SettingsProperty] = settings
		};
		return root.ToString(Formatting.Indented);
	}

	/// <summary>
	/// Validate every recognized setting present in <paramref name="json"/>, then apply them to
	/// <paramref name="config"/>. Settings that are absent from the file keep their current value;
	/// unknown settings are skipped. Throws <see cref="InvalidConversionSettingsException"/> without
	/// touching the configuration when the document is malformed, from an unsupported version, or
	/// contains an invalid value for a recognized setting.
	/// </summary>
	public static ConversionSettingsImportResult ImportFromJson(Configuration config, string json)
	{
		ArgumentNullException.ThrowIfNull(config);

		var context = new ImportContext();
		var changes = Parse(json, context);
		if (changes.Count == 0)
			return context.ToResult();

		var originals = new List<(SettingDefinition Setting, object? Value)>(changes.Count);
		foreach (var change in changes)
			originals.Add((change.Setting, change.Setting.Read(config)));

		var applied = 0;
		try
		{
			for (; applied < changes.Count; applied++)
				changes[applied].Setting.Write(config, changes[applied].Value);
		}
		catch
		{
			for (var i = applied - 1; i >= 0; i--)
			{
				try
				{
					originals[i].Setting.Write(config, originals[i].Value);
				}
				catch (Exception rollbackException)
				{
					Serilog.Log.Logger.Error(rollbackException, "Failed to restore conversion settings after a failed import");
				}
			}
			throw;
		}

		return context.ToResult();
	}

	#region setting table

	private delegate object? SettingValueParser(JToken token, string name, ImportContext context);

	private sealed class SettingDefinition
	{
		public required string Name { get; init; }
		public required Func<Configuration, object?> Read { get; init; }
		public required Action<Configuration, object?> Write { get; init; }
		public required SettingValueParser Parse { get; init; }
		public required Func<object?, JToken> ToToken { get; init; }
	}

	private readonly record struct PendingChange(SettingDefinition Setting, object? Value);

	private static SettingDefinition Define<T>(
		string name,
		Func<Configuration, T> read,
		Action<Configuration, T> write,
		Func<JToken, string, ImportContext, T> parse,
		Func<T, JToken>? toToken = null)
		=> new()
		{
			Name = name,
			Read = config => read(config),
			Write = (config, value) => write(config, (T)value!),
			Parse = (token, settingName, context) => parse(token, settingName, context),
			ToToken = value => toToken is null ? JToken.FromObject(value!) : toToken((T)value!)
		};

	private static SettingDefinition DefineBool(string name, Func<Configuration, bool> read, Action<Configuration, bool> write)
		=> Define(name, read, write, (token, settingName, _) => ParseBool(token, settingName), value => new JValue(value));

	private static SettingDefinition DefineInt(string name, Func<Configuration, int> read, Action<Configuration, int> write, int min, int max)
		=> Define(name, read, write, (token, settingName, _) => ParseInt(token, settingName, min, max), value => new JValue(value));

	private static SettingDefinition DefineEnum<TEnum>(string name, Func<Configuration, TEnum> read, Action<Configuration, TEnum> write)
		where TEnum : struct, Enum
		=> Define(name, read, write, (token, settingName, _) => ParseEnum<TEnum>(token, settingName), value => new JValue(value.ToString()));

	private static SettingDefinition DefineTemplate<TTemplate>(
		string name,
		Func<Configuration, string> read,
		Action<Configuration, string> write,
		bool normalizeFolderSeparators = false)
		where TTemplate : Templates.Templates, ITemplate, new()
		=> Define(name, read, write,
			(token, settingName, context) => ParseTemplateValue<TTemplate>(token, settingName, normalizeFolderSeparators, context),
			value => new JValue(normalizeFolderSeparators ? NormalizeFolderSeparators(value) : value));

	private static SettingDefinition DefineReplacementCharacters()
		=> Define(nameof(Configuration.ReplacementCharacters),
			config => config.ReplacementCharacters,
			(config, value) => config.ReplacementCharacters = value,
			(token, settingName, context) => ParseReplacementCharacters(token, settingName, context),
			value => JToken.FromObject(PrepareReplacementsForExport(value)));

	private static readonly SettingDefinition[] SettingDefinitions =
	[
		DefineTemplate<Templates.Templates.FolderTemplate>(nameof(Configuration.FolderTemplate),
			config => config.FolderTemplate, (config, value) => config.FolderTemplate = value, normalizeFolderSeparators: true),
		DefineTemplate<Templates.Templates.FileTemplate>(nameof(Configuration.FileTemplate),
			config => config.FileTemplate, (config, value) => config.FileTemplate = value),
		DefineTemplate<Templates.Templates.ChapterFileTemplate>(nameof(Configuration.ChapterFileTemplate),
			config => config.ChapterFileTemplate, (config, value) => config.ChapterFileTemplate = value),
		DefineTemplate<Templates.Templates.ChapterTitleTemplate>(nameof(Configuration.ChapterTitleTemplate),
			config => config.ChapterTitleTemplate, (config, value) => config.ChapterTitleTemplate = value),
		DefineReplacementCharacters(),
		DefineEnum<Configuration.DownloadQuality>(nameof(Configuration.FileDownloadQuality),
			config => config.FileDownloadQuality, (config, value) => config.FileDownloadQuality = value),
		DefineBool(nameof(Configuration.AllowLibationFixup),
			config => config.AllowLibationFixup, (config, value) => config.AllowLibationFixup = value),
		DefineBool(nameof(Configuration.CreateCueSheet),
			config => config.CreateCueSheet, (config, value) => config.CreateCueSheet = value),
		DefineBool(nameof(Configuration.RetainAaxFile),
			config => config.RetainAaxFile, (config, value) => config.RetainAaxFile = value),
		DefineBool(nameof(Configuration.SplitFilesByChapter),
			config => config.SplitFilesByChapter, (config, value) => config.SplitFilesByChapter = value),
		DefineInt(nameof(Configuration.MinimumFileDuration),
			config => Math.Clamp(config.MinimumFileDuration, MinMinimumFileDuration, MaxMinimumFileDuration),
			(config, value) => config.MinimumFileDuration = value,
			MinMinimumFileDuration, MaxMinimumFileDuration),
		DefineInt(nameof(Configuration.MaximumFileDuration),
			config => Math.Clamp(config.MaximumFileDuration, MinMaximumFileDuration, MaxMaximumFileDuration),
			(config, value) => config.MaximumFileDuration = value,
			MinMaximumFileDuration, MaxMaximumFileDuration),
		DefineBool(nameof(Configuration.MergeOpeningAndEndCredits),
			config => config.MergeOpeningAndEndCredits, (config, value) => config.MergeOpeningAndEndCredits = value),
		DefineBool(nameof(Configuration.StripUnabridged),
			config => config.StripUnabridged, (config, value) => config.StripUnabridged = value),
		DefineBool(nameof(Configuration.UseBookDescriptionAsComment),
			config => config.UseBookDescriptionAsComment, (config, value) => config.UseBookDescriptionAsComment = value),
		DefineBool(nameof(Configuration.StripAudibleBrandAudio),
			config => config.StripAudibleBrandAudio, (config, value) => config.StripAudibleBrandAudio = value),
		DefineBool(nameof(Configuration.UseWidevine),
			config => config.UseWidevine, (config, value) => config.UseWidevine = value),
		DefineBool(nameof(Configuration.Request_xHE_AAC),
			config => config.Request_xHE_AAC, (config, value) => config.Request_xHE_AAC = value),
		DefineBool(nameof(Configuration.DecryptToLossy),
			config => config.DecryptToLossy, (config, value) => config.DecryptToLossy = value),
		DefineBool(nameof(Configuration.MoveMoovToBeginning),
			config => config.MoveMoovToBeginning, (config, value) => config.MoveMoovToBeginning = value),
		Define(nameof(Configuration.MaxSampleRate),
			config => config.MaxSampleRate,
			(config, value) => config.MaxSampleRate = value,
			(token, settingName, _) => ParseSampleRate(token, settingName),
			value => new JValue(value.ToString())),
		DefineBool(nameof(Configuration.LameTargetBitrate),
			config => config.LameTargetBitrate, (config, value) => config.LameTargetBitrate = value),
		DefineEnum<NAudio.Lame.EncoderQuality>(nameof(Configuration.LameEncoderQuality),
			config => config.LameEncoderQuality, (config, value) => config.LameEncoderQuality = value),
		DefineBool(nameof(Configuration.LameDownsampleMono),
			config => config.LameDownsampleMono, (config, value) => config.LameDownsampleMono = value),
		DefineInt(nameof(Configuration.LameBitrate),
			config => config.LameBitrate, (config, value) => config.LameBitrate = value,
			MinLameBitrate, MaxLameBitrate),
		DefineBool(nameof(Configuration.LameConstantBitrate),
			config => config.LameConstantBitrate, (config, value) => config.LameConstantBitrate = value),
		DefineBool(nameof(Configuration.LameMatchSourceBR),
			config => config.LameMatchSourceBR, (config, value) => config.LameMatchSourceBR = value),
		DefineInt(nameof(Configuration.LameVBRQuality),
			config => config.LameVBRQuality, (config, value) => config.LameVBRQuality = value,
			MinLameVBRQuality, MaxLameVBRQuality),
		DefineBool(nameof(Configuration.DownloadCoverArt),
			config => config.DownloadCoverArt, (config, value) => config.DownloadCoverArt = value),
		DefineBool(nameof(Configuration.CombineNestedChapterTitles),
			config => config.CombineNestedChapterTitles, (config, value) => config.CombineNestedChapterTitles = value),
		DefineBool(nameof(Configuration.DownloadClipsBookmarks),
			config => config.DownloadClipsBookmarks, (config, value) => config.DownloadClipsBookmarks = value),
		DefineEnum<Configuration.ClipBookmarkFormat>(nameof(Configuration.ClipsBookmarksFileFormat),
			config => config.ClipsBookmarksFileFormat, (config, value) => config.ClipsBookmarksFileFormat = value),
		DefineEnum<Configuration.DateTimeSource>(nameof(Configuration.CreationTime),
			config => config.CreationTime, (config, value) => config.CreationTime = value),
		DefineEnum<Configuration.DateTimeSource>(nameof(Configuration.LastWriteTime),
			config => config.LastWriteTime, (config, value) => config.LastWriteTime = value),
		DefineBool(nameof(Configuration.SaveMetadataToFile),
			config => config.SaveMetadataToFile, (config, value) => config.SaveMetadataToFile = value),
		DefineBool(nameof(Configuration.UseCoverAsFolderIcon),
			config => config.UseCoverAsFolderIcon, (config, value) => config.UseCoverAsFolderIcon = value),
	];

	private static readonly Dictionary<string, SettingDefinition> SettingsByName
		= SettingDefinitions.ToDictionary(setting => setting.Name, StringComparer.Ordinal);

	#endregion

	#region export helpers

	/// <summary>
	/// Windows folder templates use '\' as a folder separator. Export and import them as '/' so the
	/// same template keeps its folders on Windows, Linux and macOS. Backslashes inside &lt;...&gt; tags
	/// are format-string escapes and must be kept verbatim.
	/// </summary>
	private static string NormalizeFolderSeparators(string template)
	{
		if (template.IndexOf('\\') < 0)
			return template;

		var builder = new StringBuilder(template.Length);
		var inTag = false;
		var quote = '\0';

		for (var i = 0; i < template.Length; i++)
		{
			var c = template[i];
			if (inTag)
			{
				builder.Append(c);
				if (c == '\\' && i + 1 < template.Length)
				{
					builder.Append(template[++i]);
				}
				else if (quote != '\0')
				{
					if (c == quote)
						quote = '\0';
				}
				else if (c is '\'' or '"')
				{
					quote = c;
				}
				else if (c == '>')
				{
					inTag = false;
				}
			}
			else if (c == '<')
			{
				inTag = true;
				builder.Append(c);
			}
			else
			{
				builder.Append(c == '\\' ? '/' : c);
			}
		}

		return builder.ToString();
	}

	/// <summary>
	/// A saved configuration may contain duplicate replacement rows (older WinForms editor allowed
	/// creating them). Export deterministically keeps the first entry per character and skips entries
	/// that import would reject, so an exported file can always be imported again.
	/// </summary>
	private static ReplacementCharacters PrepareReplacementsForExport(ReplacementCharacters replacements)
	{
		var source = replacements.Replacements;
		if (source.Count < Replacement.FIXED_COUNT)
			return ReplacementCharacters.Default(ntfs: OperatingSystem.IsWindows());

		var result = new List<Replacement>(Math.Min(source.Count, MaxReplacementEntries));
		var seenChars = new HashSet<char>();

		for (var i = 0; i < Replacement.FIXED_COUNT; i++)
		{
			var entry = source[i];
			result.Add(new Replacement(entry.CharacterToReplace, entry.ReplacementString, entry.Description) { Mandatory = true });
			seenChars.Add(entry.CharacterToReplace);
		}

		for (var i = Replacement.FIXED_COUNT; i < source.Count && result.Count < MaxReplacementEntries; i++)
		{
			var entry = source[i];
			if (entry.CharacterToReplace == default || char.IsControl(entry.CharacterToReplace))
				continue;
			if (!seenChars.Add(entry.CharacterToReplace))
				continue;

			result.Add(new Replacement(entry.CharacterToReplace, entry.ReplacementString, entry.Description));
		}

		return new ReplacementCharacters { Replacements = result };
	}

	#endregion

	#region import

	private sealed class ImportContext
	{
		private readonly List<string> _notes = [];
		private readonly List<string> _warnings = [];

		public void AddNote(string note) => _notes.Add(note);
		public void AddWarning(string warning) => _warnings.Add(warning);
		public ConversionSettingsImportResult ToResult() => new(_notes, _warnings);
	}

	private static List<PendingChange> Parse(string json, ImportContext context)
	{
		if (string.IsNullOrWhiteSpace(json))
			throw new InvalidConversionSettingsException(CoreStrings.ConversionSettings_FileIsEmpty);

		JObject root;
		try
		{
			using var stringReader = new StringReader(json);
			using var jsonReader = new JsonTextReader(stringReader) { DateParseHandling = DateParseHandling.None };
			if (JToken.ReadFrom(jsonReader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error }) is not JObject parsedRoot)
				throw new InvalidConversionSettingsException(CoreStrings.ConversionSettings_NotASettingsFile);
			while (jsonReader.Read())
			{
				if (jsonReader.TokenType != JsonToken.Comment)
					throw new InvalidConversionSettingsException(CoreStrings.ConversionSettings_UnexpectedContent);
			}
			root = parsedRoot;
		}
		catch (InvalidConversionSettingsException)
		{
			throw;
		}
		catch (Newtonsoft.Json.JsonException ex)
		{
			throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_NotValidJson, ex.Message));
		}

		foreach (var property in root.Properties())
		{
			if (property.Name is not (FormatProperty or VersionProperty or SettingsProperty))
				throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_UnknownTopLevelProperty, property.Name));
		}

		if (root[FormatProperty]?.Type is not JTokenType.String || (string?)root[FormatProperty] != FormatName)
			throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_ExpectedFormat, FormatProperty, FormatName));

		if (root[VersionProperty] is not JValue { Type: JTokenType.Integer } versionToken)
			throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_MissingVersion, VersionProperty));
		long version;
		try
		{
			version = versionToken.Value<long>();
		}
		catch (OverflowException)
		{
			throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_NewerVersion, versionToken, FormatVersion));
		}
		if (version > FormatVersion)
			throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_NewerVersion, version, FormatVersion));
		if (version != FormatVersion)
			throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_UnsupportedVersion, version, FormatVersion));

		if (root[SettingsProperty] is not JObject settings)
			throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_MissingSettings, SettingsProperty));

		var changes = new List<PendingChange>();
		var presentNames = new HashSet<string>(StringComparer.Ordinal);
		var unknownNames = new List<string>();

		foreach (var property in settings.Properties())
		{
			if (!SettingsByName.TryGetValue(property.Name, out var definition))
			{
				unknownNames.Add(property.Name);
				continue;
			}

			presentNames.Add(property.Name);
			var value = definition.Parse(property.Value, definition.Name, context);
			changes.Add(new PendingChange(definition, value));
		}

		if (unknownNames.Count > 0)
			context.AddNote(string.Format(CoreStrings.ConversionSettings_SkippedUnknown, string.Join(", ", unknownNames)));

		var missingNames = SettingDefinitions
			.Select(setting => setting.Name)
			.Where(name => !presentNames.Contains(name))
			.ToList();
		if (missingNames.Count > 0)
			context.AddNote(string.Format(CoreStrings.ConversionSettings_KeptCurrent, string.Join(", ", missingNames)));

		return changes;
	}

	private static string ParseTemplateValue<TTemplate>(JToken token, string name, bool normalizeFolderSeparators, ImportContext context)
		where TTemplate : Templates.Templates, ITemplate, new()
	{
		var text = ParseSettingString(token, name);
		if (normalizeFolderSeparators)
		{
			var normalized = NormalizeFolderSeparators(text);
			if (!string.Equals(text, normalized, StringComparison.Ordinal))
			{
				context.AddNote(string.Format(CoreStrings.ConversionSettings_NormalizedSeparators, name));
				text = normalized;
			}
		}

		if (!Templates.Templates.TryGetTemplate<TTemplate>(text, out var template) || template.Errors.Any())
		{
			var details = template is null ? "" : string.Join(" ", template.Errors);
			throw new InvalidConversionSettingsException(
				string.IsNullOrWhiteSpace(details)
				? string.Format(CoreStrings.ConversionSettings_InvalidTemplate, name)
				: string.Format(CoreStrings.ConversionSettings_InvalidTemplateDetails, name, details));
		}
		return text;
	}

	private static ReplacementCharacters ParseReplacementCharacters(JToken token, string settingName, ImportContext context)
	{
		if (token is not JObject obj)
			throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_MustBeObjectWithReplacement, settingName));

		foreach (var property in obj.Properties())
		{
			if (property.Name != nameof(Replacement))
				throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_UnknownProperty, settingName, property.Name));
		}

		if (obj[nameof(Replacement)] is not JArray array)
			throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_MustContainReplacement, settingName));

		if (array.Count < Replacement.FIXED_COUNT || array.Count > MaxReplacementEntries)
			throw new InvalidConversionSettingsException(
				string.Format(CoreStrings.ConversionSettings_EntryCount, settingName, Replacement.FIXED_COUNT, MaxReplacementEntries));

		var fixedDefaults = ReplacementCharacters.Default(ntfs: false).Replacements;
		var entries = new List<Replacement>(array.Count);
		var seenChars = new HashSet<char>();

		for (var i = 0; i < array.Count; i++)
		{
			var entryName = $"{settingName}[{i}]";
			if (array[i] is not JObject item)
				throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_EntryMustBeObject, entryName));

			foreach (var property in item.Properties())
			{
				if (property.Name is not (nameof(Replacement.CharacterToReplace) or nameof(Replacement.ReplacementString) or nameof(Replacement.Description)))
					throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_EntryUnknownProperty, entryName, property.Name));
			}

			var character = ParseReplacementChar(item, entryName);
			var replacementText = ParseString(item, nameof(Replacement.ReplacementString), entryName);
			var description = ParseString(item, nameof(Replacement.Description), entryName);

			if (i < Replacement.FIXED_COUNT)
			{
				if (character != fixedDefaults[i].CharacterToReplace || description != fixedDefaults[i].Description)
					throw new InvalidConversionSettingsException(
						string.Format(CoreStrings.ConversionSettings_EntryMustBeRequired, entryName, fixedDefaults[i].Description));

				seenChars.Add(character);
				var safeText = EnsureSafeFixedReplacement(i, character, description, replacementText, context);
				entries.Add(new Replacement(character, safeText, description) { Mandatory = true });
			}
			else
			{
				if (character == default || char.IsControl(character))
					throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_MustBePrintable, $"{entryName}.{nameof(Replacement.CharacterToReplace)}"));
				if (!seenChars.Add(character))
					throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_ListedTwice, $"{entryName}.{nameof(Replacement.CharacterToReplace)}", character));

				if (ReplacementCharacters.ContainsInvalidFilenameChar(replacementText))
				{
					var fallback = FindSafeDefaultReplacement(character);
					if (fallback is null)
					{
						context.AddWarning(
							string.Format(CoreStrings.ConversionSettings_ReplacementSkipped, DescribeEntry(character, description)));
						continue;
					}

					context.AddWarning(
						string.Format(CoreStrings.ConversionSettings_ReplacementChanged, DescribeEntry(character, description), DescribeText(fallback)));
					replacementText = fallback;
				}

				entries.Add(new Replacement(character, replacementText, description));
			}
		}

		return new ReplacementCharacters { Replacements = entries };
	}

	private static string EnsureSafeFixedReplacement(int index, char character, string description, string replacementText, ImportContext context)
	{
		if (!ReplacementCharacters.ContainsInvalidFilenameChar(replacementText))
			return replacementText;

		var fallback = FindSafeFixedDefault(index)
			?? (IsSafeReplacementText("_") ? "_" : string.Empty);
		context.AddWarning(
			string.Format(CoreStrings.ConversionSettings_ReplacementChanged, DescribeEntry(character, description), DescribeText(fallback)));
		return fallback;
	}

	private static bool IsSafeReplacementText(string text)
		=> !ReplacementCharacters.ContainsInvalidFilenameChar(text);

	private static IEnumerable<ReplacementCharacters> DefaultTables()
	{
		yield return ReplacementCharacters.Default(ntfs: OperatingSystem.IsWindows());
		yield return ReplacementCharacters.Default(ntfs: true);
		yield return ReplacementCharacters.Default(ntfs: false);
		yield return ReplacementCharacters.LoFiDefault(ntfs: true);
		yield return ReplacementCharacters.LoFiDefault(ntfs: false);
		yield return ReplacementCharacters.Barebones(ntfs: true);
		yield return ReplacementCharacters.Barebones(ntfs: false);
	}

	private static string? FindSafeFixedDefault(int index)
	{
		foreach (var table in DefaultTables())
		{
			if (table.Replacements.Count > index && IsSafeReplacementText(table.Replacements[index].ReplacementString))
				return table.Replacements[index].ReplacementString;
		}
		return null;
	}

	private static string? FindSafeDefaultReplacement(char character)
	{
		foreach (var table in DefaultTables())
		{
			foreach (var replacement in table.Replacements)
			{
				if (replacement.CharacterToReplace == character && IsSafeReplacementText(replacement.ReplacementString))
					return replacement.ReplacementString;
			}
		}
		return null;
	}

	private static string DescribeEntry(char character, string description)
		=> $"'{character}' ({description})";

	private static string DescribeText(string text)
		=> text.Length == 0 ? CoreStrings.ConversionSettings_EmptyText : $"'{text}'";

	private static char ParseReplacementChar(JObject item, string entryName)
	{
		var token = item[nameof(Replacement.CharacterToReplace)]
			?? throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_EntryIsMissing, entryName, nameof(Replacement.CharacterToReplace)));
		if (token.Type is not JTokenType.String || token.Value<string>() is not { Length: 1 } text)
			throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_MustBeSingleCharacter, $"{entryName}.{nameof(Replacement.CharacterToReplace)}"));
		return text[0];
	}

	private static string ParseString(JObject obj, string name, string? owner = null)
	{
		var prefix = owner is null ? "" : owner + ".";
		var token = obj[name] ?? throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_MissingSetting, $"{prefix}{name}"));
		return ParseSettingString(token, $"{prefix}{name}");
	}

	private static string ParseSettingString(JToken token, string name)
	{
		if (token.Type is not JTokenType.String || token.Value<string>() is not string value)
			throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_MustBeString, name));
		return value;
	}

	private static bool ParseBool(JToken token, string name)
	{
		if (token.Type is not JTokenType.Boolean)
			throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_MustBeBool, name));
		return token.Value<bool>();
	}

	private static int ParseInt(JToken token, string name, int min, int max)
	{
		if (token.Type is not JTokenType.Integer)
			throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_MustBeWholeNumber, name, min, max));

		long value;
		try
		{
			value = token.Value<long>();
		}
		catch (OverflowException)
		{
			throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_MustBeWholeNumber, name, min, max));
		}

		if (value < min || value > max)
			throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_OutOfRange, name, min, max, value));
		return (int)value;
	}

	private static T ParseEnum<T>(JToken token, string name) where T : struct, Enum
	{
		if (token.Type is not JTokenType.String || token.Value<string>() is not string text)
			throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_MustBeOneOf, name, string.Join(", ", Enum.GetNames<T>())));

		if (!Enum.GetNames<T>().Contains(text, StringComparer.Ordinal))
			throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_UnsupportedValue, name, text, string.Join(", ", Enum.GetNames<T>())));
		return Enum.Parse<T>(text);
	}

	private static AAXClean.SampleRate ParseSampleRate(JToken token, string name)
	{
		var supported = Enum.GetValues<AAXClean.SampleRate>()
			.Where(r => r >= AAXClean.SampleRate.Hz_8000 && r <= AAXClean.SampleRate.Hz_48000)
			.ToArray();
		var supportedNames = supported.Select(r => r.ToString()).ToArray();

		if (token.Type is not JTokenType.String || token.Value<string>() is not string text || !supportedNames.Contains(text, StringComparer.Ordinal))
			throw new InvalidConversionSettingsException(string.Format(CoreStrings.ConversionSettings_UnsupportedValueExpected, name, string.Join(", ", supportedNames)));
		return Enum.Parse<AAXClean.SampleRate>(text);
	}

	#endregion
}

/// <summary>Notes and warnings produced by a successful conversion settings import.</summary>
public sealed class ConversionSettingsImportResult
{
	/// <summary>Informational messages, such as skipped unknown settings or settings kept at their current value.</summary>
	public IReadOnlyList<string> Notes { get; }
	/// <summary>Adjustments made to imported values, such as replacement characters that were not legal filenames here.</summary>
	public IReadOnlyList<string> Warnings { get; }
	public bool HasWarnings => Warnings.Count > 0;

	internal ConversionSettingsImportResult(IReadOnlyList<string> notes, IReadOnlyList<string> warnings)
	{
		Notes = notes;
		Warnings = warnings;
	}
}

/// <summary>The imported conversion settings file is malformed or contains invalid or unsupported values.</summary>
public sealed class InvalidConversionSettingsException : Exception
{
	public InvalidConversionSettingsException(string message) : base(message) { }
}