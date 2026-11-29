using System;
using System.Collections.Generic;

namespace Pivot.Core
{
    /// <summary>
    /// A stack on a fixed-size array, which is how most stacks are actually built: items
    /// go into consecutive slots and one index, top, says where the last one went. Last in,
    /// first out falls straight out of that. Fixed capacity on purpose, so overflow is
    /// something that can be seen happen rather than only read about.
    /// </summary>
    public sealed class StackModel
    {
        readonly int[] _values;
        readonly int[] _ids;
        int _count;
        int _nextId = 1;

        public StackModel(int capacity)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException("capacity");
            _values = new int[capacity];
            _ids = new int[capacity];
        }

        public int Capacity
        {
            get { return _values.Length; }
        }

        public int Count
        {
            get { return _count; }
        }

        /// <summary>The slot of the top item, or -1 when the stack is empty.</summary>
        public int Top
        {
            get { return _count - 1; }
        }

        public int IdAt(int slot)
        {
            return slot >= 0 && slot < _count ? _ids[slot] : 0;
        }

        public int ValueAt(int slot)
        {
            return _values[slot];
        }

        /// <summary>Fills the stack bottom to top without narrating it.</summary>
        public void BuildFrom(IReadOnlyList<int> values)
        {
            _count = 0;
            if (values == null) return;
            for (int i = 0; i < values.Count && _count < Capacity; i++) Put(values[i]);
        }

        public bool Push(int value, List<OpStep> steps)
        {
            Add(steps, OpStep.Note("push(" + value + ") puts it on top."));

            if (_count == Capacity)
            {
                Add(steps, OpStep.Fail("Stack overflow: all " + Capacity + " slots are full, so " + value +
                                       " has nowhere to go."));
                return false;
            }

            int slot = _count;
            int id = Put(value);
            Add(steps, OpStep.Create(id, slot, value, null, value + " goes into slot " + slot + "."));
            Add(steps, OpStep.Marker(Pointer.Top, slot, "top = " + slot));
            Add(steps, OpStep.Settle());
            return true;
        }

        public bool Pop(List<OpStep> steps, out int value)
        {
            value = 0;
            Add(steps, OpStep.Note("pop() takes the top item off."));

            if (_count == 0)
            {
                Add(steps, OpStep.Fail("Stack underflow: the stack is empty, so there is nothing to pop."));
                return false;
            }

            int slot = _count - 1;
            int id = _ids[slot];
            value = _values[slot];
            _count--;

            Add(steps, OpStep.Visit(id, "The top is slot " + slot + ": " + value + "."));
            Add(steps, OpStep.Remove(id, value + " comes off. Only the top can ever leave."));
            Add(steps, OpStep.Marker(Pointer.Top, slot - 1,
                slot == 0 ? "top = -1: the stack is empty." : "top = " + (slot - 1)));
            Add(steps, OpStep.Settle());
            return true;
        }

        public bool Peek(List<OpStep> steps, out int value)
        {
            value = 0;
            if (_count == 0)
            {
                Add(steps, OpStep.Fail("The stack is empty, so there is no top to peek at."));
                return false;
            }

            value = _values[_count - 1];
            Add(steps, OpStep.Found(_ids[_count - 1], "peek() returns " + value + " and leaves it where it is."));
            return true;
        }

        public void Size(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("size() = " + _count + ". It is top + 1, so no counting is needed."));
        }

        public void IsEmpty(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("isEmpty() = " + (_count == 0 ? "true" : "false") + ", because top = " + Top + "."));
        }

        public void Clear(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("clear() empties the stack."));
            while (_count > 0)
            {
                _count--;
                Add(steps, OpStep.Remove(_ids[_count], _values[_count] + " comes off."));
            }

            Add(steps, OpStep.Marker(Pointer.Top, -1, "top = -1: the stack is empty."));
            Add(steps, OpStep.Settle());
        }

        int Put(int value)
        {
            int id = _nextId++;
            _values[_count] = value;
            _ids[_count] = id;
            _count++;
            return id;
        }

        static void Add(List<OpStep> steps, OpStep step)
        {
            if (steps != null) steps.Add(step);
        }
    }
}
