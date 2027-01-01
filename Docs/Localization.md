# Languages

How the game's texts are translated (#43): where a text lives, how to write a translation, how to switch a language on,
and how to add another. The Czech words themselves are agreed in the glossary, `Docs/CzechGlossary.md`.

## Where the texts are

Each language is one text file in `Assets/_Project/Resources/Localization/` (`en.txt`, `cs.txt`), one `key = text` per
line. Open it in any editor and save it as UTF-8.

| Text | Its English is in | Its key in a translation |
|---|---|---|
| UI label ("Quit Game") | `en.txt` | the same key: `quit.button` |
| A data asset's text | the asset | `<asset>.<field>`: `Interaction.NothingComesOfIt` |
| A line of dialogue | the Yarn script | its line id: `line:mira_ask_rest` |
| A time, age or number in words | built in code (`EnglishWords`) | `time.21:40`, `age.hours.3`, `age.half_days.3` (a day and a half), `number.2`, `layers.2` |

- `\n` is a line break. `{0}` is a blank the game fills in; a translation has the same blanks and may move them.
- `#` starts a comment line.
- **A text that depends on the player's gender** is two lines instead of one, `<key>.m` and `<key>.f`:
  `some.key.m = Přišel jsem.` and `some.key.f = Přišla jsem.`
- A missing text shows in English with `‹EN›` in front. The game never stops because of it.

In code, a label is `GameText.Get("quit.button")`, and a data asset's text `GameText.Of(asset, field, english)`. In the
scene builder, `UiTextButton` and `ShowText` take the key. `TranslationTests` fails when a text is written in code
(rule C4), a key doesn't exist, a blank is missing or a gendered text has only one version.

A line of dialogue needs its own `#line:` id in the Yarn script before it is translated. Without one, Yarn makes an id
from the file and the line's place, which changes when the script does.

## Trying an unfinished language

`@released = no` at the top of its file keeps it out of normal builds: it isn't offered, isn't chosen on a Czech
computer, and is ignored even if a development build remembered it. The editor and development builds do offer it:

- **Debug panel (F4) → Language**: the first button goes to the next language, the second to the other gender. The case
  starts again. The editor remembers the choice, also for the next time you press Play.
- **The first screen**, in a development build: a row of languages, and the question which forms to use.

The tests always run in English, except those that test another language.

## Switching a language on

1. Translate everything. `TranslationTests.AReleasedLanguage_HasEveryText` prints what is missing, and its list
   `NotInTheTablesYet` says what can't be translated yet.
2. Set `@released = yes` in the language's file. From then on that same test fails for every gap.

Players with a system in that language then start in it, and the first screen offers the choice to everyone.

## Adding a language

Copy `en.txt` to `<code>.txt` and change the lines at the top: `@code`, `@name` (the language's own name), `@system`
(Unity's name for it in [SystemLanguage](https://docs.unity3d.com/ScriptReference/SystemLanguage.html)),
`@released = no`, and `@gendered = yes` if its texts depend on the player's gender. No code changes. The UI font, Noto
Sans, covers Latin, Greek and Cyrillic; a language in another script also needs a font.
