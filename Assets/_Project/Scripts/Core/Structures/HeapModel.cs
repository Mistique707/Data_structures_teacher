using System.Collections.Generic;

namespace Pivot.Core
{
    /// <summary>
    /// A binary min-heap in an array: the smallest value at slot 0, and every slot's value no
    /// larger than its children's, at slots 2i + 1 and 2i + 2. The same array is a complete
    /// binary tree read level by level, which is the whole trick, and the view draws both.
    ///
    /// Insert adds at the end and sifts up; extractMin takes the root, moves the last item
    /// into its place and sifts down. Every comparison that moves something is narrated as
    /// the swap it causes, and the one that stops the sift says why it stops.
    /// </summary>
    public sealed class HeapModel
    {
        readonly int[] _ids;
        readonly int[] _values;
        int _count;
        int _nextId = 1;

        public HeapModel(int capacity)
        {
            _ids = new int[capacity];
            _values = new int[capacity];
        }

        public int Capacity
        {
            get { return _ids.Length; }
        }

        public int Count
        {
            get { return _count; }
        }

        /// <summary>The id of the item in a slot, or 0 if the slot is past the end.</summary>
        public int IdAt(int slot)
        {
            return slot >= 0 && slot < _count ? _ids[slot] : 0;
        }

        public int ValueAt(int slot)
        {
            return slot >= 0 && slot < _count ? _values[slot] : 0;
        }

