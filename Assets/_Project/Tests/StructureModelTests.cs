using System.Collections.Generic;
using NUnit.Framework;
using Pivot.Core;

namespace Pivot.Tests
{
    /// <summary>
    /// The stack, queue, linked list and hash map models: that each behaves as the
    /// textbook structure does, and that what each narrates is what it actually did, in
    /// the order it did it. The narration drives the animation, so a step out of order
    /// is a wrong lesson, not a cosmetic slip.
    /// </summary>
    public class StructureModelTests
    {
        readonly List<OpStep> _steps = new List<OpStep>(64);

        [SetUp]
        public void Clear()
        {
            _steps.Clear();
        }

        int IndexOf(OpKind kind, Pointer pointer, int a, int b)
        {
            for (int i = 0; i < _steps.Count; i++)
            {
                OpStep s = _steps[i];
                if (s.Kind == kind && s.Pointer == pointer && s.A == a && s.B == b) return i;
            }

            return -1;
        }

        int Count(OpKind kind)
        {
            int n = 0;
            for (int i = 0; i < _steps.Count; i++)
            {
                if (_steps[i].Kind == kind) n++;
            }

            return n;
        }

        string Failure()
        {
            for (int i = 0; i < _steps.Count; i++)
            {
                if (_steps[i].Kind == OpKind.Fail) return _steps[i].Caption;
            }

            return null;
        }

        // --------------------------------------------------------------------- stack

        [Test]
        public void Stack_IsLastInFirstOut()
        {
            StackModel stack = new StackModel(6);
            stack.Push(1, null);
            stack.Push(2, null);
            stack.Push(3, null);

            int value;
            Assert.IsTrue(stack.Pop(null, out value));
            Assert.AreEqual(3, value);
            Assert.IsTrue(stack.Pop(null, out value));
            Assert.AreEqual(2, value);
            Assert.AreEqual(0, stack.Top);
        }

        [Test]
        public void Stack_PushNarratesTheSlotAndMovesTop()
        {
            StackModel stack = new StackModel(6);
            stack.BuildFrom(new[] { 4, 8 });
            Assert.IsTrue(stack.Push(9, _steps));

            int create = -1;
            for (int i = 0; i < _steps.Count; i++)
            {
                if (_steps[i].Kind == OpKind.Create && _steps[i].B == 2 && _steps[i].Value == 9) create = i;
            }

            Assert.GreaterOrEqual(create, 0, "9 should be created in slot 2.");
            Assert.Greater(IndexOf(OpKind.Marker, Pointer.Top, 0, 2), create, "top moves after the item lands.");
        }

        [Test]
        public void Stack_OverflowAndUnderflowAreRefusedAndChangeNothing()
        {
            StackModel stack = new StackModel(2);
            stack.BuildFrom(new[] { 1, 2 });

            Assert.IsFalse(stack.Push(3, _steps));
            StringAssert.StartsWith("Stack overflow", Failure());
            Assert.AreEqual(2, stack.Count);

            _steps.Clear();
            stack.Clear(null);
            int value;
            Assert.IsFalse(stack.Pop(_steps, out value));
            StringAssert.StartsWith("Stack underflow", Failure());
            Assert.AreEqual(-1, stack.Top);
        }

        // --------------------------------------------------------------------- queue

        [Test]
        public void Queue_IsFirstInFirstOut()
        {
            QueueModel queue = new QueueModel(8);
            queue.BuildFrom(new[] { 5, 6, 7 });

            int value;
            Assert.IsTrue(queue.Dequeue(null, out value));
            Assert.AreEqual(5, value);
            Assert.IsTrue(queue.Dequeue(null, out value));
            Assert.AreEqual(6, value);
            Assert.AreEqual(1, queue.Count);
        }

