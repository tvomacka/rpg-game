using System;
using RpgGame.Dialogue;
using RpgGame.Investigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Yarn.Unity;

namespace RpgGame.Editor
{
    /// <summary>Talking to people: the dialogue screen, the Yarn dialogue runner and the bridge to the case.</summary>
    public static partial class FirstCaseSceneBuilder
    {
        public const string YarnProjectPath = "Assets/_Project/Dialogue/FirstCase.yarnproject";

        /// <summary>
        /// The DialogueRunner with the case's Yarn project, the bridge to the case (<see cref="CaseDialogue"/>) and the
        /// placeholder dialogue UI: its own canvas, a panel at the bottom centre with the speaker, the line, the
        /// options and a Continue button. The presenter sits on the always-active canvas (the runner skips inactive
        /// presenters); only the panel is shown and hidden.
        /// </summary>
        private static CaseDialogue BuildDialogue(CaseRunner caseRunner)
        {
            var project = AssetDatabase.LoadAssetAtPath<YarnProject>(YarnProjectPath)
                          ?? throw new InvalidOperationException($"Missing Yarn project at {YarnProjectPath}");
            if (project.Program == null)
                throw new InvalidOperationException($"{YarnProjectPath} has no compiled program; fix the Yarn errors first.");

            Font font = UiFont();
            var canvasGo = new GameObject("DialogueUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5; // over the interaction popup, under the journal
            UiStyle.Apply(canvasGo.GetComponent<CanvasScaler>());
            var gold = new Color(1f, 0.85f, 0.45f);
            var paper = new Color(0.92f, 0.9f, 0.86f);

            // The window (shared with the object window, owner PR #33): history, options, Continue, Present line.
            ConversationWindow w = BuildConversationWindow(canvasGo.transform, font, withContinue: true);
            RectTransform panel = w.Panel;
            ConversationHistoryView history = w.History;
            RectTransform options = w.Options;
            Button optionButton = w.OptionTemplate;
            Button continueButton = w.Continue;
            Button journalButton = w.PresentButton;

            var presenter = canvasGo.AddComponent<DialogueUi>();
            SetRef(presenter, "_panel", panel.gameObject);
            SetRef(presenter, "_title", w.Title);
            SetRef(presenter, "_history", history);
            SetRef(presenter, "_continueButton", continueButton);
            SetRef(presenter, "_optionParent", options);
            SetRef(presenter, "_optionTemplate", optionButton);
            SetRef(presenter, "_journalButton", journalButton);
            var drop = panel.gameObject.AddComponent<PresentDropTarget>();
            SetRef(drop, "_ui", presenter);
            panel.gameObject.SetActive(false);

            var go = new GameObject("Dialogue");
            var storage = go.AddComponent<InMemoryVariableStorage>();
            var runner = go.AddComponent<DialogueRunner>();
            var lines = go.AddComponent<TableLineProvider>(); // lines in the game's language (#43)
            var so = new SerializedObject(runner);
            (so.FindProperty("lineProvider") ?? throw new InvalidOperationException("DialogueRunner has no 'lineProvider'.")).objectReferenceValue = lines;
            (so.FindProperty("yarnProject") ?? throw new InvalidOperationException("DialogueRunner has no 'yarnProject'.")).objectReferenceValue = project;
            (so.FindProperty("variableStorage") ?? throw new InvalidOperationException("DialogueRunner has no 'variableStorage'.")).objectReferenceValue = storage;
            SerializedProperty presenters = so.FindProperty("dialoguePresenters") ?? throw new InvalidOperationException("DialogueRunner has no 'dialoguePresenters'.");
            presenters.arraySize = 1;
            presenters.GetArrayElementAtIndex(0).objectReferenceValue = presenter;
            so.ApplyModifiedPropertiesWithoutUndo();
            runner.autoStart = false;

            var dialogue = go.AddComponent<CaseDialogue>();
            SetRef(dialogue, "_runner", runner);
            SetRef(dialogue, "_case", caseRunner);
            SetRef(presenter, "_dialogue", dialogue);
            return dialogue;
        }
    }
}
