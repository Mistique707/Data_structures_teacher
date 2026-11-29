using Pivot.Core;
using Pivot.Structures;
using Pivot.Utils;
using UnityEngine;

namespace Pivot.Interaction
{
    /// <summary>
    /// The lab's whole-tree commands: walk the tree in order, undo, redo, reset to the seed,
    /// and empty the tree for the order lesson. Each is one press of an action from the
    /// asset, so the help list shows the key and a rebind reaches it.
    ///
    /// The same commands, and a few the hands do on their own, are public for the tree's
    /// menu board, so a headset can run them from a button as well.
    /// </summary>
    public sealed class LabKeys : MonoBehaviour
    {
        [SerializeField] TreeLab _lab;

        static readonly int[] InsertValues = { 45, 15, 65, 35, 85, 5, 55, 75 };

        int _nextInsert;
        bool _rotateLeft;

        void Update()
        {
            PivotActions actions = PivotActions.Instance;
            if (actions == null || _lab == null) return;

            if (actions.Traverse != null && actions.Traverse.WasPressedThisFrame()) Walk();
            if (actions.Undo != null && actions.Undo.WasPressedThisFrame()) Undo();
            if (actions.Redo != null && actions.Redo.WasPressedThisFrame()) Redo();
            if (actions.Reset != null && actions.Reset.WasPressedThisFrame()) ResetTree();
            if (actions.OrderLesson != null && actions.OrderLesson.WasPressedThisFrame()) OrderLesson();
        }

        public void Walk()
        {
            _lab.PlayInOrder();
            AudioService.Fire(Sfx.Chime);
        }

        public void Undo()
        {
            AudioService.Fire(_lab.Undo() ? Sfx.Whoosh : Sfx.Error);
        }

        public void Redo()
        {
            AudioService.Fire(_lab.Redo() ? Sfx.Whoosh : Sfx.Error);
        }

        public void ResetTree()
        {
            _lab.ResetToSeed();
            AudioService.Fire(Sfx.Pop);
        }

        public void OrderLesson()
        {
            _lab.StartEmpty();
            AudioService.Fire(Sfx.Pop);
        }

        /// <summary>Inserts the next value from a fixed list that the tree does not already hold.</summary>
        public void InsertNext()
        {
            for (int tries = 0; tries < InsertValues.Length; tries++)
            {
                int value = InsertValues[_nextInsert++ % InsertValues.Length];
                int id;
                if (_lab.Tree.Contains(value)) continue;
                AudioService.Fire(_lab.TryInsert(value, out id) ? Sfx.Pop : Sfx.Error);
                return;
            }

            AudioService.Fire(Sfx.Error);
        }

        /// <summary>Deletes the root, which is the delete that has to find a successor.</summary>
        public void DeleteRoot()
        {
            BstNode root = _lab.Tree.Root;
            AudioService.Fire(root != null && _lab.TryDelete(root.Id) ? Sfx.Whoosh : Sfx.Error);
        }

        /// <summary>Rotates at the root, alternating direction so repeated presses rock back and forth.</summary>
        public void RotateRoot()
        {
            BstNode root = _lab.Tree.Root;
            if (root == null)
            {
                AudioService.Fire(Sfx.Error);
                return;
            }

            _rotateLeft = !_rotateLeft;
            bool left = _rotateLeft ? _lab.Tree.CanRotateLeft(root.Id) : !_lab.Tree.CanRotateRight(root.Id);
            AudioService.Fire(_lab.TryRotate(root.Id, left) ? Sfx.Whoosh : Sfx.Error);
        }

#if UNITY_EDITOR
        public void EditorBind(TreeLab lab)
        {
            _lab = lab;
        }
#endif
    }
}
