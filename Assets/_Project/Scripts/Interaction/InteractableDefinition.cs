using System;
using System.Collections.Generic;
using RpgGame.Investigation;
using UnityEngine;

namespace RpgGame.Interaction
{
    public enum InteractionKind
    {
        Inspect,
        Talk,
    }

    /// <summary>
    /// One thing the player can do with an object besides "Look" (#30), shown in its action menu.
    /// <list type="bullet">
    /// <item>Hidden until unlocked: presenting one of <see cref="UnlockedBy"/> (journal topic ids) to the object unlocks
    /// it for good ("Lift the rug").</item>
    /// <item>A skill action ("[Medicine] …"): shown only while <see cref="Skill"/> passes, like a [Skill] dialogue option.</item>
    /// <item>Neither: always there.</item>
    /// </list>
    /// Doing it shows <see cref="Text"/> and makes the player meet <see cref="Clues"/> (the same path as Look, so skill
    /// findings are recorded the same way). Components with <see cref="IObjectActionHandler"/> on the object react to it.
    /// </summary>
    [Serializable]
    public sealed class ObjectAction
    {
        [Tooltip("Stable id, unique on this object. Handlers (the rug folding back) react to it.")]
        public string Id;

        [Tooltip("The button's label. A skill action gets its \"[Skill]\" mark added.")]
        public string Label;

        [Tooltip("What the popup shows when it's done. Facts as {key}, filled in from its clues and the case.")]
        [TextArea(2, 6)] public string Text;

        [Tooltip("Clues the player meets by doing it.")]
        public ClueDefinition[] Clues = new ClueDefinition[0];

        [Tooltip("Journal topic ids: presenting any of them to the object unlocks this action. Empty: not hidden.")]
        public List<string> UnlockedBy = new();

        [Tooltip("What the popup shows when a presented topic unlocks it. An observation, never a conclusion.")]
        [TextArea(2, 6)] public string UnlockText;

        [Tooltip("Shown only while this check passes (a [Skill] action). No check: no skill needed.")]
        public SkillCheck Skill;

        [Tooltip("A skill way of looking at a thing (owner, PR #34): the id of the plain look it replaces. While the skill " +
                 "passes, only this one is offered, in the plain look's place; its result is the plain look's text and clues, " +
                 "followed by the skill finding. Empty: an action of its own.")]
        public string LooksAt;

        [Tooltip("Gone from the menu once done (the rug can only be lifted once).")]
        public bool Once;

        [Tooltip("A thing on a surface (owner, PR #33): offered only once the object has been looked at, whose Look lists it.")]
        public bool AfterLook;

        [Tooltip("Once done, \"Look\" shows this instead of the object's inspect text (the rug, rolled back). Facts as {key}. " +
                 "Empty: Look is unchanged.")]
        [TextArea(2, 6)] public string LookTextAfter;

        public bool IsHidden => UnlockedBy != null && UnlockedBy.Count > 0;
    }

    /// <summary>
    /// What an interactable is and what clicking it does. One asset per object, so later milestones
    /// can attach clues (M3) and dialogue (M4) to the same asset.
    /// </summary>
    [CreateAssetMenu(menuName = "RpgGame/Interactable", fileName = "Interactable")]
    public sealed class InteractableDefinition : ScriptableObject
    {
        [Tooltip("Shown in the hover label and as the popup title.")]
        public string DisplayName;

        public InteractionKind Action = InteractionKind.Inspect;

        [Tooltip("Inspect only: the text \"Look\" shows.")]
        [TextArea(2, 6)] public string InspectText;

        [Tooltip("Inspect only: clues the player finds by looking at this. Several objects may grant the same clue; it's found once.")]
        public ClueDefinition[] Clues = new ClueDefinition[0];

        [Tooltip("Inspect only (#30): what else the action menu offers besides \"Look\" (hidden, skill or plain actions).")]
        public List<ObjectAction> Actions = new();

        [Tooltip("Talk only: the Yarn node that starts this person's dialogue. Empty: the placeholder talk line.")]
        public string DialogueNode;

        public ObjectAction FindAction(string id) => id == null ? null : Actions?.Find(a => a != null && a.Id == id);
    }
}
