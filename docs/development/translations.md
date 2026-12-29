# Translations

Chardonnay, the main Libation app, reads its UI text from two files:

- `Source/LibationUiBase/Resources/Strings.resx`: windows, menus, dialogs and most messages.
- `Source/FileManager/Resources/CoreStrings.resx`: text from the projects below LibationUiBase, which can't see `Strings`. Settings tooltips, naming template tags and warnings, scan, login, download and upload messages.

A translation is a copy of both files with the values translated. Libation Classic and the CLI stay English.

## Adding UI text

Put user-facing text in `Strings.resx`, not inline. In a project that LibationUiBase references, use `CoreStrings.resx` and the `CoreStrings` class the same way:

- XAML: add `xmlns:res="using:LibationUiBase.Resources"` and write `Text="{x:Static res:Strings.TrashBinDialog_Restore}"`.
- C#: `Strings.TrashBinDialog_Restore`. The `Strings` class is generated at build time.
- Name keys after the file and the text: `<FileName>_<FirstWords>`.
- Text with values in it becomes `string.Format(Strings.Key, value)` with `{0}`, `{1}` holes. Say what each hole is in the entry's comment (`{0} = account name`), since translators can't see the code.

Write whole sentences. A translator can't reorder text that is glued together from pieces, and other languages change words around a number or a name.

- Counts: use `Counted.Books(n)` and `Counted.Titles(n)` from LibationUiBase, or a pair of entries, one for exactly one and one for the rest. Don't build plurals from English nouns.
- Choices like "this book" or "these books" get one entry each, not a swapped word.

Settings labels and enum names live in `[Description]` attributes in LibationFileManager, which can't see these resources. Show them through `SettingsText.Label(nameof(Configuration.X))` and `SettingsText.Of(value)`, and copy a new or changed description into `Strings.resx` as `Setting_<Property>` or `Enum_<Type>_<Member>`. `SettingsTextTests` fails until the copy matches. An enum member without a `[Description]` gets its member name as the English. When the UI shows a new enum type, add it to `EnumsShownInTheUi` in `SettingsTextTests` so its entries are checked too.

`CoreStrings` is English in every app until the app sets `CoreStrings.Culture` to null, which Chardonnay does at startup. So Classic, the CLI and Hangover can share this text and stay English. Two more things to watch there:

- Read the text when it is shown, not into a static field. Some of these types are created before the UI language is known.
- Don't compare against translated text, and don't save it. Compare a type or an enum instead. The `"Cancelled"` and `"Validation failed"` statuses are compared, so they stay inline.

Settings help text is looked up by name: `Help_<Property>` in `CoreStrings.resx`, read with `Configuration.GetHelpText(nameof(Configuration.X))`.

Text that is not translated on purpose stays inline:

- log messages, and exception messages that only appear in the log or in an error's technical details,
- messages only the CLI prints,
- `Program.Main` and the crash handler in LibationAvalonia. They must work even when an interrupted upgrade left an older `LibationUiBase.dll` behind (see [#2001](https://github.com/rmcrackan/Libation/issues/2001)), so they must not name `Strings`, `UiLanguage` or any other type that is new in LibationUiBase. Calling types that already existed, like `CrashLogMessage`, is fine,
- search keywords and template tags, which users type.

Text left inline elsewhere still works. It just stays English in every language.

## Adding a language

1. Copy `Strings.resx` to `Strings.<language>.resx` in the same folder, for example `Strings.pt-BR.resx`, and `CoreStrings.resx` to `CoreStrings.<language>.resx` in its folder.
2. Translate each `<value>`. Leave `{0}`-style holes in place, though you can move them within the text. The `<comment>` says what each one is.
3. Build. The translation lands in a `<language>` folder next to the app, and Settings > Important Settings > Language lists it. A new choice takes effect on the next start, and Libation offers to restart. By default Libation follows the system language.

Untranslated entries fall back to English. Dates and numbers follow the system's regional settings, not the chosen language.

Longer text should fit: dialogs wrap, scroll or widen when a label runs long. If something is cut off, report it with a screenshot.

## Not translated yet

- A few names shown as-is: log levels, bookmark file formats.
- The technical details of an error, such as exception messages and stack traces.
- Messages shown before settings load, such as "Libation is already running", which use the system language.
- The crash dialog's title, opening line and report steps, on purpose. Its paragraph about the log file is translated.
- Data grid column headers aren't cut to fit. In a long language they clip until the column is widened.
- Plurals have two forms, one and other. Languages with more forms, or with grammatical gender, may read awkwardly in places.