        /// <summary>The slot an item is in, or -1.</summary>
        public int SlotOf(int id)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_ids[i] == id) return i;
            }

            return -1;
        }

        public static int Parent(int slot)
        {
            return (slot - 1) / 2;
        }

        public static int Left(int slot)
        {
            return slot * 2 + 1;
        }

        /// <summary>Whether every parent is no larger than its children.</summary>
        public bool IsHeap()
        {
            for (int i = 1; i < _count; i++)
            {
                if (_values[Parent(i)] > _values[i]) return false;
            }

            return true;
        }

        /// <summary>Builds a heap from the values without narrating it.</summary>
        public void BuildFrom(IReadOnlyList<int> values)
        {
            _count = 0;
            _nextId = 1;
            if (values == null) return;

            for (int i = 0; i < values.Count && _count < _ids.Length; i++)
            {
                _ids[_count] = _nextId++;
                _values[_count] = values[i];
                _count++;
            }

            for (int i = _count / 2 - 1; i >= 0; i--) SiftDown(i, null);
        }

        // ------------------------------------------------------------------ operations

        public bool Insert(int value, List<OpStep> steps)
        {
            Add(steps, OpStep.Note("insert(" + value + ") adds it at the end of the array, then sifts it up."));
            if (_count == _ids.Length)
            {
                Add(steps, OpStep.Fail("The heap is full: all " + _ids.Length + " slots are used."));
                return false;
            }

            int slot = _count++;
            _ids[slot] = _nextId++;
            _values[slot] = value;
            Add(steps, OpStep.Create(_ids[slot], slot, value, null,
                value + " goes into slot " + slot + ", the next free one." +
                (slot > 0 ? " Its parent is slot " + Parent(slot) + "." : "")));

            SiftUp(slot, steps);
            Add(steps, OpStep.Settle());
            return true;
        }

        public bool ExtractMin(List<OpStep> steps, out int value)
        {
            value = 0;
            Add(steps, OpStep.Note("extractMin() takes the root: in a min-heap it is the smallest."));
            if (_count == 0)
            {
                Add(steps, OpStep.Fail("The heap is empty, so there is no minimum to take."));
                return false;
            }

            value = _values[0];
            int rootId = _ids[0];
            Add(steps, OpStep.Found(rootId, "The minimum is " + value + ", at slot 0."));

            int last = --_count;
            Add(steps, OpStep.Remove(rootId, value + " leaves the heap."));

            if (last > 0)
            {
                _ids[0] = _ids[last];
                _values[0] = _values[last];
                Add(steps, OpStep.Place(_ids[0], 0, "The last item, " + _values[0] + ", moves from slot " + last +
                                                    " to the root, so the tree stays complete."));
                SiftDown(0, steps);
            }

            Add(steps, OpStep.Settle());
            return true;
        }

        public bool Peek(List<OpStep> steps, out int value)
        {
            value = 0;
            if (_count == 0)
            {
                Add(steps, OpStep.Fail("peek(): the heap is empty."));
                return false;
            }

            value = _values[0];
            Add(steps, OpStep.Found(_ids[0], "peek() = " + value + ", the root. Nothing moves."));
            return true;
        }

        public void Size(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("size() = " + _count + "."));
        }

        public void IsEmpty(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("isEmpty() = " + (_count == 0 ? "true." : "false.")));
        }

        public void Clear(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("clear() empties the array."));
            for (int i = _count - 1; i >= 0; i--) Add(steps, OpStep.Remove(_ids[i], _values[i] + " is gone."));
            _count = 0;
            Add(steps, OpStep.Settle());
        }

        /// <summary>
        /// Builds a heap from scratch the fast way: every value into the array as it comes,
        /// then a sift down from each parent, last parent first. Linear time, which is the
        /// point of showing it against inserting one at a time.
        /// </summary>
        public void Heapify(IReadOnlyList<int> values, List<OpStep> steps)
        {
            Add(steps, OpStep.Note("Build a heap: put the values in the array as they come, then sift down " +
                                   "every parent, starting from the last."));
            for (int i = _count - 1; i >= 0; i--) Add(steps, OpStep.Remove(_ids[i], null));
            _count = 0;

            for (int i = 0; i < values.Count && _count < _ids.Length; i++)
            {
                int slot = _count++;
                _ids[slot] = _nextId++;
                _values[slot] = values[i];
                Add(steps, OpStep.Create(_ids[slot], slot, values[i], null, values[i] + " into slot " + slot + "."));
            }

            for (int i = _count / 2 - 1; i >= 0; i--)
            {
                Add(steps, OpStep.Visit(_ids[i], "Sift down slot " + i + ", holding " + _values[i] + "."));
                SiftDown(i, steps);
            }

            Add(steps, OpStep.Settle());
        }

        // ---------------------------------------------------------------- internals

        void SiftUp(int slot, List<OpStep> steps)
        {
            while (slot > 0)
            {
                int parent = Parent(slot);
                if (_values[slot] >= _values[parent])
                {
                    Add(steps, OpStep.Found(_ids[slot], _values[slot] + " >= " + _values[parent] +
                                                        ", its parent: it stays. The heap is in order."));
                    return;
                }

                Add(steps, OpStep.Swap(_ids[slot], _ids[parent], _values[slot] + " < " + _values[parent] +
                                                                  ", its parent: swap them."));
                Exchange(slot, parent);
                slot = parent;
            }

            Add(steps, OpStep.Found(_ids[0], _values[0] + " is at the root: it is the minimum."));
        }

        void SiftDown(int slot, List<OpStep> steps)
        {
            while (true)
            {
                int left = Left(slot);
                if (left >= _count)
                {
                    Add(steps, OpStep.Found(_ids[slot], _values[slot] + " has no children: it stays."));
                    return;
                }

                int right = left + 1;
                int smaller = right < _count && _values[right] < _values[left] ? right : left;
                if (_values[slot] <= _values[smaller])
                {
                    Add(steps, OpStep.Found(_ids[slot], _values[slot] + " <= " + _values[smaller] +
                                                        ", its smaller child: it stays. The heap is in order."));
                    return;
                }

                Add(steps, OpStep.Swap(_ids[slot], _ids[smaller], _values[slot] + " > " + _values[smaller] +
                                                                   ", its smaller child: swap them."));
                Exchange(slot, smaller);
                slot = smaller;
            }
        }

        void Exchange(int a, int b)
        {
            int id = _ids[a];
            int value = _values[a];
            _ids[a] = _ids[b];
            _values[a] = _values[b];
            _ids[b] = id;
            _values[b] = value;
        }

        static void Add(List<OpStep> steps, OpStep step)
        {
            if (steps != null) steps.Add(step);
        }
    }
}
