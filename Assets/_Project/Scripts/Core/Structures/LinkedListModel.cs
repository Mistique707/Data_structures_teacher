using System.Collections.Generic;

namespace Pivot.Core
{
    /// <summary>
    /// A linked list, singly or doubly linked, with head and tail references.
    ///
    /// Every operation narrates the references it changes, in the order it changes them,
    /// because the order is the lesson: an insert sets the new node's own references before
    /// re-pointing its neighbours at it, so the rest of the list is never lost, and a delete
    /// re-points the neighbours around a node until nothing refers to it. A doubly linked
    /// list does twice the re-pointing and in exchange can step backwards; deleting the
    /// tail shows the difference, since a singly linked list has to walk from the head to
    /// find the node before it.
    /// </summary>
    public sealed class LinkedListModel
    {
        sealed class Node
        {
            public int Id;
            public int Value;
            public int Next;
            public int Prev;
        }

        readonly Dictionary<int, Node> _nodes = new Dictionary<int, Node>(32);
        readonly List<int> _scratch = new List<int>(32);

        int _head;
        int _tail;
        int _nextId = 1;
        bool _doubly;

        public LinkedListModel(bool doubly)
        {
            _doubly = doubly;
        }

        public bool Doubly
        {
            get { return _doubly; }
        }

        public int Head
        {
            get { return _head; }
        }

        public int Tail
        {
            get { return _tail; }
        }

        public int Count
        {
            get { return _nodes.Count; }
        }

        public int ValueOf(int id)
        {
            Node node;
            return _nodes.TryGetValue(id, out node) ? node.Value : 0;
        }

        public int NextOf(int id)
        {
            Node node;
            return _nodes.TryGetValue(id, out node) ? node.Next : 0;
        }

        /// <summary>The node before this one, or 0. Always 0 in a singly linked list.</summary>
        public int PrevOf(int id)
        {
            Node node;
            return _nodes.TryGetValue(id, out node) ? node.Prev : 0;
        }

        public bool Contains(int id)
        {
            return _nodes.ContainsKey(id);
        }

        /// <summary>Every node from head to tail, by following next.</summary>
        public void CollectIds(List<int> into)
        {
            into.Clear();
            int cursor = _head;
            while (cursor != 0 && into.Count <= _nodes.Count)
            {
                into.Add(cursor);
                cursor = _nodes[cursor].Next;
            }
        }

        /// <summary>Builds the list in order without narrating it.</summary>
        public void BuildFrom(IReadOnlyList<int> values)
        {
            _nodes.Clear();
            _head = 0;
            _tail = 0;
            _nextId = 1;
            if (values == null) return;

            for (int i = 0; i < values.Count; i++)
            {
                Node node = NewNode(values[i]);
                if (_tail == 0) _head = node.Id;
                else
                {
                    _nodes[_tail].Next = node.Id;
                    if (_doubly) node.Prev = _tail;
                }

                _tail = node.Id;
            }
        }

        public void SetDoubly(bool doubly, List<OpStep> steps)
        {
            if (doubly == _doubly) return;
            _doubly = doubly;

            Add(steps, OpStep.Note(doubly
                ? "Doubly linked: every node gains a prev reference back to the node before it."
                : "Singly linked: the prev references go, and each node only knows the next one."));

            CollectIds(_scratch);
            for (int i = 0; i < _scratch.Count; i++)
            {
                Node node = _nodes[_scratch[i]];
                node.Prev = doubly && i > 0 ? _scratch[i - 1] : 0;
                Add(steps, OpStep.Link(Pointer.Prev, node.Id, node.Prev, node.Value + ".prev = " + Name(node.Prev)));
            }

            Add(steps, OpStep.Settle());
        }

        // ------------------------------------------------------------------ insert

