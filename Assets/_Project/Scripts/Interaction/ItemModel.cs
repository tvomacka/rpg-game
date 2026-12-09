using UnityEngine;

namespace RpgGame.Interaction
{
    /// <summary>
    /// Marks the model of one thing on a container (#8, M6): the bottle on the desk, the water jug on the back windowsill.
    /// <see cref="ItemId"/> is the id of the container's action that looks at it (<see cref="ObjectAction.Id"/>).
    /// <para>
    /// Owner rule: the interface and the art never leak which item matters. Every thing a container lists, ordinary ones
    /// included, has a model of the same level of detail, so nothing stands out just by being modelled. Tests check that
    /// every listed item has one with a renderer. One item may have several parts (the inkstand and the quill).
    /// </para>
    /// Clicking it clicks its container: it has no <see cref="Interactable"/> of its own.
    /// </summary>
    public sealed class ItemModel : MonoBehaviour
    {
        [Tooltip("The id of the container action that looks at this thing (\"ledger\", \"jug\").")]
        [SerializeField] private string _itemId;

        public string ItemId => _itemId;

        /// <summary>For the scene builder.</summary>
        public void Set(string itemId) => _itemId = itemId;
    }
}
