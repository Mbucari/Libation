using FileManager.NamingTemplate;
using FileManager.Resources;
using System;

namespace LibationFileManager.Templates;

public sealed class TemplateTags : ITemplateTag
{
	public string TagName { get; }
	public string DefaultValue { get; }
	public string Description => description();
	public string Display { get; }

	// Read when shown, since these tags are created before the UI language is known.
	private readonly Func<string> description;

	private TemplateTags(string tagName, Func<string> description, string? defaultValue = null, string? display = null)
	{
		TagName = tagName;
		this.description = description;
		DefaultValue = defaultValue ?? $"<{tagName}>";
		Display = display ?? $"<{tagName}>";
	}

	public static TemplateTags ChCount { get; } = new("ch count", () => CoreStrings.TemplateTag_ChCount);
	public static TemplateTags ChTitle { get; } = new("ch title", () => CoreStrings.TemplateTag_ChTitle);
	public static TemplateTags ChNumber { get; } = new("ch#", () => CoreStrings.TemplateTag_ChNumber);
	public static TemplateTags ChNumber0 { get; } = new("ch# 0", () => CoreStrings.TemplateTag_ChNumber0);

	public static TemplateTags Id { get; } = new("id", () => CoreStrings.TemplateTag_Id);
	public static TemplateTags Title { get; } = new("title", () => CoreStrings.TemplateTag_Title);
	public static TemplateTags TitleShort { get; } = new("title short", () => CoreStrings.TemplateTag_TitleShort);
	public static TemplateTags AudibleTitle { get; } = new("audible title", () => CoreStrings.TemplateTag_AudibleTitle);
	public static TemplateTags AudibleSubtitle { get; } = new("audible subtitle", () => CoreStrings.TemplateTag_AudibleSubtitle);
	public static TemplateTags Author { get; } = new("author", () => CoreStrings.TemplateTag_Author);
	public static TemplateTags FirstAuthor { get; } = new("first author", () => CoreStrings.TemplateTag_FirstAuthor);
	public static TemplateTags Narrator { get; } = new("narrator", () => CoreStrings.TemplateTag_Narrator);
	public static TemplateTags FirstNarrator { get; } = new("first narrator", () => CoreStrings.TemplateTag_FirstNarrator);
	public static TemplateTags Series { get; } = new("series", () => CoreStrings.TemplateTag_Series);
	public static TemplateTags FirstSeries { get; } = new("first series", () => CoreStrings.TemplateTag_FirstSeries);
	public static TemplateTags SeriesNumber { get; } = new("series#", () => CoreStrings.TemplateTag_SeriesNumber);
	public static TemplateTags Minutes { get; } = new("minutes", () => CoreStrings.TemplateTag_Minutes);
	public static TemplateTags Bitrate { get; } = new("bitrate", () => CoreStrings.TemplateTag_Bitrate);
	public static TemplateTags SampleRate { get; } = new("samplerate", () => CoreStrings.TemplateTag_SampleRate);
	public static TemplateTags Channels { get; } = new("channels", () => CoreStrings.TemplateTag_Channels);
	public static TemplateTags Codec { get; } = new("codec", () => CoreStrings.TemplateTag_Codec);
	public static TemplateTags FileVersion { get; } = new("file version", () => CoreStrings.TemplateTag_FileVersion);
	public static TemplateTags LibationVersion { get; } = new("libation version", () => CoreStrings.TemplateTag_LibationVersion);
	public static TemplateTags Account { get; } = new("account", () => CoreStrings.TemplateTag_Account);
	public static TemplateTags AccountNickname { get; } = new("account nickname", () => CoreStrings.TemplateTag_AccountNickname);
	public static TemplateTags Tag { get; } = new("tag", () => CoreStrings.TemplateTag_Tag);
	public static TemplateTags FirstTag { get; } = new("first tag", () => CoreStrings.TemplateTag_FirstTag);
	public static TemplateTags Locale { get; } = new("locale", () => CoreStrings.TemplateTag_Locale);
	public static TemplateTags YearPublished { get; } = new("year", () => CoreStrings.TemplateTag_YearPublished);
	public static TemplateTags Language { get; } = new("language", () => CoreStrings.TemplateTag_Language);
	public static TemplateTags LanguageShort { get; } = new("language short", () => CoreStrings.TemplateTag_LanguageShort);
	public static TemplateTags UI { get; } = new("ui", () => CoreStrings.TemplateTag_UI);
	public static TemplateTags OS { get; } = new("os", () => CoreStrings.TemplateTag_OS);

	public static TemplateTags FileDate { get; } = new("file date", () => CoreStrings.TemplateTag_FileDate, $"<file date [{CommonFormatters.DefaultDateFormat}]>", "<file date [...]>");
	public static TemplateTags DatePublished { get; } = new("pub date", () => CoreStrings.TemplateTag_DatePublished, $"<pub date [{CommonFormatters.DefaultDateFormat}]>", "<pub date [...]>");

	public static TemplateTags DateAdded { get; } =
		new("date added", () => CoreStrings.TemplateTag_DateAdded, $"<date added [{CommonFormatters.DefaultDateFormat}]>", "<date added [...]>");

	public static TemplateTags IfSeries { get; } = new("if series", () => CoreStrings.TemplateTag_IfSeries, "<if series-><-if series>", "<if series->...<-if series>");
	public static TemplateTags IfPodcast { get; } = new("if podcast", () => CoreStrings.TemplateTag_IfPodcast, "<if podcast-><-if podcast>", "<if podcast->...<-if podcast>");

	public static TemplateTags IfPodcastParent { get; } = new("if podcastparent", () => CoreStrings.TemplateTag_IfPodcastParent, "<if podcastparent-><-if podcastparent>",
		"<if podcastparent->...<-if podcastparent>");

	public static TemplateTags IfBookseries { get; } = new("if bookseries", () => CoreStrings.TemplateTag_IfBookseries, "<if bookseries-><-if bookseries>", "<if bookseries->...<-if bookseries>");
	public static TemplateTags IfAbridged { get; } = new("if abridged", () => CoreStrings.TemplateTag_IfAbridged, "<if abridged-><-if abridged>", "<if abridged->...<-if abridged>");
	public static TemplateTags Has { get; } = new("has", () => CoreStrings.TemplateTag_Has, "<has -><-has>", "<has PROPERTY->...<-has>");
	public static TemplateTags Is { get; } = new("is", () => CoreStrings.TemplateTag_Is, "<is -><-is>", "<is PROPERTY->...<-is>");

	public static TemplateTags Cmp { get; } = new("cmp", () => CoreStrings.TemplateTag_Cmp, "<cmp -><-cmp>",
		"<cmp PROPERTY OP PROPERTY->...<-cmp>");
}
