using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RpgGame.Dialogue;
using RpgGame.Investigation;
using UnityEditor;
using UnityEngine;
using Yarn;
using Yarn.Markup;
using Yarn.Unity;
using Object = UnityEngine.Object;

namespace RpgGame.Tests.EditMode
{
    /// <summary>
    /// Runs the first case's Yarn scripts without a scene (#50, rules T2 and T4): Yarn's own VM with the real
    /// <see cref="DialogueBridge"/> on a fresh <see cref="CaseState"/>, so dialogue rules are tested in EditMode.
    /// Options are picked by line id (<c>#line:</c> in the script) or tag, never by English text; the lines said are
    /// collected with their ids.
    /// <para>
    /// What it doesn't do is the scene's wiring: the dialogue window, the asked marks and menu order
    /// (<see cref="ConversationLog"/> through <see cref="DialogueUi"/>), the history's clue markers and the journal's
    /// notifications. Those stay in the PlayMode <c>FirstCaseDialogueTests</c>.
    /// </para>
    /// Yarn's variables (met, patience, watched) live as long as this object, like the scene's storage.
    /// </summary>
    public sealed class HeadlessDialogue : IDisposable, IDialogueResponder
    {
        private const string CasePath = "Assets/_Project/Data/Case/FirstCase.asset";
        private const string ProjectPath = "Assets/_Project/Dialogue/FirstCase.yarnproject";

        /// <summary>A line said, as the player reads it (facts filled in, speaker split off).</summary>
        public sealed class SaidLine
        {
            public string Id;
            public string Speaker;
            public string Text;
            public override string ToString() => $"{Id} {Speaker}: {Text}";
        }

        /// <summary>An option the player can pick now.</summary>
        public sealed class Option
        {
            public string Id;
            public string[] Tags;
            public string Text;
            internal int OptionId;
            public override string ToString() => $"{Id} \"{Text}\"";
        }

        public CaseDefinition Case { get; }
        public CaseState State { get; }
        public PlayerSkills Skills { get; }
        public DialogueBridge Bridge { get; }

        /// <summary>Every line said since this object was made, oldest first.</summary>
        public List<SaidLine> Lines { get; } = new();

        /// <summary>The lines of the current (or last) conversation.</summary>
        public IEnumerable<SaidLine> Conversation => Lines.Skip(_conversationStart);

        /// <summary>The options shown now, without the hidden way in to presenting; empty unless <see cref="IsWaitingOnOptions"/>.</summary>
        public IReadOnlyList<Option> Options => _options.Where(o => !o.Tags.Contains(DialogueUi.PresentOptionTag)).ToList();

        public bool IsRunning { get; private set; }
        public bool IsWaitingOnOptions => _choice != null;

        private readonly YarnProject _project;
        private readonly Yarn.Dialogue _dialogue;
        private readonly GameObject _storageHost;
        private readonly Dictionary<string, Delegate> _commands = new();
        private readonly Dictionary<string, Delegate> _functions = new();
        private readonly List<Option> _options = new();
        private TaskCompletionSource<int> _choice;
        private Task _run;
        private int _conversationStart;

        /// <summary>The first case, as the game starts it: both skills trained (owner, PR #34).</summary>
        public HeadlessDialogue()
        {
            Case = AssetDatabase.LoadAssetAtPath<CaseDefinition>(CasePath);
            _project = AssetDatabase.LoadAssetAtPath<YarnProject>(ProjectPath);
            Assert.That(Case, Is.Not.Null, $"No case at {CasePath}");
            Assert.That(_project != null && _project.Program != null, Is.True, $"{ProjectPath} has no program: the scripts don't compile");

            State = new CaseState(Case);
            Skills = new PlayerSkills(PlayerSkills.TrainedRank, PlayerSkills.TrainedRank);
            Bridge = new DialogueBridge(State, Skills);
            Bridge.Register(new Registration(this));

            _storageHost = new GameObject("HeadlessDialogueStorage") { hideFlags = HideFlags.HideAndDontSave };
            var storage = _storageHost.AddComponent<InMemoryVariableStorage>();
            storage.Program = _project.Program;
            _dialogue = new Yarn.Dialogue(storage) { Responder = this, Program = _project.Program };
            _dialogue.LogErrorMessage = m => Assert.Fail("Yarn: " + m);
        }

