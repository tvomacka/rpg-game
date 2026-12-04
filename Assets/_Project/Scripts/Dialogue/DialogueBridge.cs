using System;
using RpgGame.Investigation;
using Yarn.Unity;

namespace RpgGame.Dialogue
{
    /// <summary>
    /// What Yarn scripts can ask of the case and do to it. Plain C# so it's EditMode-testable; <see cref="CaseDialogue"/>
    /// registers it on the scene's DialogueRunner.
    /// <list type="bullet">
    /// <item><c>&lt;&lt;add_clue "id"&gt;&gt;</c>: the player meets that clue, through <see cref="CaseState.Notice"/>, the same
    /// path inspection uses, so a skill finding (Medicine on Mira) is tried and recorded the same way.</item>
    /// <item><c>has_clue("id")</c>, <c>has_finding("id")</c>: what the journal holds.</item>
    /// <item><c>skill("Medicine")</c>: the player is trained in that skill right now.</item>
    /// <item><c>{finding("id")}</c>: the recorded finding line, exactly as the journal has it ("[Medicine] …"); empty if none.</item>
    /// <item><c>{fact("key")}</c>, <c>{fact_time("key")}</c>: a fact from the case data, as a value or a time in words,
    /// so dialogue never types a fact again (owner rule).</item>
    /// <item><c>presented()</c>: the journal entry just presented (#24), which a person's <c>*_Present</c> node reacts to.</item>
    /// </list>
    /// An unknown clue id, skill or fact key throws: a typo must not quietly hide an option forever.
    /// </summary>
    public sealed class DialogueBridge
    {
        public const string AddClueCommand = "add_clue";
        public const string HasClueFunction = "has_clue";
        public const string HasFindingFunction = "has_finding";
        public const string SkillFunction = "skill";
        public const string FindingFunction = "finding";
        public const string FactFunction = "fact";
        public const string FactTimeFunction = "fact_time";
        public const string PresentedFunction = "presented";

        /// <summary>Every function the bridge registers, for the script checks.</summary>
        public static readonly string[] FunctionNames =
            { HasClueFunction, HasFindingFunction, SkillFunction, FindingFunction, FactFunction, FactTimeFunction, PresentedFunction };

        /// <summary>
        /// The journal topic (its id) the player presented last (#24, #29); <c>presented()</c> in Yarn. Set just before
        /// the person's <c>*_Present</c> node runs, which picks their reaction from it, and from which lines the topic
        /// has (<c>has_clue</c>: every clue is a line of exactly one topic). Empty before anything was presented.
        /// </summary>
        public string Presented { get; set; } = string.Empty;

        private readonly CaseState _state;
        private readonly PlayerSkills _skills;

        public DialogueBridge(CaseState state, PlayerSkills skills)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _skills = skills ?? throw new ArgumentNullException(nameof(skills));
            if (state.Definition == null) throw new ArgumentException("The case state has no case definition.", nameof(state));
        }

        private CaseDefinition Case => _state.Definition;

        /// <summary>
        /// Registers the command and functions. Yarn Spinner 3.3 keeps runtime registrations in one static registry
        /// shared by every DialogueRunner, so the scene's owner must <see cref="Unregister"/> on destroy; otherwise a
        /// reloaded scene would find the names taken, still bound to the old scene's case.
        /// Lambdas, not method groups: Yarn treats a named instance method as an action on a scene object found by name.
        /// </summary>
        public void Register(IActionRegistration runner)
        {
            runner.AddCommandHandler(AddClueCommand, (Action<string>)(id => AddClue(id)));
            runner.AddFunction(HasClueFunction, (Func<string, bool>)(id => HasClue(id)));
            runner.AddFunction(HasFindingFunction, (Func<string, bool>)(id => HasFinding(id)));
            runner.AddFunction(SkillFunction, (Func<string, bool>)(name => Skill(name)));
            runner.AddFunction(FindingFunction, (Func<string, string>)(id => Finding(id)));
            runner.AddFunction(FactFunction, (Func<string, string>)(key => Fact(key)));
            runner.AddFunction(FactTimeFunction, (Func<string, string>)(key => FactTime(key)));
            runner.AddFunction(PresentedFunction, (Func<string>)(() => Presented ?? string.Empty));
        }

        /// <summary>The journal holds this topic (an unknown id is simply not held: presenting must never throw).</summary>
        public bool IsInJournal(string topicId) => !string.IsNullOrEmpty(topicId) && _state.HasTopic(Case.FindTopic(topicId));

        /// <summary>A journal topic's title as the journal shows it.</summary>
        public string Title(string topicId) => ClueText.Title(Case.FindTopic(topicId), Case);

        /// <summary>Removes what <see cref="Register"/> added to Yarn's shared registry. Call once per Register.</summary>
        public static void Unregister()
        {
            ActionInvoker.RemoveCommandHandler(AddClueCommand);
            foreach (string f in FunctionNames) ActionInvoker.RemoveFunction(f);
        }

        /// <summary><c>&lt;&lt;add_clue "id"&gt;&gt;</c>. Returns true if the skill finding was revealed just now.</summary>
        public bool AddClue(string id) => _state.Notice(Clue(id), _skills);

        public bool HasClue(string id) => _state.HasClue(Clue(id));

        public bool HasFinding(string id) => _state.HasFinding(Clue(id));

        /// <summary>Trained in <paramref name="name"/> ("Medicine", "Arcane Sense") right now: the rank every MVP check asks for.</summary>
        public bool Skill(string name) => _skills.Passes(new SkillCheck(ParseSkill(name)));

        /// <summary>
        /// The finding line as shown and written ("[Medicine] …"), escaped for Yarn markup so the brackets show.
        /// Empty until the finding is recorded: dialogue shows only what the journal holds.
        /// </summary>
        public string Finding(string id)
        {
            ClueDefinition clue = Clue(id);
            if (!_state.HasFinding(clue)) return string.Empty;
            return EscapeMarkup(ClueText.Finding(clue, Case) ?? string.Empty);
        }

        public string Fact(string key) => Resolve("{" + key + "}", key);

        /// <summary>An "H:MM" fact as a time in words: "twenty to ten".</summary>
        public string FactTime(string key) => Resolve("{time:" + key + "}", key);

        /// <summary>Yarn reads [ and ] as markup after inline values are put in, so text shown as-is escapes them.</summary>
        public static string EscapeMarkup(string text) =>
            text?.Replace("[", "\\[").Replace("]", "\\]") ?? string.Empty;

        public static Skill ParseSkill(string name)
        {
            string wanted = Normalise(name);
            foreach (Skill s in Enum.GetValues(typeof(Skill)))
                if (Normalise(SkillNames.Of(s)) == wanted || Normalise(s.ToString()) == wanted)
                    return s;
            throw new ArgumentException($"Dialogue asked about an unknown skill '{name}'.");
        }

        private ClueDefinition Clue(string id) =>
            Case.FindClue(id) ?? throw new ArgumentException($"Dialogue refers to clue '{id}', which isn't in case '{Case.Id}'.");

        private string Resolve(string placeholder, string key)
        {
            string value = ClueFacts.Resolve(placeholder, Case);
            if (value == placeholder || CaseValidation.Unresolved(value) != null)
                throw new ArgumentException($"Dialogue refers to fact '{key}', which no clue in case '{Case.Id}' has.");
            return EscapeMarkup(value);
        }

        private static string Normalise(string s) => (s ?? string.Empty).Replace(" ", string.Empty).ToLowerInvariant();
    }
}
