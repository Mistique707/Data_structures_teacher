using Pivot.Structures;
using Pivot.Utils;
using UnityEngine;

namespace Pivot.Interaction
{
    /// <summary>
    /// The lab's whole-tree commands: walk the tree in order, undo, redo, reset to the seed,
    /// and empty the tree for the order lesson. Each is one press of an action from the
    /// asset, so the help list shows the key and a rebind reaches it.
    /// </summary>
    public sealed class LabKeys : MonoBehaviour
    {
        [SerializeField] TreeLab _lab;

        void Update()
        {
            PivotActions actions = PivotActions.Instance;
            if (actions == null || _lab == null) return;

            if (actions.Traverse != null && actions.Traverse.WasPressedThisFrame())
            {
                _lab.PlayInOrder();
                AudioService.Fire(Sfx.Chime);
            }

            if (actions.Undo != null && actions.Undo.WasPressedThisFrame())
            {
                AudioService.Fire(_lab.Undo() ? Sfx.Whoosh : Sfx.Error);
            }

            if (actions.Redo != null && actions.Redo.WasPressedThisFrame())
            {
                AudioService.Fire(_lab.Redo() ? Sfx.Whoosh : Sfx.Error);
            }

            if (actions.Reset != null && actions.Reset.WasPressedThisFrame())
            {
                _lab.ResetToSeed();
                AudioService.Fire(Sfx.Pop);
            }

            if (actions.OrderLesson != null && actions.OrderLesson.WasPressedThisFrame())
            {
                _lab.StartEmpty();
                AudioService.Fire(Sfx.Pop);
            }
        }

#if UNITY_EDITOR
        public void EditorBind(TreeLab lab)
        {
            _lab = lab;
        }
#endif
    }
}
