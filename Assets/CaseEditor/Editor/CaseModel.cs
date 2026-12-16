using System.Collections.Generic;
using System.Linq;

namespace CaseEditor
{
    /// <summary>
    /// A detective case as the case report sees it: plain data, no Unity types and no game names, so the tool can be
    /// moved out of this project later (#66). A game fills it from its own data through an <see cref="ICaseSource"/>.
    /// Step 2 (#67) edits the game's data and rebuilds this model, so the model is a view, never the place data is kept.
    /// </summary>
    public sealed class CaseModel
    {
        public string Id;
        public string Title;
        /// <summary>Every skill the game has, by display name. The skill-set check tries each combination.</summary>
        public List<string> Skills = new();
        public List<ClueModel> Clues = new();
        /// <summary>Where each clue is found: objects and conversation lines.</summary>
        public List<ClueSource> Sources = new();
        public List<FactModel> Facts = new();
        /// <summary>Every text that can insert facts, with the fact keys it uses.</summary>
        public List<TextUse> Texts = new();
        /// <summary>The answers the player can give when closing the case, each with the clues that point to it.</summary>
        public List<ConclusionModel> Conclusions = new();
        public List<EndingModel> Endings = new();

        public ClueModel FindClue(string id) => Clues.Find(c => c.Id == id);
        public IEnumerable<ClueSource> SourcesOf(string clueId) => Sources.Where(s => s.ClueId == clueId);
    }

    /// <summary>One thing the player can find: an observation, a statement, a skill reading or two entries side by side.</summary>
    public sealed class ClueModel
    {
        public string Id;
        public string Text;
        /// <summary>The text as the player reads it, facts filled in by the game; empty when the game gives none (#70).</summary>
        public string ShownText;
        /// <summary>Who said it, for a statement; empty for an observation.</summary>
        public string Speaker;
        /// <summary>The journal topic the clue is a line of, for reading the report.</summary>
        public string Topic;
        /// <summary>The case says it isn't needed for the right ending.</summary>
        public bool Optional;
        /// <summary>The skill its check asks for; null when it has no check.</summary>
        public string CheckSkill;
        /// <summary>Found at all only if the check passes; otherwise the check only adds a finding to it.</summary>
        public bool FoundOnlyIfCheckPasses;
        /// <summary>Recorded only once at least one of these clues is found. Empty: always.</summary>
        public List<string> RecordedOnlyAfterAnyOf = new();
        /// <summary>A contradiction: the two clues it puts side by side, both needed first. Empty: an ordinary clue.</summary>
        public List<string> SideBySide = new();

        public bool IsStatement => !string.IsNullOrWhiteSpace(Speaker);
        public bool IsContradiction => SideBySide.Count > 0;
        /// <summary><see cref="ShownText"/>, else <see cref="Text"/>.</summary>
        public string Readable => string.IsNullOrWhiteSpace(ShownText) ? Text : ShownText;
    }

    /// <summary>One place a clue is given: an object (its look or an action) or a conversation line.</summary>
    public sealed class ClueSource
    {
        public string ClueId;
        public SourceKind Kind;
        /// <summary>Where, for a person to find it: "Desk › Look at the bottle", "Conversation with Ann: Ann.txt:12 (Ann_Asked)".</summary>
        public string Where;
        /// <summary>The object or person, short, for the graph: "Desk", "Ann". Sources with the same place are one node.</summary>
        public string Place;
        /// <summary>Any one of these opens the source. None: the source is closed (a conversation node nobody reaches).</summary>
        public List<Route> Routes = new();

        /// <summary><see cref="Place"/>, or <see cref="Where"/> when the game gives no short name.</summary>
        public string PlaceName => string.IsNullOrWhiteSpace(Place) ? Where : Place;
    }

    public enum SourceKind
    {
        Object,
        Conversation,
    }

    /// <summary>
    /// One way to reach a source: every skill listed, and for each clue group at least one of its clues found.
    /// A route with nothing listed is always open.
    /// </summary>
    public sealed class Route
    {
        public List<string> Skills = new();
        public List<List<string>> ClueGroups = new();

        public static Route Open => new();

        public bool IsOpen => Skills.Count == 0 && ClueGroups.Count == 0;

        /// <summary>This route asks for everything <paramref name="other"/> asks for (and maybe more), so it is never needed when both exist.</summary>
        public bool Includes(Route other) =>
            other.Skills.All(Skills.Contains) &&
            other.ClueGroups.All(g => ClueGroups.Any(mine => mine.All(g.Contains)));

        public string Describe()
        {
            if (IsOpen) return "always";
            var parts = new List<string>();
            parts.AddRange(Skills.Select(s => $"[{s}]"));
            parts.AddRange(ClueGroups.Select(g => g.Count == 1 ? g[0] : "one of " + string.Join(", ", g)));
            return string.Join(" + ", parts);
        }
    }

    /// <summary>A value written once and inserted into texts by key.</summary>
    public sealed class FactModel
    {
        public string Key;
        public string Value;
        /// <summary>The clue (or other owner) that holds it.</summary>
        public string DefinedBy;
    }

    /// <summary>A text that inserts facts: where it is, and the keys it uses.</summary>
    public sealed class TextUse
    {
        public string Where;
        public string Text;
        public List<string> FactKeys = new();
        /// <summary>The clue the text belongs to (its text or its finding); empty for other texts.</summary>
        public string ClueId;
    }

    /// <summary>One answer to one question of the Close the case panel, and the clues that point to it.</summary>
    public sealed class ConclusionModel
    {
        public string Question;
        public string Answer;
        /// <summary>The right ending asks for this answer.</summary>
        public bool NeededForRightEnding;
        public List<string> SupportedBy = new();

        public string Name => NameOf(Question, Answer);

        /// <summary>How an answer is named everywhere, also in <see cref="EndingWay"/>.</summary>
        public static string NameOf(string question, string answer) => $"{question} {answer}";
    }

    public sealed class EndingModel
    {
        public string Id;
        public string Title;
        /// <summary>Right, partial or wrong, as the game names it.</summary>
        public string Outcome;
        public bool IsRight;
        /// <summary>What it needs, one line per way to reach it ("Who is responsible? Ann; How was it done? …").</summary>
        public List<string> Needs = new();
        /// <summary>The same as <see cref="Needs"/>, as answers, for the graph: any one way leads here.</summary>
        public List<EndingWay> Ways = new();
    }

    /// <summary>One way to an ending: one answer from each group (answers by <see cref="ConclusionModel.Name"/>). No groups: any answers.</summary>
    public sealed class EndingWay
    {
        public List<List<string>> OneOfEach = new();
    }
}
