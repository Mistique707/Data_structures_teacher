using System;
using System.Collections.Generic;
using NUnit.Framework;
using Pivot.Core;
using Pivot.Stations;

namespace Pivot.Tests
{
    /// <summary>
    /// The sorting and graph models: that each algorithm gives the textbook answer, and that
    /// the moves it narrates, replayed in order from the starting picture, end exactly where
    /// the model ends. The view only ever plays the narration, so a narration that does not
    /// add up is a wrong picture on screen.
    /// </summary>
    public class AlgorithmModelTests
    {
        static readonly int[] Start = { 38, 12, 55, 7, 26, 49, 3, 31 };
        readonly List<OpStep> _steps = new List<OpStep>(256);

        [SetUp]
        public void Clear()
        {
            _steps.Clear();
        }

        // ---------------------------------------------------------------- sorting

        static readonly string[] SortNames = { "bubble", "selection", "insertion", "quick", "merge" };

        static void RunSort(SortingModel model, string name, List<OpStep> steps)
        {
            switch (name)
            {
                case "bubble": model.BubbleSort(steps); break;
                case "selection": model.SelectionSort(steps); break;
                case "insertion": model.InsertionSort(steps); break;
                case "quick": model.QuickSort(steps); break;
                case "merge": model.MergeSort(steps); break;
                default: throw new ArgumentException(name);
            }
        }

        static Dictionary<int, int> SlotsOf(SortingModel model)
        {
            Dictionary<int, int> slots = new Dictionary<int, int>();
            for (int i = 0; i < model.Count; i++) slots[model.IdAt(i)] = i;
            return slots;
        }

        /// <summary>
        /// Plays Swap and Place steps onto a map of where each item is, checking every Found
        /// step names an item already in the slot it ends in.
        /// </summary>
        static void Replay(Dictionary<int, int> slots, List<OpStep> steps, Dictionary<int, int> final, string sort)
        {
            foreach (OpStep step in steps)
            {
                if (step.Kind == OpKind.Swap)
                {
                    int a = slots[step.A];
                    slots[step.A] = slots[step.B];
                    slots[step.B] = a;
                }
                else if (step.Kind == OpKind.Place)
                {
                    slots[step.A] = step.B;
                }
                else if (step.Kind == OpKind.Found && final != null)
                {
                    Assert.AreEqual(final[step.A], slots[step.A],
                        sort + " called an item final before it was in its final slot: " + step.Caption);
                }
            }
        }

        [Test]
        public void EverySortSortsAndItsNarrationAddsUp([ValueSource(nameof(SortNames))] string sort)
        {
            SortingModel model = new SortingModel(Start);
            for (int round = 0; round < 6; round++)
            {
                if (round > 0) model.Scramble(null);
                Dictionary<int, int> before = SlotsOf(model);
                Dictionary<int, int> values = new Dictionary<int, int>();
                for (int i = 0; i < model.Count; i++) values[model.IdAt(i)] = model.ValueAt(i);

                _steps.Clear();
                RunSort(model, sort, _steps);

                Assert.IsTrue(model.IsSorted(), sort + " sort left the array unsorted in round " + round + ".");
                for (int i = 0; i < model.Count; i++)
                {
                    Assert.AreEqual(values[model.IdAt(i)], model.ValueAt(i), "An item changed value during " + sort + ".");
                }

                Dictionary<int, int> after = SlotsOf(model);
                Replay(before, _steps, after, sort);
                foreach (KeyValuePair<int, int> pair in after)
                {
                    Assert.AreEqual(pair.Value, before[pair.Key], sort + " sort's narrated moves end somewhere else.");
                }

                Assert.AreEqual(OpKind.Settle, _steps[_steps.Count - 1].Kind, sort + " sort should end by settling.");
            }
        }

