using System;
using System.Threading;
using RpgGame.Localization;
using Yarn;
using Yarn.Markup;
using Yarn.Unity;

#nullable enable

namespace RpgGame.Dialogue
{
    /// <summary>
    /// Gives the dialogue its lines in the game's language (#43): English from the Yarn scripts, a translation from the
    /// language's own file under the line's id, so dialogue has gendered lines and the missing mark like every other text.
    /// Yarn's built-in provider has one text per line, and takes its language from the computer, not from the game.
    /// </summary>
    public sealed class TableLineProvider : LineProviderBehaviour
    {
        private readonly LineParser _parser = new();

        public override string LocaleCode
        {
            get => Languages.Current.Code;
            set => throw new NotSupportedException($"The language is set in {nameof(Languages)}.");
        }

        private void Awake()
        {
            var replacer = new BuiltInMarkupReplacer(); // the same markup Yarn's own provider knows
            foreach (string marker in new[] { "select", "plural", "ordinal" }) _parser.RegisterMarkerProcessor(marker, replacer);
        }

        public override YarnTask<LocalizedLine> GetLocalizedLineAsync(Line line, CancellationToken cancellationToken)
        {
            string source = YarnProject!.lineMetadata?.GetShadowLineSource(line.ID) ?? line.ID; // a #shadow: line repeats another's text
            string text = GameText.Translate(source, YarnProject.baseLocalization.GetLocalizedString(source)!);
            return YarnTask.FromResult(new LocalizedLine
            {
                Text = _parser.ParseString(LineParser.ExpandSubstitutions(text, line.Substitutions), LocaleCode),
                RawText = text,
                TextID = line.ID,
                Metadata = YarnProject.lineMetadata?.GetMetadata(line.ID) ?? Array.Empty<string>(),
            });
        }

        public override void RegisterMarkerProcessor(string attributeName, IAttributeMarkerProcessor markerProcessor) =>
            _parser.RegisterMarkerProcessor(attributeName, markerProcessor);

        public override void DeregisterMarkerProcessor(string attributeName) => _parser.DeregisterMarkerProcessor(attributeName);
    }
}