        public void InsertHead(int value, List<OpStep> steps)
        {
            Add(steps, OpStep.Note("insertAtHead(" + value + ")"));

            int oldHead = _head;
            Node node = NewNode(value);
            Add(steps, OpStep.Create(node.Id, 0, value, null, "A new node holding " + value + "."));

            node.Next = oldHead;
            Add(steps, OpStep.Link(Pointer.Next, node.Id, oldHead,
                value + ".next = " + Name(oldHead) + (oldHead != 0 ? ", the old head." : ".")));

            if (_doubly && oldHead != 0)
            {
                _nodes[oldHead].Prev = node.Id;
                Add(steps, OpStep.Link(Pointer.Prev, oldHead, node.Id, Name(oldHead) + ".prev = " + value));
            }

            _head = node.Id;
            Add(steps, OpStep.Link(Pointer.Head, 0, node.Id, "head = " + value));

            if (_tail == 0)
            {
                _tail = node.Id;
                Add(steps, OpStep.Link(Pointer.Tail, 0, node.Id, "tail = " + value + ": it is the only node."));
            }

            Add(steps, OpStep.Settle());
        }

        public void InsertTail(int value, List<OpStep> steps)
        {
            Add(steps, OpStep.Note("insertAtTail(" + value + "). The list keeps a tail reference, so there is no walk."));

            int oldTail = _tail;
            Node node = NewNode(value);
            Add(steps, OpStep.Create(node.Id, 0, value, null, "A new node holding " + value + "."));
            Add(steps, OpStep.Link(Pointer.Next, node.Id, 0, value + ".next = null: it will be the last node."));

            if (oldTail == 0)
            {
                _head = node.Id;
                Add(steps, OpStep.Link(Pointer.Head, 0, node.Id, "head = " + value + ": it is the only node."));
            }
            else
            {
                if (_doubly)
                {
                    node.Prev = oldTail;
                    Add(steps, OpStep.Link(Pointer.Prev, node.Id, oldTail, value + ".prev = " + Name(oldTail)));
                }

                _nodes[oldTail].Next = node.Id;
                Add(steps, OpStep.Link(Pointer.Next, oldTail, node.Id, Name(oldTail) + ".next = " + value));
            }

            _tail = node.Id;
            Add(steps, OpStep.Link(Pointer.Tail, 0, node.Id, "tail = " + value));
            Add(steps, OpStep.Settle());
        }

        /// <summary>Inserts after the first node holding <paramref name="target"/>. False if there is none.</summary>
        public bool InsertAfter(int target, int value, List<OpStep> steps)
        {
            Add(steps, OpStep.Note("insertAfter(" + target + ", " + value + ")"));

            Node at = Walk(target, steps);
            if (at == null)
            {
                Add(steps, OpStep.Fail(target + " is not in the list, so there is nothing to insert after."));
                return false;
            }

            int after = at.Next;
            Node node = NewNode(value);
            Add(steps, OpStep.Create(node.Id, 0, value, null, "A new node holding " + value + "."));

            node.Next = after;
            Add(steps, OpStep.Link(Pointer.Next, node.Id, after,
                value + ".next = " + Name(after) + " first, so the rest of the list is not lost."));

            if (_doubly)
            {
                node.Prev = at.Id;
                Add(steps, OpStep.Link(Pointer.Prev, node.Id, at.Id, value + ".prev = " + target));

                if (after != 0)
                {
                    _nodes[after].Prev = node.Id;
                    Add(steps, OpStep.Link(Pointer.Prev, after, node.Id, Name(after) + ".prev = " + value));
                }
            }

            at.Next = node.Id;
            Add(steps, OpStep.Link(Pointer.Next, at.Id, node.Id, target + ".next = " + value));

            if (_tail == at.Id)
            {
                _tail = node.Id;
                Add(steps, OpStep.Link(Pointer.Tail, 0, node.Id, "tail = " + value));
            }

            Add(steps, OpStep.Settle());
            return true;
        }

        // ------------------------------------------------------------------ delete

        public bool DeleteHead(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("deleteHead()"));
            if (_head == 0)
            {
                Add(steps, OpStep.Fail("The list is empty, so there is no head to delete."));
                return false;
            }