        [Test]
        public void Queue_RearWrapsRoundAndReusesTheSlotsTheFrontFreed()
        {
            QueueModel queue = new QueueModel(4);
            queue.BuildFrom(new[] { 1, 2, 3, 4 });

            int value;
            queue.Dequeue(null, out value);
            queue.Dequeue(null, out value);
            Assert.AreEqual(2, queue.Front);

            Assert.IsTrue(queue.Enqueue(5, _steps), "Two slots were freed at the front; 5 should fit.");
            Assert.AreNotEqual(0, queue.IdAt(0), "5 should have wrapped round into slot 0.");
            Assert.AreEqual(5, queue.ValueAt(0));
            Assert.AreEqual(1, queue.Rear);
            Assert.IsTrue(_steps.Exists(s => s.Kind == OpKind.Marker && s.Pointer == Pointer.Rear && s.B == 1));
        }

        [Test]
        public void Queue_WrapIsNarratedWhenAnIndexRunsOffTheEnd()
        {
            QueueModel queue = new QueueModel(3);
            queue.BuildFrom(new[] { 1, 2 });
            queue.Enqueue(3, _steps);

            Assert.IsTrue(_steps.Exists(s => s.Caption != null && s.Caption.Contains("wraps round to slot 0")),
                "Filling the last slot moves rear past the end; that has to be said.");
        }

        [Test]
        public void Queue_FullAndEmptyAreRefused()
        {
            QueueModel queue = new QueueModel(2);
            queue.BuildFrom(new[] { 1, 2 });
            Assert.IsFalse(queue.Enqueue(3, _steps));
            StringAssert.StartsWith("Queue full", Failure());

            _steps.Clear();
            queue.Clear(null);
            int value;
            Assert.IsFalse(queue.Dequeue(_steps, out value));
            StringAssert.StartsWith("Queue empty", Failure());
        }

        // --------------------------------------------------------------- linked list

        static List<int> Values(LinkedListModel list)
        {
            List<int> ids = new List<int>();
            list.CollectIds(ids);
            List<int> values = new List<int>();
            for (int i = 0; i < ids.Count; i++) values.Add(list.ValueOf(ids[i]));
            return values;
        }

        /// <summary>Head, tail and every next and prev agree with each other.</summary>
        static void AssertConsistent(LinkedListModel list)
        {
            List<int> ids = new List<int>();
            list.CollectIds(ids);
            Assert.AreEqual(list.Count, ids.Count, "Following next from head does not reach every node.");

            if (ids.Count == 0)
            {
                Assert.AreEqual(0, list.Head);
                Assert.AreEqual(0, list.Tail);
                return;
            }

            Assert.AreEqual(ids[0], list.Head);
            Assert.AreEqual(ids[ids.Count - 1], list.Tail);
            Assert.AreEqual(0, list.NextOf(list.Tail), "tail.next should be null.");

            for (int i = 0; i < ids.Count; i++)
            {
                int expectedPrev = list.Doubly && i > 0 ? ids[i - 1] : 0;
                Assert.AreEqual(expectedPrev, list.PrevOf(ids[i]), "prev of " + list.ValueOf(ids[i]) + " is wrong.");
            }
        }

        [Test]
        public void List_InsertsKeepOrderInBothKinds([Values(false, true)] bool doubly)
        {
            LinkedListModel list = new LinkedListModel(doubly);
            list.BuildFrom(new[] { 10, 20, 30 });

            list.InsertHead(5, null);
            list.InsertTail(40, null);
            Assert.IsTrue(list.InsertAfter(20, 25, null));
            Assert.IsFalse(list.InsertAfter(99, 1, null));

            CollectionAssert.AreEqual(new[] { 5, 10, 20, 25, 30, 40 }, Values(list));
            AssertConsistent(list);
        }