        [Test]
        public void MergeSortSplitsDownToSingleItemsThenMergesBackUp()
        {
            SortingModel model = new SortingModel(Start);
            model.MergeSort(_steps);
            Dictionary<int, int> deepest = new Dictionary<int, int>();
            Dictionary<int, int> last = new Dictionary<int, int>();
            foreach (OpStep step in _steps)
            {
                if (step.Kind != OpKind.Place) continue;
                Assert.Less(step.B, model.Count, "Merge sort placed an item outside the array.");
                int deep;
                deepest[step.A] = deepest.TryGetValue(step.A, out deep) ? Math.Max(deep, step.Value) : step.Value;
                last[step.A] = step.Value;
            }

            Assert.AreEqual(model.Count, deepest.Count, "Every item should take part in the splitting.");
            foreach (KeyValuePair<int, int> pair in deepest)
            {
                Assert.AreEqual(3, pair.Value, "Eight items split three times, down to single items.");
                Assert.AreEqual(0, last[pair.Key], "Every item should be merged all the way back up to the top level.");
            }
        }

        [Test]
        public void QuickSortDropsEachSideALevelAndLeavesThePivot()
        {
            SortingModel model = new SortingModel(Start);
            model.QuickSort(_steps);
            Dictionary<int, int> level = new Dictionary<int, int>();
            HashSet<int> final = new HashSet<int>();
            int deepest = 0;
            foreach (OpStep step in _steps)
            {
                if (step.Kind == OpKind.Found) final.Add(step.A);
                if (step.Kind != OpKind.Place) continue;
                Assert.IsFalse(final.Contains(step.A), "A pivot in its final place should stay on its level.");
                int was;
                if (level.TryGetValue(step.A, out was)) Assert.AreEqual(was + 1, step.Value, "A side drops one level at a time.");
                level[step.A] = step.Value;
                deepest = Math.Max(deepest, step.Value);
            }

            Assert.AreEqual(model.Count, final.Count, "Every item should end up final.");
            Assert.GreaterOrEqual(deepest, 2, "Eight items should split at least twice.");
        }

        [Test]
        public void BubbleSortStopsEarlyOnASortedArray()
        {
            SortingModel model = new SortingModel(Start);
            model.MergeSort(null);

            _steps.Clear();
            model.BubbleSort(_steps);
            int compares = 0;
            foreach (OpStep step in _steps)
            {
                if (step.Kind == OpKind.Compare) compares++;
                Assert.AreNotEqual(OpKind.Swap, step.Kind, "Bubble sort swapped on an array already sorted.");
            }

            Assert.AreEqual(model.Count - 1, compares, "On a sorted array, one pass and then stop.");
        }

        [Test]
        public void BinarySearchRefusesAnUnsortedArrayAndHalvesASortedOne()
        {
            SortingModel model = new SortingModel(Start);
            Assert.AreEqual(-1, model.BinarySearch(31, _steps));
            Assert.AreEqual(OpKind.Fail, _steps[_steps.Count - 1].Kind, "Binary search ran on an unsorted array.");

            model.QuickSort(null);
            _steps.Clear();
            int slot = model.BinarySearch(31, _steps);
            Assert.AreEqual(31, model.ValueAt(slot), "Binary search found the wrong slot.");
            Assert.LessOrEqual(Mids(), 4, "Eight items should take at most four looks.");

            _steps.Clear();
            Assert.AreEqual(-1, model.BinarySearch(40, _steps), "40 is not in the array.");
            Assert.LessOrEqual(Mids(), 4, "Eight items should take at most four looks, found or not.");
            Assert.AreEqual(OpKind.Fail, _steps[_steps.Count - 1].Kind);
        }

        int Mids()
        {
            int n = 0;
            foreach (OpStep step in _steps)
            {
                if (step.Kind == OpKind.Marker && step.Pointer == Pointer.Mid && step.B >= 0) n++;
            }

            return n;
        }

        [Test]
        public void LinearSearchChecksEachSlotUntilItFindsIt()
        {
            SortingModel model = new SortingModel(Start);
            Assert.AreEqual(5, model.LinearSearch(49, _steps));
            Assert.AreEqual(OpKind.Found, _steps[_steps.Count - 1].Kind);

            _steps.Clear();
            Assert.AreEqual(-1, model.LinearSearch(40, _steps));
            int visits = 0;
            foreach (OpStep step in _steps)
            {
                if (step.Kind == OpKind.Visit) visits++;
            }

            Assert.AreEqual(model.Count, visits, "A missing value means every slot is checked.");
        }