        public void Dispose() => Object.DestroyImmediate(_storageHost);

        /// <summary>Starts the person's node (as talking to them does) and runs until their options or the end.</summary>
        public void Talk(string node)
        {
            Assert.That(IsRunning, Is.False, "A conversation is already on");
            _conversationStart = Lines.Count;
            IsRunning = true;
            Step(() =>
            {
                _dialogue.SetNode(node, CancellationToken.None).AsTask().GetAwaiter().GetResult();
                _run = _dialogue.Start(CancellationToken.None).AsTask();
            });
        }

        /// <summary>Picks the option whose line id is <paramref name="lineId"/> (with or without "line:").</summary>
        public void Choose(string lineId) => Pick(Find(lineId) ?? throw Missing($"option {lineId}"));

        /// <summary>Picks the option tagged <paramref name="tag"/>.</summary>
        public void ChooseTagged(string tag) =>
            Pick(Options.FirstOrDefault(o => o.Tags.Contains(tag)) ?? throw Missing($"option tagged #{tag}"));

        /// <summary>"That's all for now": the option tagged #last, then on to the end.</summary>
        public void Leave()
        {
            ChooseTagged(DialogueUi.LastOptionTag);
            Assert.That(IsRunning, Is.False, "Leaving didn't end the conversation");
        }

        /// <summary>
        /// Presents a journal topic, as <see cref="DialogueUi.Present"/> does: only from the question menu, only a
        /// topic in the journal; <c>presented()</c> is set and the hidden #present option taken.
        /// </summary>
        public void Present(string topicId)
        {
            Assert.That(IsWaitingOnOptions, Is.True, "Presenting needs the question menu");
            Assert.That(Bridge.IsInJournal(topicId), Is.True, $"'{topicId}' isn't in the journal");
            Bridge.Presented = topicId;
            Pick(_options.FirstOrDefault(o => o.Tags.Contains(DialogueUi.PresentOptionTag)) ?? throw Missing("the #present option"));
        }

        public bool IsOffered(string lineId) => Find(lineId) != null;

        /// <summary>Whether the line <paramref name="lineId"/> was said in the current (or last) conversation.</summary>
        public bool Said(string lineId) => Conversation.Any(l => l.Id == Normalise(lineId));

        /// <summary>The line <paramref name="lineId"/> as last said in this conversation; fails if it wasn't.</summary>
        public SaidLine Line(string lineId) =>
            Conversation.LastOrDefault(l => l.Id == Normalise(lineId)) ?? throw Missing($"line {lineId}");

        private Option Find(string lineId) => Options.FirstOrDefault(o => o.Id == Normalise(lineId));

        private static string Normalise(string id) => id.StartsWith("line:") ? id : "line:" + id;

        private Exception Missing(string what) => new AssertionException(
            $"No {what}. Options: {string.Join(" | ", Options)}\nSaid:\n{string.Join("\n", Conversation)}");

        private void Pick(Option option)
        {
            TaskCompletionSource<int> choice = _choice;
            _choice = null;
            _options.Clear();
            Step(() => choice.SetResult(option.OptionId));
        }

        /// <summary>
        /// Runs Yarn until it waits on options or ends. Every handler below finishes at once, except options, which wait
        /// for <see cref="Pick"/>. With no synchronization context the VM's continuations run right here, not on a later
        /// editor tick.
        /// </summary>
        private void Step(Action action)
        {
            SynchronizationContext saved = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            try { action(); }
            finally { SynchronizationContext.SetSynchronizationContext(saved); }

            if (_run.IsFaulted) throw _run.Exception!.InnerException!;
            Assert.That(IsWaitingOnOptions || (!IsRunning && _run.IsCompleted), Is.True, "Yarn didn't run through to options or the end");
        }

