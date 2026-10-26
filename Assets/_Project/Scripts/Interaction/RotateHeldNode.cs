using Pivot.Structures;
using Pivot.Utils;
using UnityEngine;

namespace Pivot.Interaction
{
    /// <summary>
    /// Rotation, the one way a binary search tree is reshaped without changing what it holds.
    ///
    /// Hold a node in the tree and twist: Rotate Held one way rotates right at that node, so
    /// its left child rises into its place; the other way rotates left and its right child
    /// rises. The node in the hand is the pivot, which is what makes the operation physical
    /// rather than a menu item. The tree reflows around it while it is still held, and it
    /// springs to its new place when let go. A rotation the node cannot make is refused by
    /// the model and the refusal is played back like any other step.
    ///
    /// Each twist is one rotation: it fires on the edge, so holding the key does not spin
    /// the tree.
    /// </summary>
    public sealed class RotateHeldNode : MonoBehaviour
    {
        [SerializeField] TreeLab _lab;

        [Tooltip("How far the axis has to travel before a twist counts.")]
        [SerializeField, Range(0.1f, 0.9f)] float _threshold = 0.5f;

        int _lastDirection;

        void Update()
        {
            PivotActions actions = PivotActions.Instance;
            if (actions == null || actions.RotateHeld == null || _lab == null) return;

            float twist = actions.RotateHeld.ReadValue<float>();
            int direction = twist > _threshold ? 1 : twist < -_threshold ? -1 : 0;

            bool fresh = direction != 0 && direction != _lastDirection;
            _lastDirection = direction;
            if (!fresh) return;

            int held = _lab.View.HeldNodeId();
            if (held == 0) return;

            // Positive is clockwise: rotate right, the left child rises.
            bool left = direction < 0;
            AudioService.Fire(_lab.TryRotate(held, left) ? Sfx.Whoosh : Sfx.Error);
        }

#if UNITY_EDITOR
        public void EditorBind(TreeLab lab)
        {
            _lab = lab;
        }
#endif
    }
}
