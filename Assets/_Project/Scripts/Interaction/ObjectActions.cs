using System.Collections.Generic;
using RpgGame.Investigation;

namespace RpgGame.Interaction
{
    /// <summary>What presenting a journal topic to an object did (#30).</summary>
    public enum ObjectPresentOutcome
    {
        /// <summary>It unlocked a hidden action just now.</summary>
        Unlocked,
        /// <summary>It is one that unlocks an action, which was already unlocked.</summary>
        AlreadyUnlocked,
        /// <summary>Nothing: "Nothing comes of it." No cost, nothing recorded.</summary>
        Nothing,
    }

    /// <summary>
    /// The objects' action menus (#30) for one case: which hidden actions presenting has unlocked, which once-only actions
    /// are done, what was presented to which object, and whether presenting to objects was taught yet. Plain C# so the
    /// rules are EditMode-testable; <see cref="PlayerInteractor"/> owns the scene's instance (a restart resets it).
    /// </summary>
    public sealed class ObjectActions
    {
        /// <summary>"Look": every object's first action, its <see cref="InteractableDefinition.InspectText"/> and clues.</summary>
        public const string LookId = "look";
        public const string LookLabel = "Look";

        private readonly HashSet<(InteractableDefinition, string)> _unlocked = new();
        private readonly HashSet<(InteractableDefinition, string)> _done = new();
        private readonly HashSet<(InteractableDefinition, string)> _presented = new();

        /// <summary>Presenting to objects has been taught (once per case, the first time it's possible).</summary>
        public bool PresentHintShown { get; private set; }

        /// <summary>
        /// The actions the menu offers besides "Look", in their authored order: plain ones, hidden ones once unlocked,
        /// skill ones while the skill passes, things on a surface once it was looked at; a once-only action that was done
        /// is gone. A skill look replaces its plain look (owner, PR #34): while the skill passes, the skill version is offered
        /// in the plain one's place and the plain one isn't; otherwise only the plain one is.
        /// </summary>
        public List<ObjectAction> Available(InteractableDefinition def, PlayerSkills skills)
        {
            var list = new List<ObjectAction>();
            if (def?.Actions == null) return list;
            foreach (ObjectAction a in def.Actions)
            {
                if (a == null || string.IsNullOrEmpty(a.Id) || IsSkillLook(a)) continue; // offered in its plain look's place
                if (a.Once && IsDone(def, a.Id)) continue;
                if (a.AfterLook && !IsDone(def, LookId)) continue;
                if (a.IsHidden && !IsUnlocked(def, a.Id)) continue;
                if (!Passes(a, skills)) continue;
                list.Add(SkillLookFor(def, a, skills) ?? a);
            }

            return list;
        }

        public static bool IsSkillLook(ObjectAction a) => a != null && !string.IsNullOrEmpty(a.LooksAt);

        private static bool Passes(ObjectAction a, PlayerSkills skills) =>
            !a.Skill.HasCheck || (skills != null && skills.Passes(a.Skill));

        /// <summary>The skill look that replaces <paramref name="plain"/> right now (its skill passes); null if none.</summary>
        public static ObjectAction SkillLookFor(InteractableDefinition def, ObjectAction plain, PlayerSkills skills)
        {
            if (def?.Actions == null || plain == null) return null;
            foreach (ObjectAction a in def.Actions)
                if (IsSkillLook(a) && a.LooksAt == plain.Id && Passes(a, skills)) return a;
            return null;
        }

        /// <summary>
        /// What doing <paramref name="action"/> shows and records: its own text and clues; for a skill look, the plain look's
        /// text and clues followed by its own clues, whose skill finding the result then shows (never a repeat of the text).
        /// </summary>
        public static (string Text, ClueDefinition[] Clues) Result(InteractableDefinition def, ObjectAction action)
        {
            ObjectAction plain = IsSkillLook(action) ? def?.FindAction(action.LooksAt) : null;
            if (plain == null) return (action.Text, action.Clues ?? new ClueDefinition[0]);
            var clues = new List<ClueDefinition>(plain.Clues ?? new ClueDefinition[0]);
            foreach (ClueDefinition c in action.Clues ?? new ClueDefinition[0])
                if (!clues.Contains(c)) clues.Add(c);
            return (plain.Text, clues.ToArray());
        }

        /// <summary>The button label: a skill action is marked "[Medicine] …", like a [Skill] dialogue option.</summary>
        public static string Label(ObjectAction action) =>
            action == null ? string.Empty : action.Skill.HasCheck ? ClueText.SkillLine(action.Skill.Skill, action.Label) : action.Label;

        public bool IsUnlocked(InteractableDefinition def, string actionId) => _unlocked.Contains((def, actionId));
        public bool IsDone(InteractableDefinition def, string actionId) => _done.Contains((def, actionId));
        public bool IsPresented(InteractableDefinition def, string topicId) => _presented.Contains((def, topicId));

        /// <summary>
        /// What "Look" shows now: the object's inspect text, or once an action that changes it is done (the rug lifted),
        /// that action's <see cref="ObjectAction.LookTextAfter"/>. The last such action in authored order wins.
        /// </summary>
        public string LookText(InteractableDefinition def)
        {
            if (def == null) return string.Empty;
            string text = def.InspectText;
            if (def.Actions != null)
                foreach (ObjectAction a in def.Actions)
                    if (a != null && !string.IsNullOrEmpty(a.LookTextAfter) && IsDone(def, a.Id))
                        text = a.LookTextAfter;
            return text ?? string.Empty;
        }

        public void MarkDone(InteractableDefinition def, string actionId)
        {
            if (def != null && !string.IsNullOrEmpty(actionId)) _done.Add((def, actionId));
        }

        /// <summary>
        /// The player presents topic <paramref name="topicId"/> to the object. An authored pair unlocks its hidden action
        /// for good; anything else is <see cref="ObjectPresentOutcome.Nothing"/>, at no cost. <paramref name="action"/> is
        /// the action the topic unlocks (null for nothing).
        /// </summary>
        public ObjectPresentOutcome Present(InteractableDefinition def, string topicId, out ObjectAction action)
        {
            action = null;
            if (def == null || string.IsNullOrEmpty(topicId)) return ObjectPresentOutcome.Nothing;
            _presented.Add((def, topicId));
            if (def.Actions == null) return ObjectPresentOutcome.Nothing;
            foreach (ObjectAction a in def.Actions)
            {
                if (a == null || !a.IsHidden || !a.UnlockedBy.Contains(topicId)) continue;
                action = a;
                return _unlocked.Add((def, a.Id)) ? ObjectPresentOutcome.Unlocked : ObjectPresentOutcome.AlreadyUnlocked;
            }

            return ObjectPresentOutcome.Nothing;
        }

        /// <summary>
        /// True exactly once per case, the first time it's asked while presenting is possible (something is in the
        /// journal): the menu then teaches presenting to objects.
        /// </summary>
        public bool TryShowPresentHint(bool journalHasSomething)
        {
            if (PresentHintShown || !journalHasSomething) return false;
            PresentHintShown = true;
            return true;
        }
    }
}
