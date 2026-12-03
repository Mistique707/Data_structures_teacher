using System;
using System.Collections.Generic;
using Pivot.Core;
using Pivot.Structures;
using TMPro;
using UnityEngine;

namespace Pivot.Stations
{
    /// <summary>
    /// One binary tree, walked four ways. The tree never changes; a walk lights each node
    /// as it is visited, turns it blue, and writes its value into the output row, so the
    /// four orders can be compared on the same shape. The row underneath is what the walk
    /// is holding on to: the call stack for preorder, inorder and postorder (the path from
    /// the root to where it is), or the queue for level order.
    ///
    /// By hand, the learner grabs the nodes in the order the walk visits them.
    /// </summary>
    public sealed class TraversalStation : Station
    {
        [Header("Tree")]
        [Tooltip("Where each slot of the tree sits, slot 0 the root, children of i at 2i + 1 and 2i + 2.")]
        [SerializeField] Transform[] _slots = new Transform[0];

        [Tooltip("The visit order, written left to right as the walk goes.")]
        [SerializeField] CellView[] _output = new CellView[0];

        [Tooltip("What the walk is holding on to: its call stack, or its queue.")]
        [SerializeField] CellView[] _waiting = new CellView[0];

        [SerializeField] TMP_Text _waitingLabel;
        [SerializeField] Color _edgeColour = new Color(0.55f, 0.60f, 0.72f);
        [SerializeField] Color _plainColour = new Color(0.72f, 0.75f, 0.82f);
        [SerializeField] Color _doneColour = new Color(0.30f, 0.56f, 0.92f);

        TraversalModel _model;
        readonly List<ArrowView> _edges = new List<ArrowView>(16);
        string _rule;
        int _written;

        public TraversalModel Model
        {
            get { return _model; }
        }

        public CellView Output(int index)
        {
            return _output[index];
        }

        public Vector3 Slot(int slot)
        {
            return _slots[slot].localPosition;
        }

        protected override void Awake()
        {
            base.Awake();
            _model = new TraversalModel();
            Color empty = _theme != null ? _theme.EmptySlot : Color.grey;
            for (int i = 0; i < _output.Length; i++) _output[i].Show(i, _output[i].transform.localPosition, empty);
            for (int i = 0; i < _waiting.Length; i++) _waiting[i].Show(i, _waiting[i].transform.localPosition, empty);
        }

        // ------------------------------------------------------------- buttons

        public void Preorder()
        {
            Walk("Preorder", "call stack (top on the right)",
                "Preorder visits a node first, then everything on its left, then everything on its right.", _model.Preorder);
        }

        public void Inorder()
        {
            Walk("Inorder", "call stack (top on the right)",
                "Inorder visits everything on the left first, then the node, then the right. On a search tree that's sorted order.",
                _model.Inorder);
        }

        public void Postorder()
        {
            Walk("Postorder", "call stack (top on the right)",
                "Postorder finishes both sides before it visits a node, so the root comes last.", _model.Postorder);
        }

        public void LevelOrder()
        {
            Walk("Level order", "queue (front on the left)",
                "Level order goes row by row, top to bottom and left to right, using a queue.", _model.LevelOrder);
        }

        public void ResetWalk()
        {
            Run("Start again", () =>
            {
                Clean(string.Empty, null);
                Steps.Add(OpStep.Note("Nothing visited yet."));
            });
        }

        /// <summary>The show: inorder gives sorted order on a search tree; level order goes by depth.</summary>
        public void DemoInorderThenLevel()
        {
            Sequence(() =>
            {
                Inorder();
                LevelOrder();
            });
        }

        void Walk(string headline, string waiting, string rule, Action<List<OpStep>> walk)
        {
            Run(headline, () =>
            {
                Clean(waiting, rule);
                walk(Steps);
            });
        }

        void Clean(string waiting, string rule)
        {
            _rule = rule;
            _written = 0;
            foreach (KeyValuePair<int, NodeView> pair in Elements) pair.Value.SetColour(_plainColour);
            for (int i = 0; i < _output.Length; i++) _output[i].SetValue(string.Empty);
            for (int i = 0; i < _waiting.Length; i++) _waiting[i].SetValue(string.Empty);
            if (_waitingLabel != null) _waitingLabel.text = waiting;
        }

        // ------------------------------------------------------------- by hand

        protected override bool AsTask(OpStep step, out HandTask task)
        {
            task = default(HandTask);
            if (step.Kind != OpKind.Visit || _rule == null) return false;
            task = HandTask.Pick(step.A, "Grab the node " + Key(OperationName.ToLowerInvariant()) + " visits " + Key("next") + ".", _rule);
            return true;
        }

        // ---------------------------------------------------------------- view

        protected override void Build()
        {
            for (int slot = 0; slot < TraversalModel.Slots && slot < _slots.Length; slot++)
            {
                if (!TraversalModel.Has(slot)) continue;
                Spawn(TraversalModel.IdOf(slot), TraversalModel.ValueAt(slot), Slot(slot)).SetColour(_plainColour);
            }

            float gap = ElementRadius * 1.1f;
            for (int slot = 1; slot < TraversalModel.Slots && slot < _slots.Length; slot++)
            {
                if (!TraversalModel.Has(slot)) continue;
                _edges.Add(RentArrow(_slots[(slot - 1) / 2], _slots[slot], Vector3.zero, gap, gap, _edgeColour));
            }
        }

        protected override void Apply(OpStep step)
        {
            if (step.Kind == OpKind.Frontier) Fill(step.Key);
        }

        protected override void Highlighted(OpStep step)
        {
            if (step.Kind != OpKind.Visit || _rule == null) return;
            NodeView view = ElementOf(step.A);
            if (view != null) view.SetColour(_doneColour);
            if (_written < _output.Length) _output[_written++].SetValue(TraversalModel.ValueAt(TraversalModel.SlotOf(step.A)).ToString());
        }

        void Fill(string items)
        {
            int slot = 0;
            int start = 0;
            for (int i = 0; i <= items.Length && slot < _waiting.Length; i++)
            {
                if (i < items.Length && items[i] != ' ') continue;
                if (i > start) _waiting[slot++].SetValue(items.Substring(start, i - start));
                start = i + 1;
            }

            for (; slot < _waiting.Length; slot++) _waiting[slot].SetValue(string.Empty);
        }

        protected override void Settle(bool instant)
        {
            for (int slot = 0; slot < TraversalModel.Slots && slot < _slots.Length; slot++)
            {
                if (!TraversalModel.Has(slot)) continue;
                int id = TraversalModel.IdOf(slot);
                if (ElementOf(id) == null) Spawn(id, TraversalModel.ValueAt(slot), Slot(slot)).SetColour(_plainColour);
                MoveTo(id, Slot(slot), instant);
            }
        }

        protected override string Readout()
        {
            return TraversalModel.Count + " nodes. Every walk visits each one exactly once.";
        }

#if UNITY_EDITOR
        public void EditorBind(Transform[] slots, CellView[] output, CellView[] waiting, TMP_Text waitingLabel)
        {
            _slots = slots;
            _output = output;
            _waiting = waiting;
            _waitingLabel = waitingLabel;
        }
#endif
    }
}
