using UnityEngine;

namespace RpgGame.Interaction
{
    /// <summary>
    /// The gate (owner, PR #33): the case is closed here, not from the journal. Its action "Close the case and give your account"
    /// opens the Close the case panel (culprit and the four parts of the method, then "Are you sure?"). Looking at the
    /// gate, walking near it or choosing "Step away" never ends anything.
    /// </summary>
    public sealed class OpenCloseCaseOnAction : MonoBehaviour, IObjectActionHandler
    {
        [Tooltip("The action that opens the panel (its ObjectAction id on this object's definition).")]
        [SerializeField] private string _actionId = "account";

        public string ActionId => _actionId;

        public void OnAction(string actionId)
        {
            if (actionId != _actionId) return;
            var panel = FindAnyObjectByType<Investigation.CloseCaseUi>(FindObjectsInactive.Include);
            if (panel == null)
            {
                Debug.LogError("No Close the case panel in the scene.", this);
                return;
            }

            // One window at a time (owner, PR #34): the gate's window steps aside, and "Not yet" brings it back.
            var interactor = FindAnyObjectByType<PlayerInteractor>();
            System.Action back = null;
            if (interactor != null)
            {
                interactor.HideWindow();
                back = interactor.ShowWindow;
            }

            panel.Open(back);
        }
    }
}
