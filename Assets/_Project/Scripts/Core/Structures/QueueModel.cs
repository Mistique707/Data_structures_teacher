using System;
using System.Collections.Generic;

namespace Pivot.Core
{
    /// <summary>
    /// A queue on a circular array: the usual real implementation, and the one worth seeing.
    /// Nothing ever shuffles along. Two indices do all the work: front, where the next item
    /// leaves, and rear, where the next item joins. Both only ever move forward, and when one
    /// runs off the end of the array it wraps round to slot 0, so the space freed at the
    /// front is reused.
    /// </summary>
    public sealed class QueueModel
    {
        readonly int[] _values;
        readonly int[] _ids;
        int _front;
        int _count;
        int _nextId = 1;

        public QueueModel(int capacity)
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

        /// <summary>The slot the next dequeue takes from.</summary>
        public int Front
        {
            get { return _front; }
        }

        /// <summary>The slot the next enqueue fills.</summary>
        public int Rear
        {
            get { return (_front + _count) % Capacity; }
        }

        /// <summary>The id of the item in a slot, or 0 when the slot is free.</summary>
        public int IdAt(int slot)
        {
            int offset = (slot - _front + Capacity) % Capacity;
            return offset < _count ? _ids[slot] : 0;
        }

        public int ValueAt(int slot)
        {
            return _values[slot];
        }

        /// <summary>Fills the queue front to rear from slot 0, without narrating it.</summary>
        public void BuildFrom(IReadOnlyList<int> values)
        {
            _front = 0;
            _count = 0;
            if (values == null) return;
            for (int i = 0; i < values.Count && _count < Capacity; i++) Put(values[i]);
        }

        public bool Enqueue(int value, List<OpStep> steps)
        {
            Add(steps, OpStep.Note("enqueue(" + value + ") joins at the rear."));

            if (_count == Capacity)
            {
                Add(steps, OpStep.Fail("Queue full: all " + Capacity + " slots are taken, so " + value +
                                       " cannot join."));
                return false;
            }

            int slot = Rear;
            int id = Put(value);
            Add(steps, OpStep.Create(id, slot, value, null, value + " goes into slot " + slot + ", where rear was."));
            Add(steps, OpStep.Marker(Pointer.Rear, Rear, Advance("rear", slot)));
            Add(steps, OpStep.Settle());
            return true;
        }

        public bool Dequeue(List<OpStep> steps, out int value)
        {
            value = 0;
            Add(steps, OpStep.Note("dequeue() takes from the front."));

            if (_count == 0)
            {
                Add(steps, OpStep.Fail("Queue empty: there is nothing to dequeue."));
                return false;
            }

            int slot = _front;
            int id = _ids[slot];
            value = _values[slot];
            _front = (_front + 1) % Capacity;
            _count--;

            Add(steps, OpStep.Visit(id, "front is slot " + slot + ": " + value + " has waited longest."));
            Add(steps, OpStep.Remove(id, value + " leaves. Nobody else moves."));
            Add(steps, OpStep.Marker(Pointer.Front, _front, Advance("front", slot)));
            if (_count == 0) Add(steps, OpStep.Note("front has caught up with rear: the queue is empty."));
            Add(steps, OpStep.Settle());
            return true;
        }

        public bool Peek(List<OpStep> steps, out int value)
        {
            value = 0;
            if (_count == 0)
            {
                Add(steps, OpStep.Fail("The queue is empty, so there is no front to peek at."));
                return false;
            }

            value = _values[_front];
            Add(steps, OpStep.Found(_ids[_front], "peek() returns " + value + ", the front, and leaves it there."));
            return true;
        }

        public void Size(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("size() = " + _count + "."));
        }

        public void IsEmpty(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("isEmpty() = " + (_count == 0 ? "true" : "false") + "."));
        }

        public void Clear(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("clear() empties the queue."));
            while (_count > 0)
            {
                Add(steps, OpStep.Remove(_ids[_front], _values[_front] + " leaves."));
                _front = (_front + 1) % Capacity;
                _count--;
            }

            Add(steps, OpStep.Marker(Pointer.Front, _front, "front = " + _front));
            Add(steps, OpStep.Marker(Pointer.Rear, Rear, "rear = " + Rear + ": front and rear meet, empty."));
            Add(steps, OpStep.Settle());
        }

        string Advance(string name, int from)
        {
            int to = (from + 1) % Capacity;
            return to == 0
                ? name + " runs off the end of the array and wraps round to slot 0."
                : name + " = " + to;
        }

        int Put(int value)
        {
            int slot = Rear;
            int id = _nextId++;
            _values[slot] = value;
            _ids[slot] = id;
            _count++;
            return id;
        }

        static void Add(List<OpStep> steps, OpStep step)
        {
            if (steps != null) steps.Add(step);
        }
    }
}