        // ---------- IDialogueResponder: what the scene's DialogueRunner and DialogueUi do, without the window ----------

        ValueTask IDialogueResponder.HandleLine(Line line, CancellationToken token)
        {
            MarkupParseResult text = Render(line);
            string speaker = string.Empty;
            if (text.TryGetAttributeWithName("character", out MarkupAttribute who))
            {
                speaker = who.Properties["name"].StringValue;
                text = text.DeleteRange(who);
            }

            Lines.Add(new SaidLine { Id = line.ID, Speaker = speaker, Text = text.Text.Trim() });
            return default;
        }

        ValueTask<int> IDialogueResponder.HandleOptions(OptionSet options, CancellationToken token)
        {
            _options.Clear();
            foreach (OptionSet.Option o in options.Options.Where(o => o.IsAvailable))
                _options.Add(new Option
                {
                    Id = o.Line.ID, OptionId = o.ID, Text = Render(o.Line).Text.Trim(),
                    Tags = _project.lineMetadata?.GetMetadata(o.Line.ID) ?? Array.Empty<string>(),
                });
            _choice = new TaskCompletionSource<int>();
            return new ValueTask<int>(_choice.Task);
        }

        ValueTask IDialogueResponder.HandleCommand(Command command, CancellationToken token)
        {
            string[] parts = DialogueRunner.SplitCommandText(command.Text).ToArray();
            Assert.That(_commands.TryGetValue(parts[0], out Delegate handler), Is.True, $"Unknown command <<{command.Text}>>");
            handler.DynamicInvoke(parts.Skip(1).Cast<object>().ToArray());
            return default;
        }

        bool IDialogueResponder.CanCallFunction(string functionName) => _functions.ContainsKey(functionName);

        ValueTask<IConvertible> IDialogueResponder.InvokeFunction(string functionName, IConvertible[] parameters, CancellationToken token)
        {
            Delegate f = _functions[functionName];
            ParameterInfo[] types = f.Method.GetParameters();
            object[] args = parameters.Select((p, i) => Convert.ChangeType(p, types[i].ParameterType)).ToArray();
            return new ValueTask<IConvertible>((IConvertible)f.DynamicInvoke(args));
        }

        ValueTask IDialogueResponder.HandleDialogueComplete()
        {
            IsRunning = false;
            Bridge.Presented = string.Empty;
            return default;
        }

        ValueTask IDialogueResponder.PrepareForLines(List<string> lineIDs, CancellationToken token) => default;
        ValueTask IDialogueResponder.HandleNodeStart(string node, CancellationToken token) => default;
        ValueTask IDialogueResponder.HandleNodeComplete(string node, CancellationToken token) => default;

        private MarkupParseResult Render(Line line)
        {
            string template = _project.baseLocalization.GetLocalizedString(line.ID);
            Assert.That(template, Is.Not.Null, $"No text for {line.ID}");
            return new LineParser().ParseString(LineParser.ExpandSubstitutions(template, line.Substitutions), "en");
        }

        /// <summary>Takes what <see cref="DialogueBridge.Register"/> adds, instead of Yarn's shared static registry.</summary>
        private sealed class Registration : IActionRegistration
        {
            private readonly HeadlessDialogue _owner;
            public Registration(HeadlessDialogue owner) => _owner = owner;
            public void AddCommandHandler(string commandName, Delegate handler) => _owner._commands[commandName] = handler;
            public void AddCommandHandler(string commandName, MethodInfo methodInfo) => throw new NotSupportedException();
            public void RemoveCommandHandler(string commandName) => _owner._commands.Remove(commandName);
            public void AddFunction(string name, Delegate implementation) => _owner._functions[name] = implementation;
            public void RemoveFunction(string name) => _owner._functions.Remove(name);
        }
    }
}