        [Test]
        public void List_DeletingFromTheMiddleOfADoublyLinkedListRepointsBothNeighbours()
        {
            LinkedListModel list = new LinkedListModel(true);
            list.BuildFrom(new[] { 10, 20, 30, 40, 50 });
            int twenty = list.NextOf(list.Head);
            int thirty = list.NextOf(twenty);
            int forty = list.NextOf(thirty);

            Assert.IsTrue(list.DeleteValue(30, _steps));

            int next = IndexOf(OpKind.Link, Pointer.Next, twenty, forty);
            int prev = IndexOf(OpKind.Link, Pointer.Prev, forty, twenty);
            int remove = _steps.FindIndex(s => s.Kind == OpKind.Remove && s.A == thirty);

            Assert.GreaterOrEqual(next, 0, "20.next = 40 was never narrated.");
            Assert.GreaterOrEqual(prev, 0, "40.prev = 20 was never narrated.");
            Assert.Greater(remove, next, "30 can only go once nothing refers to it.");
            Assert.Greater(remove, prev, "30 can only go once nothing refers to it.");

            CollectionAssert.AreEqual(new[] { 10, 20, 40, 50 }, Values(list));
            AssertConsistent(list);
        }

        [Test]
        public void List_InsertAfterSetsTheNewNodesNextBeforeRepointingTheOldOne()
        {
            LinkedListModel list = new LinkedListModel(false);
            list.BuildFrom(new[] { 10, 20, 30 });
            int twenty = list.NextOf(list.Head);
            int thirty = list.NextOf(twenty);

            list.InsertAfter(20, 25, _steps);
            int created = _steps.Find(s => s.Kind == OpKind.Create).A;

            int own = IndexOf(OpKind.Link, Pointer.Next, created, thirty);
            int repoint = IndexOf(OpKind.Link, Pointer.Next, twenty, created);
            Assert.GreaterOrEqual(own, 0);
            Assert.Greater(repoint, own, "Re-pointing 20 first would lose the rest of the list.");
        }

        [Test]
        public void List_DeletingTheTailWalksOnlyWhenTheListIsSinglyLinked()
        {
            LinkedListModel singly = new LinkedListModel(false);
            singly.BuildFrom(new[] { 10, 20, 30, 40 });
            singly.DeleteTail(_steps);
            int singlyVisits = Count(OpKind.Visit);

            _steps.Clear();
            LinkedListModel doubly = new LinkedListModel(true);
            doubly.BuildFrom(new[] { 10, 20, 30, 40 });
            doubly.DeleteTail(_steps);
            int doublyVisits = Count(OpKind.Visit);

            Assert.AreEqual(3, singlyVisits, "A singly linked list walks 10, 20, 30 to find the node before the tail.");
            Assert.AreEqual(1, doublyVisits, "A doubly linked list reads tail.prev and does not walk.");
            CollectionAssert.AreEqual(new[] { 10, 20, 30 }, Values(singly));
            CollectionAssert.AreEqual(new[] { 10, 20, 30 }, Values(doubly));
            AssertConsistent(singly);
            AssertConsistent(doubly);
        }

        [Test]
        public void List_HeadAndTailDeletesDownToEmpty([Values(false, true)] bool doubly)
        {
            LinkedListModel list = new LinkedListModel(doubly);
            list.BuildFrom(new[] { 1, 2, 3 });

            Assert.IsTrue(list.DeleteHead(null));
            Assert.IsTrue(list.DeleteTail(null));
            CollectionAssert.AreEqual(new[] { 2 }, Values(list));
            AssertConsistent(list);

            Assert.IsTrue(list.DeleteTail(null));
            AssertConsistent(list);
            Assert.IsFalse(list.DeleteHead(_steps));
            Assert.IsNotNull(Failure());
        }

        [Test]
        public void List_ReverseAndSearch([Values(false, true)] bool doubly)
        {
            LinkedListModel list = new LinkedListModel(doubly);
            list.BuildFrom(new[] { 1, 2, 3, 4 });

            list.Reverse(null);
            CollectionAssert.AreEqual(new[] { 4, 3, 2, 1 }, Values(list));
            AssertConsistent(list);

            Assert.AreEqual(2, list.Search(2, null));
            Assert.AreEqual(-1, list.Search(9, _steps));
            Assert.IsNotNull(Failure());
        }

        [Test]
        public void List_SwitchingKindRebuildsTheBackReferences()
        {
            LinkedListModel list = new LinkedListModel(false);
            list.BuildFrom(new[] { 1, 2, 3 });

            list.SetDoubly(true, _steps);
            Assert.IsTrue(list.Doubly);
            AssertConsistent(list);

            list.SetDoubly(false, null);
            AssertConsistent(list);
        }