            Node old = _nodes[_head];
            Add(steps, OpStep.Visit(old.Id, "head is " + old.Value + "."));

            _head = old.Next;
            Add(steps, OpStep.Link(Pointer.Head, 0, _head, "head = " + Name(_head) + ": the list now starts after " + old.Value + "."));

            if (_doubly && _head != 0)
            {
                _nodes[_head].Prev = 0;
                Add(steps, OpStep.Link(Pointer.Prev, _head, 0, Name(_head) + ".prev = null"));
            }

            if (_tail == old.Id)
            {
                _tail = 0;
                Add(steps, OpStep.Link(Pointer.Tail, 0, 0, "tail = null: the list is empty."));
            }

            Forget(old, steps);
            return true;
        }

        public bool DeleteTail(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("deleteTail()"));
            if (_tail == 0)
            {
                Add(steps, OpStep.Fail("The list is empty, so there is no tail to delete."));
                return false;
            }

            Node old = _nodes[_tail];
            int before;

            if (_doubly)
            {
                before = old.Prev;
                Add(steps, OpStep.Visit(old.Id, "tail is " + old.Value + ", and tail.prev is " + Name(before) +
                                                ": no walk needed."));
            }
            else
            {
                Add(steps, OpStep.Note("A singly linked list cannot step backwards, so finding the node " +
                                       "before the tail means walking from the head."));
                before = 0;
                int cursor = _head;
                while (cursor != old.Id)
                {
                    Node node = _nodes[cursor];
                    before = cursor;
                    Add(steps, OpStep.Visit(cursor, node.Next == old.Id
                        ? node.Value + ".next is the tail: this is the node before it."
                        : node.Value + ".next is not the tail: keep walking."));
                    cursor = node.Next;
                }
            }

            if (before != 0)
            {
                _nodes[before].Next = 0;
                Add(steps, OpStep.Link(Pointer.Next, before, 0, Name(before) + ".next = null"));
            }
            else
            {
                _head = 0;
                Add(steps, OpStep.Link(Pointer.Head, 0, 0, "head = null: the list is empty."));
            }

            _tail = before;
            Add(steps, OpStep.Link(Pointer.Tail, 0, before, "tail = " + Name(before)));

