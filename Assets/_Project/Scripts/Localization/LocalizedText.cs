using UnityEngine;
using UnityEngine.UI;

namespace RpgGame.Localization
{
    /// <summary>A label that never changes but for the language: shows its key's text in the current language (#43).</summary>
    [RequireComponent(typeof(Text))]
    public sealed class LocalizedText : MonoBehaviour
    {
        [Tooltip("The text's key in Resources/Localization.")]
        [SerializeField] private string _key;

        public string Key => _key;

        private void OnEnable() => GetComponent<Text>().text = GameText.Get(_key);
    }
}
