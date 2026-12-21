using System.Collections;
using NUnit.Framework;
using RpgGame.Investigation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RpgGame.Tests.PlayMode
{
    /// <summary>
    /// The Debug panel (owner, PR #25): collapsed by default, opened and collapsed by its button and F4, labelled
    /// sections, and every toggle working from the panel and from its key (F1 Arcane Sense, F2 Medicine, F3 ids), the
    /// keys also while the panel is collapsed.
    /// </summary>
    public partial class FirstCaseDialogueTests
    {
        private DebugPanel Panel()
        {
            var panel = Object.FindAnyObjectByType<DebugPanel>(FindObjectsInactive.Include);
            Assert.That(panel, Is.Not.Null, "The scene has no Debug panel");
            return panel;
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator TheDebugPanel_IsCollapsedByDefault_AndItsButtonAndF4_OpenAndCollapseIt()
        {
            DebugPanel panel = Panel();
            Assert.That(panel.isActiveAndEnabled, Is.True, "The Debug panel should exist in the editor and development builds");
            Assert.That(panel.IsOpen, Is.False, "Collapsed by default");
            Assert.That(DebugIds.Visible, Is.False, "Ids off by default");

            Button open = panel.GetComponentInChildren<Button>(); // the first button is the panel's own
            Assert.That(open.name, Is.EqualTo("DebugButton"));
            open.onClick.Invoke();
            Assert.That(panel.IsOpen, Is.True, "The button didn't open it");
            Assert.That(panel.VersionText, Is.EqualTo(RpgGame.Playtest.GameVersion.Label), "#31: the version is in the debug panel");
            foreach (string section in new[] { "Skills", "Ids", "Version" })
            {
                Transform s = panel.Section(section);
                Assert.That(s, Is.Not.Null, $"No '{section}' section");
                Assert.That(s.gameObject.activeInHierarchy, Is.True);
                Assert.That(s.Find("Heading").GetComponent<Text>().text, Is.EqualTo(section), "Sections are labelled");
            }
            open.onClick.Invoke();
            Assert.That(panel.IsOpen, Is.False, "The button didn't collapse it");

            yield return PressKey(DebugPanel.ToggleKey);
            Assert.That(panel.IsOpen, Is.True, "F4 didn't open it");
            yield return PressKey(DebugPanel.ToggleKey);
            Assert.That(panel.IsOpen, Is.False, "F4 didn't collapse it");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator EveryDebugToggle_WorksFromThePanel_AndFromItsKey()
        {
            DebugPanel panel = Panel();
            panel.SetOpen(true);
            Button Btn(string section, string name) => panel.Section(section).Find(name).GetComponent<Button>();
            int arcane = _case.Skills.Rank(Skill.ArcaneSense), medicine = _case.Skills.Rank(Skill.Medicine);

            Btn("Skills", "ArcaneSense").onClick.Invoke();
            Assert.That(_case.Skills.Rank(Skill.ArcaneSense), Is.Not.EqualTo(arcane), "Arcane Sense from the panel");
            Btn("Skills", "Medicine").onClick.Invoke();
            Assert.That(_case.Skills.Rank(Skill.Medicine), Is.Not.EqualTo(medicine), "Medicine from the panel");
            Btn("Ids", "Ids").onClick.Invoke();
            Assert.That(DebugIds.Visible, Is.True, "Ids from the panel");
            Assert.That(Btn("Ids", "Ids").GetComponentInChildren<Text>().text, Does.Contain("shown").And.Contain("F3"));

            panel.SetOpen(false); // the keys work while it's collapsed
            yield return PressKey(Key.F1);
            Assert.That(_case.Skills.Rank(Skill.ArcaneSense), Is.EqualTo(arcane), "F1 didn't toggle Arcane Sense");
            yield return PressKey(Key.F2);
            Assert.That(_case.Skills.Rank(Skill.Medicine), Is.EqualTo(medicine), "F2 didn't toggle Medicine");
            yield return PressKey(Key.F3);
            Assert.That(DebugIds.Visible, Is.False, "F3 didn't toggle the ids");
            Assert.That(panel.IsOpen, Is.False, "A shortcut opened the panel");
        }

        /// <summary>
        /// A real key press through the Input System: down for a frame, then up. A batch-mode editor has no focused Game
        /// view, and by default the Input System drops keyboard input then, so input is let through for the press.
        /// </summary>
        private static IEnumerator PressKey(Key key)
        {
            InputSettings settings = InputSystem.settings;
            InputSettings.BackgroundBehavior background = settings.backgroundBehavior;
            InputSettings.EditorInputBehaviorInPlayMode editor = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            keyboard.MakeCurrent();
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                yield return null; // processed at the start of the frame; Update sees it pressed
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editor;
            }
        }
    }
}
