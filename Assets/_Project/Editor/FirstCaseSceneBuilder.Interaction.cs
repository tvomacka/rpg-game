using System.IO;
using RpgGame.Dialogue;
using RpgGame.Interaction;
using RpgGame.Investigation;
using RpgGame.Movement;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RpgGame.Editor
{
    /// <summary>
    /// Using things in the world: the hover label and object window, the Player's connections to them, and the interaction
    /// settings with the hover cursor.
    /// </summary>
    public static partial class FirstCaseSceneBuilder
    {
        private const string InteractionSettingsPath = "Assets/_Project/Data/Interaction.asset";
        private const string HoverCursorPath = MaterialsFolder + "/T_CursorInteract.png";

        /// <summary>
        /// The Player is the scene's own; its interaction components are kept (values set on them by hand stay) and only
        /// their references to the rebuilt objects are set again. A component missing from the Player is added.
        /// </summary>
        private static void ConnectPlayer(GameObject player, InputActionAsset actions, InteractionSettings settings,
                                          InteractionUi ui, ClickMarker marker, Camera cam, CaseRunner runner,
                                          CaseDialogue dialogue)
        {
            var interactor = Ensure<PlayerInteractor>(player);
            SetRef(interactor, "_actions", actions);
            SetRef(interactor, "_mover", player.GetComponent<PlayerMover>());
            SetRef(interactor, "_settings", settings);
            SetRef(interactor, "_ui", ui);
            SetRef(interactor, "_marker", marker);
            SetRef(interactor, "_case", runner);
            SetRef(interactor, "_dialogue", dialogue);
            SetRef(player.GetComponent<ClickToMoveInput>(), "_interactor", interactor);
            // Presenting to objects (#30): a journal entry dropped on the action menu goes to the open object.
            SetRef(ui.GetComponentInChildren<PresentDropTarget>(true), "_ui", interactor);

            var hover = Ensure<InteractionHover>(player);
            SetRef(hover, "_actions", actions);
            SetRef(hover, "_camera", cam);
            SetRef(hover, "_settings", settings);
            SetRef(hover, "_ui", ui);
        }

        /// <summary>Screen-space canvas with the hover label and the inspect/talk popup (placeholder look).</summary>
        private static InteractionUi BuildInteractionUi()
        {
            Font font = UiFont();

            var canvasGo = new GameObject("InteractionUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            UiStyle.Apply(canvasGo.GetComponent<CanvasScaler>()); // scales with the screen, like every UI canvas

            // Hover label: sized to its text, pivot at the bottom so it sits above the object. Never blocks clicks.
            RectTransform label = UiPanel("HoverLabel", canvasGo.transform, UiStyle.PanelColor, raycastTarget: false); // the windows' colour (#8)
            label.pivot = new Vector2(0.5f, 0f);
            label.anchorMin = label.anchorMax = Vector2.zero;
            var labelLayout = label.gameObject.AddComponent<HorizontalLayoutGroup>();
            labelLayout.padding = UiStyle.Pad(12, 12, 6, 6);
            labelLayout.childControlWidth = labelLayout.childControlHeight = true;
            labelLayout.childForceExpandWidth = labelLayout.childForceExpandHeight = false;
            FitToContent(label.gameObject, horizontal: true);
            Text labelText = UiText("Text", label, font, FontStyle.Normal, new Color(1f, 0.92f, 0.7f));
            labelText.horizontalOverflow = HorizontalWrapMode.Overflow;

            // The object window (owner, PR #33): the same window as the dialogue's, with the object's name on top.
            ConversationWindow w = BuildConversationWindow(canvasGo.transform, font, withContinue: false);
            RectTransform popup = w.Panel;
            popup.name = "Popup";
            popup.gameObject.AddComponent<PresentDropTarget>(); // its target (the PlayerInteractor) is set with the player

            var ui = canvasGo.AddComponent<InteractionUi>();
            SetRef(ui, "_hoverLabel", label);
            SetRef(ui, "_hoverText", labelText);
            SetRef(ui, "_popup", popup.gameObject);
            SetRef(ui, "_popupTitle", w.Title);
            SetRef(ui, "_history", w.History);
            SetRef(ui, "_actionParent", w.Options);
            SetRef(ui, "_actionTemplate", w.OptionTemplate);
            SetRef(ui, "_journalButton", w.PresentButton);
            label.gameObject.SetActive(false);
            popup.gameObject.SetActive(false);
            return ui;
        }

        private static InteractionSettings GetOrCreateInteractionSettings()
        {
            var existing = AssetDatabase.LoadAssetAtPath<InteractionSettings>(InteractionSettingsPath);
            if (existing != null) return existing; // keep designer-tuned values
            var created = ScriptableObject.CreateInstance<InteractionSettings>();
            created.TalkPlaceholderFormat = "{0} has nothing to say yet.";
            created.HoverCursor = GetOrCreateHoverCursor();
            created.HoverCursorHotspot = new Vector2(16f, 16f);
            AssetDatabase.CreateAsset(created, InteractionSettingsPath);
            return created;
        }

        /// <summary>Placeholder 32×32 hover cursor: a gold ring with a dot, dark outline. Replace the PNG freely.</summary>
        private static Texture2D GetOrCreateHoverCursor()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(HoverCursorPath);
            if (existing != null) return existing;

            const int size = 32;
            var gold = new Color(1f, 0.85f, 0.3f, 1f);
            var dark = new Color(0.1f, 0.08f, 0.05f, 1f);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var centre = new Vector2(size / 2f, size / 2f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), centre);
                Color c = Color.clear;
                if (d >= 9f && d <= 13.5f) c = d >= 10f && d <= 12.5f ? gold : dark;
                else if (d <= 3f) c = d <= 2f ? gold : dark;
                tex.SetPixel(x, y, c);
            }

            File.WriteAllBytes(Path.Combine(Application.dataPath, "..", HoverCursorPath), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(HoverCursorPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(HoverCursorPath);
            importer.textureType = TextureImporterType.Cursor;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(HoverCursorPath);
        }
    }
}