        // ------------------------------------------------------------------ hash map

        [Test]
        public void Map_PutGetRemove()
        {
            HashMapModel map = new HashMapModel(4);
            map.Put("cat", 3, null);
            map.Put("dog", 5, null);

            int value;
            Assert.IsTrue(map.Get("dog", null, out value));
            Assert.AreEqual(5, value);
            Assert.IsFalse(map.Get("owl", _steps, out value));
            Assert.IsNotNull(Failure());

            Assert.IsTrue(map.Remove("cat", null));
            Assert.IsFalse(map.ContainsKey("cat", null));
            Assert.AreEqual(1, map.Count);
        }

        [Test]
        public void Map_NarratesHashArithmeticThatChecksOut()
        {
            HashMapModel map = new HashMapModel(4);
            map.Put("cat", 3, _steps);

            Assert.AreEqual(312, HashMapModel.HashOf("cat"));
            Assert.IsTrue(_steps.Exists(s => s.Caption == "hash(\"cat\") = 99 + 97 + 116 = 312"));
            Assert.IsTrue(_steps.Exists(s => s.Kind == OpKind.Marker && s.Pointer == Pointer.Bucket && s.B == 0 &&
                                             s.Caption.StartsWith("312 mod 4 = 0")));
        }

        [Test]
        public void Map_AnagramsCollideIntoOneChain()
        {
            HashMapModel map = new HashMapModel(4);
            map.Put("cat", 3, null);
            map.Put("act", 1, _steps);

            Assert.AreEqual(map.BucketOf("cat"), map.BucketOf("act"));
            List<int> chain = new List<int>();
            map.CollectChain(map.BucketOf("cat"), chain);
            Assert.AreEqual(2, chain.Count, "Both keys should share one bucket's chain.");
            Assert.IsTrue(_steps.Exists(s => s.Kind == OpKind.Link && s.Pointer == Pointer.Next &&
                                             s.Caption.Contains("collision")));
        }

        [Test]
        public void Map_PuttingAnExistingKeyUpdatesItsValueOnly()
        {
            HashMapModel map = new HashMapModel(4);
            map.Put("cat", 3, null);
            map.Put("cat", 9, _steps);

            int value;
            map.Get("cat", null, out value);
            Assert.AreEqual(9, value);
            Assert.AreEqual(1, map.Count);
            Assert.AreEqual(1, Count(OpKind.Update));
        }

        [Test]
        public void Map_GrowsPastTheLoadFactorAndRehashesEveryEntry()
        {
            HashMapModel map = new HashMapModel(4);
            string[] keys = { "cat", "dog", "act" };
            for (int i = 0; i < keys.Length; i++) map.Put(keys[i], i, null);
            Assert.AreEqual(4, map.BucketCount, "3 / 4 = 0.75 is not over the limit yet.");

            map.Put("owl", 7, _steps);
            Assert.AreEqual(8, map.BucketCount, "4 / 4 is over 0.75; the table should have doubled.");
            Assert.AreEqual(1, Count(OpKind.Resize));
            Assert.AreEqual(4, Count(OpKind.Place), "Every entry is rehashed into the new table.");

            string[] all = { "cat", "dog", "act", "owl" };
            for (int i = 0; i < all.Length; i++)
            {
                List<int> chain = new List<int>();
                map.CollectChain(HashMapModel.HashOf(all[i]) % 8, chain);
                Assert.IsTrue(chain.Exists(id => map.KeyOf(id) == all[i]),
                    all[i] + " is not in bucket " + HashMapModel.HashOf(all[i]) % 8 + " after the rehash.");
            }
        }

        // ------------------------------------------------------------------ heap

