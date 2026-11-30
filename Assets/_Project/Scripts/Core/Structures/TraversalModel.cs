using System.Collections.Generic;
using System.Text;

namespace Pivot.Core
{
    /// <summary>
    /// The four ways to walk a binary tree, on one fixed tree. The tree is stored like a
    /// heap's array, slot i's children at 2i + 1 and 2i + 2, but it is not complete: an
    /// empty slot has value 0. Node ids are slot + 1.
    ///
    /// Each walk narrates its visits (Visit steps: the node is written to the output) and
    /// what waits behind it (Frontier steps): the call stack for the three recursive walks,
    /// the queue for level order.
    /// </summary>
    public sealed class TraversalModel
    {
        public const int Slots = 15;

        // 50 at the root; 30 and 70; 20, 40, 60, 80; 10 under 20 and 65 under 60.
        static readonly int[] Shape = { 50, 30, 70, 20, 40, 60, 80, 10, 0, 0, 0, 0, 65, 0, 0 };

        readonly List<int> _order = new List<int>(Slots);
        readonly List<int> _waiting = new List<int>(Slots);
        readonly StringBuilder _text = new StringBuilder(64);

        public static int ValueAt(int slot)
        {
            return slot >= 0 && slot < Slots ? Shape[slot] : 0;
        }

        public static bool Has(int slot)
        {
            return ValueAt(slot) != 0;
        }

        public static int IdOf(int slot)
        {
            return slot + 1;
        }

        public static int SlotOf(int id)
        {
            return id - 1;
        }

        public static int Left(int slot)
        {
            return slot * 2 + 1;
        }

        public static int Right(int slot)
        {
            return slot * 2 + 2;
        }

        public static int Count
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Slots; i++)
                {
                    if (Has(i)) n++;
                }

                return n;
            }
        }

        /// <summary>The ids visited by the last walk, in order.</summary>
        public IReadOnlyList<int> Order
        {
            get { return _order; }
        }

        // ------------------------------------------------------------------ walks

        public void Preorder(List<OpStep> steps)
        {
            Begin(steps, "Preorder: visit the node, then walk its left subtree, then its right.");
            Pre(0, steps);
            End(steps);
        }

        public void Inorder(List<OpStep> steps)
        {
            Begin(steps, "Inorder: walk the left subtree, visit the node, then walk the right. In a search tree " +
                         "that is sorted order.");
            In(0, steps);
            End(steps);
        }

        public void Postorder(List<OpStep> steps)
        {
            Begin(steps, "Postorder: walk the left subtree, then the right, and visit the node last.");
            Post(0, steps);
            End(steps);
        }

        public void LevelOrder(List<OpStep> steps)
        {
            Begin(steps, "Level order: visit the tree level by level, left to right, using a queue.");
            _waiting.Add(0);
            Add(steps, Waiting());
            while (_waiting.Count > 0)
            {
                int slot = _waiting[0];
                _waiting.RemoveAt(0);
                Add(steps, Waiting());
                Visit(slot, steps, "Take " + ValueAt(slot) + " from the front of the queue and visit it.");

                for (int child = Left(slot); child <= Right(slot); child++)
                {
                    if (!Has(child)) continue;
                    _waiting.Add(child);
                    Add(steps, Waiting());
                }
            }

            End(steps);
        }

        // ---------------------------------------------------------------- internals

        void Pre(int slot, List<OpStep> steps)
        {
            if (!Has(slot)) return;
            Enter(slot, steps);
            Visit(slot, steps, "Arrive at " + ValueAt(slot) + ": visit it first.");
            Pre(Left(slot), steps);
            Pre(Right(slot), steps);
            Leave(slot, steps);
        }

        void In(int slot, List<OpStep> steps)
        {
            if (!Has(slot)) return;
            Enter(slot, steps);
            In(Left(slot), steps);
            Visit(slot, steps, Has(Left(slot))
                ? "The left of " + ValueAt(slot) + " is done: visit " + ValueAt(slot) + ", then go right."
                : ValueAt(slot) + " has nothing on its left: visit it, then go right.");
            In(Right(slot), steps);
            Leave(slot, steps);
        }

        void Post(int slot, List<OpStep> steps)
        {
            if (!Has(slot)) return;
            Enter(slot, steps);
            Post(Left(slot), steps);
            Post(Right(slot), steps);
            Visit(slot, steps, Has(Left(slot)) || Has(Right(slot))
                ? "Both sides of " + ValueAt(slot) + " are done: visit it last."
                : ValueAt(slot) + " is a leaf: visit it.");
            Leave(slot, steps);
        }

        void Enter(int slot, List<OpStep> steps)
        {
            _waiting.Add(slot);
            Add(steps, Waiting());
        }

        void Leave(int slot, List<OpStep> steps)
        {
            _waiting.RemoveAt(_waiting.Count - 1);
            Add(steps, Waiting());
        }

        void Visit(int slot, List<OpStep> steps, string caption)
        {
            _order.Add(IdOf(slot));
            Add(steps, OpStep.Visit(IdOf(slot), caption));
        }

        void Begin(List<OpStep> steps, string note)
        {
            _order.Clear();
            _waiting.Clear();
            Add(steps, OpStep.Note(note));
        }

        void End(List<OpStep> steps)
        {
            _text.Length = 0;
            for (int i = 0; i < _order.Count; i++)
            {
                if (i > 0) _text.Append(", ");
                _text.Append(ValueAt(SlotOf(_order[i])));
            }

            Add(steps, OpStep.Note("Done: " + _text + "."));
        }

        OpStep Waiting()
        {
            _text.Length = 0;
            for (int i = 0; i < _waiting.Count; i++)
            {
                if (i > 0) _text.Append(' ');
                _text.Append(ValueAt(_waiting[i]));
            }

            return OpStep.Frontier(_text.ToString(), null);
        }

        static void Add(List<OpStep> steps, OpStep step)
        {
            if (steps != null) steps.Add(step);
        }
    }
}