        [Test]
        public void ScrambleKeepsTheSameItems()
        {
            SortingModel model = new SortingModel(Start);
            model.Scramble(_steps);
            List<int> values = new List<int>();
            for (int i = 0; i < model.Count; i++) values.Add(model.ValueAt(i));
            values.Sort();
            List<int> expected = new List<int>(Start);
            expected.Sort();
            CollectionAssert.AreEqual(expected, values);
        }

        // ------------------------------------------------------------------ graphs

        const int A = 1, B = 2, C = 3, D = 4, E = 5, F = 6, G = 7;

        static GraphModel Graph()
        {
            return new GraphModel(7, GraphStation.Edges);
        }

        static string Names(IReadOnlyList<int> nodes)
        {
            string text = string.Empty;
            for (int i = 0; i < nodes.Count; i++) text += GraphModel.Name(nodes[i]);
            return text;
        }

        [Test]
        public void BreadthFirstVisitsInWavesAndOnlyReachesEachNodeOnce()
        {
            GraphModel graph = Graph();
            graph.BreadthFirst(A, _steps);
            Assert.AreEqual("ABCDEGF", Names(graph.Order));

            HashSet<int> reached = new HashSet<int>();
            HashSet<int> visited = new HashSet<int>();
            foreach (OpStep step in _steps)
            {
                if (step.Kind == OpKind.Link && step.Pointer == Pointer.Next)
                {
                    Assert.IsTrue(reached.Add(step.B), GraphModel.Name(step.B) + " was reached twice.");
                }
                else if (step.Kind == OpKind.Visit)
                {
                    Assert.IsTrue(reached.Contains(step.A), GraphModel.Name(step.A) + " was visited before it was reached.");
                    visited.Add(step.A);
                }
            }

            Assert.AreEqual(7, visited.Count);
        }

        [Test]
        public void DepthFirstGoesDeepBeforeWide()
        {
            GraphModel graph = Graph();
            graph.DepthFirst(A, _steps);
            Assert.AreEqual("ABCEFDG", Names(graph.Order));

            OpStep last = default(OpStep);
            foreach (OpStep step in _steps)
            {
                if (step.Kind == OpKind.Frontier) last = step;
            }

            Assert.AreEqual(string.Empty, last.Key, "The call stack should be empty at the end.");
        }

        [Test]
        public void DijkstraFindsTheCheapestPathNotTheShortestInEdges()
        {
            GraphModel graph = Graph();
            Assert.AreEqual(7, graph.ShortestPath(A, F, _steps));
            Assert.AreEqual("ACGEF", PathOf(), "The cheapest way to F is A C G E F.");

            // Without C–G, the way through E directly is cheapest.
            graph.Toggle(graph.EdgeBetween(C, G), null);
            _steps.Clear();
            Assert.AreEqual(10, graph.ShortestPath(A, F, _steps));
            Assert.AreEqual("ACEF", PathOf());

            // Without E–F as well, F is reached through D.
            graph.Toggle(graph.EdgeBetween(E, F), null);
            _steps.Clear();
            Assert.AreEqual(14, graph.ShortestPath(A, F, _steps));
            Assert.AreEqual("ACBDF", PathOf());
        }

        [Test]
        public void DijkstraSaysSoWhenThereIsNoPath()
        {
            GraphModel graph = Graph();
            graph.Toggle(graph.EdgeBetween(D, F), null);
            graph.Toggle(graph.EdgeBetween(E, F), null);
            Assert.AreEqual(GraphModel.Unreached, graph.ShortestPath(A, F, _steps));
            Assert.AreEqual(OpKind.Fail, _steps[_steps.Count - 1].Kind);

            graph.PutAllEdgesBack();
            Assert.AreEqual(graph.EdgeCount, graph.EdgesOn);
        }

        /// <summary>The path the narration paints, start first.</summary>
        string PathOf()
        {
            string path = string.Empty;
            foreach (OpStep step in _steps)
            {
                if (step.Kind != OpKind.Link || step.Pointer != Pointer.Path) continue;
                if (path.Length == 0) path = GraphModel.Name(step.A);
                Assert.AreEqual(path[path.Length - 1].ToString(), GraphModel.Name(step.A), "The path is not continuous.");
                path += GraphModel.Name(step.B);
            }

            return path;
        }

        // -------------------------------------------------------------- traversals