        [Test]
        public void Heap_ComesOutInOrderWhateverOrderItWentIn()
        {
            HeapModel heap = new HeapModel(15);
            int[] values = { 35, 12, 50, 5, 20, 41, 8, 30, 3 };
            for (int i = 0; i < values.Length; i++)
            {
                Assert.IsTrue(heap.Insert(values[i], _steps));
                Assert.IsTrue(heap.IsHeap(), "Heap order broke after inserting " + values[i] + ".");
            }

            List<int> taken = new List<int>();
            int value;
            while (heap.ExtractMin(_steps, out value))
            {
                taken.Add(value);
                Assert.IsTrue(heap.IsHeap(), "Heap order broke after taking " + value + ".");
            }

            CollectionAssert.AreEqual(new[] { 3, 5, 8, 12, 20, 30, 35, 41, 50 }, taken);
        }

        [Test]
        public void Heap_InsertNarratesEverySwapOnTheWayUp()
        {
            HeapModel heap = new HeapModel(15);
            heap.BuildFrom(new[] { 5, 10, 8, 20, 30 });
            Assert.IsTrue(heap.IsHeap());

            heap.Insert(1, _steps);

            int create = _steps.FindIndex(s => s.Kind == OpKind.Create);
            Assert.AreEqual(5, _steps[create].B, "1 should go into slot 5, the next free one.");
            Assert.AreEqual(2, Count(OpKind.Swap), "1 swaps with 8, then with 5, and reaches the root.");
            Assert.AreEqual(1, heap.ValueAt(0));
            Assert.AreEqual(OpKind.Settle, _steps[_steps.Count - 1].Kind);
            StringAssert.Contains("root", _steps[_steps.Count - 2].Caption);
        }

        [Test]
        public void Heap_ExtractMovesTheLastItemUpBeforeSiftingItDown()
        {
            HeapModel heap = new HeapModel(15);
            heap.BuildFrom(new[] { 3, 5, 8, 12, 20, 41, 50 });
            int root = heap.IdAt(0);
            int last = heap.IdAt(6);

            int value;
            heap.ExtractMin(_steps, out value);

            Assert.AreEqual(3, value);
            int removed = _steps.FindIndex(s => s.Kind == OpKind.Remove && s.A == root);
            int placed = _steps.FindIndex(s => s.Kind == OpKind.Place && s.A == last && s.B == 0);
            int firstSwap = _steps.FindIndex(s => s.Kind == OpKind.Swap);
            Assert.IsTrue(removed >= 0 && removed < placed && placed < firstSwap,
                "Expected: the root leaves, the last item takes its place, then it sifts down.");
            Assert.AreEqual(5, heap.ValueAt(0), "5 is the new minimum.");
            Assert.IsTrue(heap.IsHeap());
        }

        [Test]
        public void Heap_FullAndEmptyAreRefusedAndChangeNothing()
        {
            HeapModel heap = new HeapModel(3);
            heap.BuildFrom(new[] { 1, 2, 3 });
            Assert.IsFalse(heap.Insert(4, _steps));
            StringAssert.StartsWith("The heap is full", _steps[_steps.Count - 1].Caption);
            Assert.AreEqual(3, heap.Count);

            heap.Clear(_steps);
            _steps.Clear();
            int value;
            Assert.IsFalse(heap.ExtractMin(_steps, out value));
            StringAssert.StartsWith("The heap is empty", _steps[_steps.Count - 1].Caption);
        }

        [Test]
        public void Heap_HeapifyBuildsInPlaceFromTheLastParentBack()
        {
            HeapModel heap = new HeapModel(15);
            int[] values = { 35, 12, 50, 5, 20, 41, 8, 30, 3 };
            heap.Heapify(values, _steps);

            Assert.IsTrue(heap.IsHeap());
            Assert.AreEqual(values.Length, heap.Count);
            Assert.AreEqual(values.Length, Count(OpKind.Create), "Every value goes into the array once.");
            Assert.AreEqual(3, heap.ValueAt(0));

            int firstVisit = _steps.FindIndex(s => s.Kind == OpKind.Visit);
            StringAssert.Contains("slot 3", _steps[firstVisit].Caption, "Nine values: the last parent is slot 3.");
        }
    }
}