            Forget(old, steps);
            return true;
        }

        /// <summary>Deletes the first node holding <paramref name="value"/>. False if there is none.</summary>
        public bool DeleteValue(int value, List<OpStep> steps)
        {
            Add(steps, OpStep.Note("delete(" + value + ")"));

            int before;
            Node node = Walk(value, steps, out before);
            if (node == null)
            {
                Add(steps, OpStep.Fail(value + " is not in the list, so there is nothing to delete."));
                return false;
            }

            if (_doubly) before = node.Prev;
            int after = node.Next;

            Add(steps, OpStep.Found(node.Id, _doubly
                ? "Found " + value + ". Its prev is " + Name(before) + " and its next is " + Name(after) + "."
                : "Found " + value + ". The node before it is " + Name(before) + "; its next is " + Name(after) + "."));

            if (before != 0)
            {
                _nodes[before].Next = after;
                Add(steps, OpStep.Link(Pointer.Next, before, after,
                    Name(before) + ".next = " + Name(after) + ": the list now skips " + value + "."));
            }
            else
            {
                _head = after;
                Add(steps, OpStep.Link(Pointer.Head, 0, after, "head = " + Name(after)));
            }

            if (after != 0)
            {
                if (_doubly)
                {
                    _nodes[after].Prev = before;
                    Add(steps, OpStep.Link(Pointer.Prev, after, before, Name(after) + ".prev = " + Name(before)));
                }
            }
            else
            {
                _tail = before;
                Add(steps, OpStep.Link(Pointer.Tail, 0, before, "tail = " + Name(before)));
            }

            Forget(node, steps);
            return true;
        }

        // ------------------------------------------------------------------ the rest

        /// <summary>The index of the first node holding <paramref name="value"/>, or -1.</summary>
        public int Search(int value, List<OpStep> steps)
        {
            Add(steps, OpStep.Note("search(" + value + ") walks from the head."));

            int index = 0;
            int cursor = _head;
            while (cursor != 0)
            {
                Node node = _nodes[cursor];
                if (node.Value == value)
                {
                    Add(steps, OpStep.Found(cursor, "Found " + value + " at index " + index + ", after looking at " +
                                                    (index + 1) + (index == 0 ? " node." : " nodes.")));
                    return index;
                }

                Add(steps, OpStep.Visit(cursor, node.Value + " is not " + value + ": follow next."));
                cursor = node.Next;
                index++;
            }

            Add(steps, OpStep.Fail(value + " is not in the list: the walk reached null."));
            return -1;
        }

        public void Reverse(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("reverse() turns every reference round, one node at a time."));

            CollectIds(_scratch);
            for (int i = 0; i < _scratch.Count; i++)
            {
                Node node = _nodes[_scratch[i]];
                int previous = i > 0 ? _scratch[i - 1] : 0;
                int following = i + 1 < _scratch.Count ? _scratch[i + 1] : 0;

                node.Next = previous;
                Add(steps, OpStep.Link(Pointer.Next, node.Id, previous, node.Value + ".next = " + Name(previous)));

                if (_doubly)
                {
                    node.Prev = following;
                    Add(steps, OpStep.Link(Pointer.Prev, node.Id, following, node.Value + ".prev = " + Name(following)));
                }
            }

            int oldHead = _head;
            _head = _tail;
            _tail = oldHead;
            Add(steps, OpStep.Link(Pointer.Head, 0, _head, "head = " + Name(_head)));
            Add(steps, OpStep.Link(Pointer.Tail, 0, _tail, "tail = " + Name(_tail)));
            Add(steps, OpStep.Settle());
        }

        public void Size(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("size() = " + _nodes.Count + "."));
        }

        public void Clear(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("clear() lets go of the head, and with it every node."));
            CollectIds(_scratch);
            for (int i = 0; i < _scratch.Count; i++)
            {
                Add(steps, OpStep.Remove(_scratch[i], _nodes[_scratch[i]].Value + " is gone."));
            }

            _nodes.Clear();
            _head = 0;
            _tail = 0;
            Add(steps, OpStep.Link(Pointer.Head, 0, 0, "head = null"));
            Add(steps, OpStep.Link(Pointer.Tail, 0, 0, "tail = null"));
            Add(steps, OpStep.Settle());
        }

        // ---------------------------------------------------------------- helpers

        Node Walk(int value, List<OpStep> steps)
        {
            int before;
            return Walk(value, steps, out before);
        }

        /// <summary>Walks from the head to the first node holding the value, narrating each step.</summary>
        Node Walk(int value, List<OpStep> steps, out int before)
        {
            before = 0;
            int cursor = _head;
            while (cursor != 0)
            {
                Node node = _nodes[cursor];
                if (node.Value == value) return node;

                Add(steps, OpStep.Visit(cursor, node.Value + " is not " + value + ": follow next."));
                before = cursor;
                cursor = node.Next;
            }

            return null;
        }

        void Forget(Node node, List<OpStep> steps)
        {
            _nodes.Remove(node.Id);
            Add(steps, OpStep.Remove(node.Id, node.Value + " is unlinked: nothing refers to it any more, so it is gone."));
            Add(steps, OpStep.Settle());
        }

        Node NewNode(int value)
        {
            Node node = new Node { Id = _nextId++, Value = value };
            _nodes[node.Id] = node;
            return node;
        }

        string Name(int id)
        {
            return id == 0 ? "null" : _nodes[id].Value.ToString();
        }

        static void Add(List<OpStep> steps, OpStep step)
        {
            if (steps != null) steps.Add(step);
        }
    }
}