        static string Values(IReadOnlyList<int> ids)
        {
            List<string> values = new List<string>();
            for (int i = 0; i < ids.Count; i++) values.Add(TraversalModel.ValueAt(TraversalModel.SlotOf(ids[i])).ToString());
            return string.Join(" ", values);
        }

        [Test]
        public void TheFourWalksVisitInTheirTextbookOrders()
        {
            TraversalModel tree = new TraversalModel();
            tree.Preorder(_steps);
            Assert.AreEqual("50 30 20 10 40 70 60 65 80", Values(tree.Order), "preorder");
            tree.Inorder(null);
            Assert.AreEqual("10 20 30 40 50 60 65 70 80", Values(tree.Order), "inorder of a search tree is sorted");
            tree.Postorder(null);
            Assert.AreEqual("10 20 40 30 65 60 80 70 50", Values(tree.Order), "postorder");
            tree.LevelOrder(null);
            Assert.AreEqual("50 30 70 20 40 60 80 10 65", Values(tree.Order), "level order");
        }

        [Test]
        public void EveryWalkNarratesOneVisitPerNodeAndEndsWithNothingWaiting()
        {
            TraversalModel tree = new TraversalModel();
            System.Action<List<OpStep>>[] walks = { tree.Preorder, tree.Inorder, tree.Postorder, tree.LevelOrder };
            foreach (System.Action<List<OpStep>> walk in walks)
            {
                _steps.Clear();
                walk(_steps);
                int visits = 0;
                string waiting = null;
                foreach (OpStep step in _steps)
                {
                    if (step.Kind == OpKind.Visit) visits++;
                    if (step.Kind == OpKind.Frontier) waiting = step.Key;
                }

                Assert.AreEqual(TraversalModel.Count, visits, "Each node is visited exactly once.");
                Assert.AreEqual(string.Empty, waiting, "Nothing should be left waiting at the end.");
            }
        }

        // ---------------------------------------------------------------- probing

        [Test]
        public void LinearProbingStepsPastTakenSlotsAndWrapsRound()
        {
            ProbingModel table = new ProbingModel(10, new[] { 9, 15 });
            Assert.IsTrue(table.Insert(22, _steps));
            Assert.AreEqual(2, table.SlotOf(22), "22 goes home to slot 2.");
            Assert.IsTrue(table.Insert(42, null));
            Assert.AreEqual(3, table.SlotOf(42), "42's home, 2, is taken: one step on.");
            Assert.IsTrue(table.Insert(32, null));
            Assert.AreEqual(4, table.SlotOf(32), "32 probes 2 and 3 before 4.");
            Assert.IsTrue(table.Insert(19, null));
            Assert.AreEqual(0, table.SlotOf(19), "19's home, 9, is taken: it wraps round to 0.");
            Assert.IsFalse(table.Insert(22, null), "A key already there is not added twice.");
        }

        [Test]
        public void ATombstoneKeepsSearchesGoingAndIsReused()
        {
            ProbingModel table = new ProbingModel(10, new[] { 22, 42, 32 });
            Assert.IsTrue(table.Delete(42, null));
            Assert.IsTrue(table.IsTombstone(3), "Deleting leaves a tombstone.");

            _steps.Clear();
            Assert.AreEqual(4, table.Search(32, _steps), "32 is still found, past the tombstone.");
            Assert.AreEqual(OpKind.Found, _steps[_steps.Count - 2].Kind);

            _steps.Clear();
            Assert.AreEqual(-1, table.Search(52, _steps), "52 is not there: the search stops at empty slot 5.");
            Assert.AreEqual(OpKind.Fail, _steps[_steps.Count - 1].Kind);

            Assert.IsTrue(table.Insert(62, null));
            Assert.AreEqual(3, table.SlotOf(62), "An insert reuses the first tombstone on its way.");
            Assert.AreEqual(0, table.Tombstones);
        }

        [Test]
        public void TheAdjacencyListNamesEveryEdgeTwice()
        {
            GraphModel graph = Graph();
            graph.AdjacencyList(_steps);
            int mentions = 0;
            foreach (OpStep step in _steps)
            {
                if (step.Kind != OpKind.Visit) continue;
                mentions += step.Caption.Split('(').Length - 1;
            }

            Assert.AreEqual(graph.EdgeCount * 2, mentions, "An undirected edge is in both its nodes' lists.");
        }
    }
}
