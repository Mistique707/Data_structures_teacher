using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Pivot.Core;
using Pivot.Interaction;
using Pivot.Stations;
using Pivot.Structures;
using Pivot.UI;
using Pivot.Utils;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Pivot.PlayTests
{
    /// <summary>
    /// The title screen and the data-structure stations, driven the way a person drives
    /// them: the real mouse clicking the real buttons on the boards, and the real N key.
    ///
    /// Animations run four times faster than normal so a whole demo fits in a test, which
    /// changes how long each beat lasts and nothing about what happens on it.
    /// </summary>
    public class StationPlayTests : LabInputFixture
    {
        StationGuide _guide;
        float _speed;

        IEnumerator Open()
        {
            yield return LoadLab();
            _guide = Object.FindAnyObjectByType<StationGuide>();
            Assert.IsNotNull(_guide, "No station guide in the running scene.");
            _speed = TweenRunner.SpeedMultiplier;
            TweenRunner.SpeedMultiplier = 4f;
        }

        public override void TearDown()
        {
            if (_speed > 0f) TweenRunner.SpeedMultiplier = _speed;
            base.TearDown();
        }

        // ---------------------------------------------------------------- helpers

        static MenuButton FindButton(Component scope, string label)
        {
            MenuButton[] buttons = scope.GetComponentsInChildren<MenuButton>(true);
            List<string> seen = new List<string>();
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i].Label != null && buttons[i].Label.StartsWith(label)) return buttons[i];
                seen.Add(buttons[i].Label);
            }

            Assert.Fail("No button '" + label + "' on " + scope.name + ". It has: " + string.Join(" | ", seen));
            return null;
        }

        /// <summary>Stands in front of a button and clicks it with the real left mouse button.</summary>
        IEnumerator Click(MenuButton button)
        {
            AimAt(Locomotion(), button.transform);
            yield return Seconds(0.1f);

            // Held until the button reports the press: the interactor's select lands a frame
            // after the input does, and a click released inside that frame is lost.
            int before = button.Presses;
            yield return PressAction(_mouse.leftButton, PivotActions.Instance.Grab, "click on " + button.Label);
            yield return Until(() => button.Presses > before, 1f,
                () => "Clicking '" + button.Label + "' did not press it.");
            yield return ReleaseAction(_mouse.leftButton, PivotActions.Instance.Grab, "click on " + button.Label);
        }

        static IEnumerator Settled(Station station, float seconds)
        {
            yield return Until(() => !station.Busy, seconds, () => station.Title + " never finished its operation.");
        }

        static float FloorDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        static Vector3 Viewer()
        {
            return RigManager.Instance.Viewer.position;
        }

        static Transform Stand(string station)
        {
            Transform root = GameObject.Find(station).transform;
            Transform stand = root.Find("Stand");
            Assert.IsNotNull(stand, station + " has no Stand.");
            return stand;
        }

        // ---------------------------------------------------------------- title

        [UnityTest]
        public IEnumerator TheSessionStartsAtTheTitleWithTheControlsWrittenOut()
        {
            yield return Open();
            yield return Seconds(0.2f);

            Assert.Less(FloorDistance(Viewer(), Stand("Title Stop").position), 0.6f,
                "The session did not start in front of the title screen.");

            TitleScreen title = Object.FindAnyObjectByType<TitleScreen>();
            Assert.IsNotNull(title, "No title screen in the running scene.");
            string controls = GameObject.Find("Controls").GetComponent<TMP_Text>().text;
            StringAssert.Contains("Next station", controls, "The title's control list misses Next station.");
            StringAssert.Contains("Walk in order", controls, "The title's control list misses the tree's keys.");
        }

        [UnityTest]
        public IEnumerator ATitleButtonTakesYouToItsStation()
        {
            yield return Open();
            TitleScreen title = Object.FindAnyObjectByType<TitleScreen>();

            yield return Click(FindButton(title, "Linked list"));
            yield return Seconds(0.1f);

            Assert.Less(FloorDistance(Viewer(), Stand("Linked List Station").position), 0.6f,
                "Clicking Linked list on the title did not take the viewer to the linked list.");
        }

        [UnityTest]
        public IEnumerator NextStationWalksTheLabInOrder()
        {
            yield return Open();

            yield return Tap(_keyboard.nKey, PivotActions.Instance.NextStation, "N");
            yield return Seconds(0.1f);
            Assert.Less(FloorDistance(Viewer(), Stand("Tree Stop").position), 0.6f,
                "N from the title did not go to the tree.");

            yield return Tap(_keyboard.nKey, PivotActions.Instance.NextStation, "N");
            yield return Seconds(0.1f);
            Assert.Less(FloorDistance(Viewer(), Stand("Linked List Station").position), 0.6f,
                "N from the tree did not go on to the linked list.");
        }

        // ---------------------------------------------------------------- stations

        [UnityTest]
        public IEnumerator StackButtonsPushAndPop()
        {
            yield return Open();
            StackStation stack = Object.FindAnyObjectByType<StackStation>();
            Assert.AreEqual(3, stack.Model.Count, "The stack should start with three items.");

            yield return Click(FindButton(stack, "push"));
            yield return Settled(stack, 10f);
            Assert.AreEqual(4, stack.Model.Count, "push did not add an item.");
            Assert.AreEqual(16, stack.Model.ValueAt(stack.Model.Top), "push did not put 16 on top.");
            int pushed = stack.Model.IdAt(stack.Model.Top);
            Assert.IsNotNull(stack.ElementOf(pushed), "The pushed item is not drawn.");
            StringAssert.Contains("push(16)", stack.Board.Headline, "The board does not name the operation.");
            StringAssert.Contains("4 of 6", stack.Board.Readout, "The readout did not update.");

            yield return Click(FindButton(stack, "pop"));
            yield return Settled(stack, 10f);
            Assert.AreEqual(3, stack.Model.Count, "pop did not take the item off.");
            Assert.IsNull(stack.ElementOf(pushed), "The popped item is still drawn.");
        }

        [UnityTest]
        public IEnumerator QueueDemoWrapsRearRoundToSlotZero()
        {
            yield return Open();
            QueueStation queue = Object.FindAnyObjectByType<QueueStation>();

            yield return Click(FindButton(queue, "Demo: wrap round"));
            yield return Settled(queue, 40f);

            Assert.AreEqual(6, queue.Model.Count, "Three out and six in should leave six.");
            Assert.AreEqual(3, queue.Model.Front, "Front should have moved on by three.");
            Assert.AreEqual(1, queue.Model.Rear, "Rear should have wrapped round past slot 7 to slot 1.");
        }

        /// <summary>
        /// The show the lab was asked for. Every reference around 30 must already point past
        /// it by the time it disappears, and it must have dropped out of the row first, so
        /// the skip is something seen rather than something inferred.
        /// </summary>
        [UnityTest]
        public IEnumerator TheDoublyLinkedDeleteRepointsBothNeighboursBeforeTheNodeGoes()
        {
            yield return Open();
            LinkedListStation list = Object.FindAnyObjectByType<LinkedListStation>();

            yield return Click(FindButton(list, "Demo: delete (doubly)"));
            yield return Until(() => list.Model.Count == 5 && list.Model.Doubly && list.Busy, 5f,
                () => "The demo did not rebuild the doubly linked list.");

            int id20 = 0, id30 = 0, id40 = 0;
            List<int> ids = new List<int>();
            list.Model.CollectIds(ids);
            for (int i = 0; i < ids.Count; i++)
            {
                if (list.Model.ValueOf(ids[i]) == 20) id20 = ids[i];
                if (list.Model.ValueOf(ids[i]) == 30) id30 = ids[i];
                if (list.Model.ValueOf(ids[i]) == 40) id40 = ids[i];
            }

            // The model jumps to the end of the delete as soon as it starts playing, so the
            // view is what is watched here, a frame at a time.
            yield return Until(() => list.ElementOf(id30) != null, 5f, () => "30 was never drawn.");
            bool sank = false;
            bool gone = false;
            float limit = Time.realtimeSinceStartup + 30f;
            while (!gone && Time.realtimeSinceStartup < limit)
            {
                NodeView thirty = list.ElementOf(id30);
                if (thirty == null)
                {
                    gone = true;
                    NodeView twenty = list.ElementOf(id20);
                    NodeView forty = list.ElementOf(id40);
                    Assert.IsTrue(sank, "30 vanished without first dropping out of the row.");
                    Assert.AreSame(forty.transform, list.ArrowOf(id20, Pointer.Next).To,
                        "When 30 went, 20.next was not yet pointing at 40.");
                    Assert.AreSame(twenty.transform, list.ArrowOf(id40, Pointer.Prev).To,
                        "When 30 went, 40.prev was not yet pointing at 20.");
                    break;
                }

                if (thirty.BasePosition.y < -0.1f) sank = true;
                yield return null;
            }

            Assert.IsTrue(gone, "30 was never deleted.");
            yield return Settled(list, 20f);

            List<int> values = new List<int>();
            list.Model.CollectIds(ids);
            for (int i = 0; i < ids.Count; i++) values.Add(list.Model.ValueOf(ids[i]));
            CollectionAssert.AreEqual(new[] { 10, 20, 40, 50 }, values, "The list after the delete is wrong.");

            string log = list.Board.Log;
            int found = log.IndexOf("Found 30");
            int next = log.IndexOf("20.next = 40");
            int prev = log.IndexOf("40.prev = 20");
            int unlinked = log.IndexOf("30 is unlinked");
            Assert.IsTrue(found >= 0 && found < next && next < prev && prev < unlinked,
                "The board did not narrate find, re-point next, re-point prev, unlink, in that order:\n" + log);
        }

        [UnityTest]
        public IEnumerator TheHashMapChainsACollisionAndGrowsPastThreeQuarters()
        {
            yield return Open();
            HashMapStation hash = Object.FindAnyObjectByType<HashMapStation>();

            string[] puts = { "put cat = 3", "put act = 1", "put dog = 5", "put owl = 2" };
            for (int i = 0; i < puts.Length; i++)
            {
                yield return Click(FindButton(hash, puts[i]));
                yield return Settled(hash, 30f);
                if (i == 1)
                {
                    int head = hash.Model.BucketHead(0);
                    Assert.AreEqual("cat", hash.Model.KeyOf(head), "cat should head bucket 0.");
                    Assert.AreEqual("act", hash.Model.KeyOf(hash.Model.NextOf(head)),
                        "act hashes to bucket 0 too, so it should be chained after cat.");
                    Assert.AreSame(hash.ElementOf(hash.Model.NextOf(head)).transform, hash.ArrowFrom(head).To,
                        "No arrow is drawn from cat to act.");
                }
            }

            Assert.AreEqual(8, hash.Model.BucketCount, "A fourth entry in four buckets should have doubled the table.");
            Assert.AreEqual(8, hash.ShownBuckets, "The row of buckets did not grow with the table.");
            for (int b = 0; b < hash.Model.BucketCount; b++)
            {
                int head = hash.Model.BucketHead(b);
                ArrowView arrow = hash.ArrowFrom(HashMapStation.BucketKey(b));
                if (head == 0) Assert.IsNull(arrow, "Empty bucket " + b + " still has an arrow out of it.");
                else Assert.AreSame(hash.ElementOf(head).transform, arrow.To, "Bucket " + b + " points at the wrong entry.");
            }

            StringAssert.Contains("4 entries in 8 buckets", hash.Board.Readout, "The readout did not follow the grow.");
        }

        /// <summary>
        /// The heap is one array drawn two ways. After an insert and an extract, every slot of
        /// the array row shows what the model holds there, every item sits in the tree at the
        /// same slot, and an edge leads into each occupied slot but the root.
        /// </summary>
        [UnityTest]
        public IEnumerator TheHeapKeepsItsTreeAndItsArrayInStep()
        {
            yield return Open();
            HeapStation heap = Object.FindAnyObjectByType<HeapStation>();
            Assert.AreEqual(3, heap.Model.ValueAt(0), "The starting heap's minimum is 3.");

            yield return Click(FindButton(heap, "insert"));
            yield return Settled(heap, 15f);
            Assert.AreEqual(7, heap.Model.Count, "insert did not add an item.");
            Assert.IsTrue(heap.Model.IsHeap(), "insert broke heap order.");

            yield return Click(FindButton(heap, "extractMin"));
            yield return Settled(heap, 15f);
            Assert.AreEqual(6, heap.Model.Count, "extractMin did not take an item.");
            Assert.AreEqual(4, heap.Model.ValueAt(0), "With 3 gone, the 4 just inserted is the minimum.");
            Assert.IsTrue(heap.Model.IsHeap(), "extractMin broke heap order.");

            for (int slot = 0; slot < heap.Model.Capacity; slot++)
            {
                bool used = slot < heap.Model.Count;
                Assert.AreEqual(used ? heap.Model.ValueAt(slot).ToString() : string.Empty, heap.Cell(slot).Value,
                    "Array slot " + slot + " shows the wrong value.");
                Assert.AreEqual(used && slot > 0, heap.EdgeInto(slot) != null, "Slot " + slot + "'s edge is wrong.");
                if (!used) continue;

                NodeView item = heap.ElementOf(heap.Model.IdAt(slot));
                Assert.IsNotNull(item, "Slot " + slot + "'s item is not drawn.");
                Assert.Less(Vector3.Distance(heap.Tree(slot), item.BasePosition), 1e-3f,
                    "Slot " + slot + "'s item is not in slot " + slot + " of the tree.");
            }
        }

        /// <summary>
        /// Enter, or the board's step button for a headset, holds the running operation and
        /// shows one beat per press; timed playback returns once everything queued is done.
        /// Run at normal speed so a beat cannot slip through between the presses.
        /// </summary>
        [UnityTest]
        public IEnumerator EnterAndTheStepButtonTakeAnOperationOneBeatAtATime()
        {
            yield return Open();
            TweenRunner.SpeedMultiplier = 1f;
            StackStation stack = Object.FindAnyObjectByType<StackStation>();

            yield return Click(FindButton(stack, "Demo: overflow"));
            yield return Tap(_keyboard.enterKey, PivotActions.Instance.Step, "Enter");
            Assert.IsTrue(stack.Stepping, "Enter during an operation did not start stepping.");
            StringAssert.Contains("Stepping", stack.Board.Readout, "The board does not say it is stepping.");

            int held = stack.BeatsPlayed;
            yield return Seconds(2f);
            Assert.AreEqual(held, stack.BeatsPlayed, "The operation kept playing on its own while stepping.");

            yield return Tap(_keyboard.enterKey, PivotActions.Instance.Step, "Enter");
            Assert.AreEqual(held + 1, stack.BeatsPlayed, "Enter did not show exactly one more beat.");

            yield return Click(FindButton(stack, "step"));
            Assert.AreEqual(held + 2, stack.BeatsPlayed, "The step button did not show exactly one more beat.");

            for (int i = 0; i < 400 && stack.Busy; i++)
            {
                stack.Step();
                yield return null;
            }

            Assert.IsFalse(stack.Busy, "Stepping never reached the end of the demo.");
            Assert.IsFalse(stack.Stepping, "Stepping did not end with the demo.");
            Assert.AreEqual(4, stack.Model.Count, "Six pushes, one overflow and two pops should leave four.");
            StringAssert.Contains("4 of 6", stack.Board.Readout, "The readout did not come back after stepping.");
        }

        [UnityTest]
        public IEnumerator TheSpeedButtonSlowsTheLabDown()
        {
            yield return Open();
            TweenRunner.SpeedMultiplier = 1f;
            QueueStation queue = Object.FindAnyObjectByType<QueueStation>();

            yield return Click(FindButton(queue, "speed"));
            Assert.AreEqual(0.5f, TweenRunner.SpeedMultiplier, 1e-4f, "speed did not halve the pace.");
            StringAssert.Contains("half speed", queue.Board.Headline, "The board does not say what the pace is now.");
        }

        [UnityTest]
        public IEnumerator TheTitleTakesYouToTheGraphAndTheSorts()
        {
            yield return Open();
            TitleScreen title = Object.FindAnyObjectByType<TitleScreen>();

            yield return Click(FindButton(title, "Graph"));
            yield return Seconds(0.1f);
            Assert.Less(FloorDistance(Viewer(), Stand("Graph Station").position), 0.6f,
                "Clicking Graph on the title did not take the viewer to the graph.");

            _guide.Place(_guide.Count - 1);
            yield return Seconds(0.1f);
            yield return Click(FindButton(title, "Sorting and searching"));
            yield return Seconds(0.1f);
            Assert.Less(FloorDistance(Viewer(), Stand("Sorting Station").position), 0.6f,
                "Clicking Sorting and searching on the title did not take the viewer to the sorts.");
        }

        /// <summary>
        /// Quick sort from the board leaves the model sorted and every item standing over
        /// its own slot; binary search then leaves mid under the slot holding 31.
        /// </summary>
        [UnityTest]
        public IEnumerator QuickSortThenBinarySearchFromTheBoard()
        {
            yield return Open();
            SortingStation sorting = Object.FindAnyObjectByType<SortingStation>();
            Assert.IsFalse(sorting.Model.IsSorted(), "The array should start unsorted.");

            yield return Click(FindButton(sorting, "binary search 31"));
            yield return Settled(sorting, 10f);
            StringAssert.Contains("sorted array", sorting.Board.Headline, "Binary search on an unsorted array should refuse.");

            yield return Click(FindButton(sorting, "quick sort"));
            yield return Settled(sorting, 40f);
            Assert.IsTrue(sorting.Model.IsSorted(), "quick sort did not sort the array.");
            AssertStandsOverSlots(sorting);

            yield return Click(FindButton(sorting, "binary search 31"));
            yield return Settled(sorting, 15f);
            yield return Seconds(0.3f);

            int slot = -1;
            for (int i = 0; i < sorting.Model.Count; i++)
            {
                if (sorting.Model.ValueAt(i) == 31) slot = i;
            }

            Assert.IsTrue(sorting.Mid.gameObject.activeSelf, "mid is not shown after the search.");
            Assert.AreEqual(sorting.Cell(slot).transform.localPosition.x, sorting.Mid.transform.localPosition.x, 1e-3f,
                "mid does not point at the slot holding 31.");
        }

        [UnityTest]
        public IEnumerator MergeSortGoesThroughTheTemporaryArrayAndBack()
        {
            yield return Open();
            SortingStation sorting = Object.FindAnyObjectByType<SortingStation>();
            GameObject temp = sorting.transform.Find("Stage/Temp 0").gameObject;
            Assert.IsFalse(temp.activeSelf, "The temporary array should be hidden until merge sort runs.");

            yield return Click(FindButton(sorting, "merge sort"));
            yield return Until(() => temp.activeSelf, 5f, () => "Merge sort did not bring out the temporary array.");
            yield return Settled(sorting, 60f);

            Assert.IsTrue(sorting.Model.IsSorted(), "merge sort did not sort the array.");
            Assert.IsFalse(temp.activeSelf, "The temporary array stayed out after the sort.");
            AssertStandsOverSlots(sorting);
        }

        static void AssertStandsOverSlots(SortingStation sorting)
        {
            for (int slot = 0; slot < sorting.Model.Count; slot++)
            {
                NodeView item = sorting.ElementOf(sorting.Model.IdAt(slot));
                Assert.IsNotNull(item, "Slot " + slot + "'s item is not drawn.");
                Assert.Less(Vector3.Distance(sorting.Over(slot, sorting.Model.ValueAt(slot)), item.BasePosition), 1e-3f,
                    "Slot " + slot + "'s item does not stand over slot " + slot + ".");
            }
        }

        /// <summary>
        /// BFS leaves an arrow into every node but the start, Dijkstra paints the cheapest
        /// path to F and writes its cost, and taking out C–G changes the answer.
        /// </summary>
        [UnityTest]
        public IEnumerator TheGraphSearchesFromTheBoard()
        {
            yield return Open();
            GraphStation graph = Object.FindAnyObjectByType<GraphStation>();

            yield return Click(FindButton(graph, "BFS from A"));
            yield return Settled(graph, 40f);
            Assert.AreEqual(7, graph.Model.Order.Count, "BFS did not visit every node.");
            Assert.IsNull(graph.ArrowInto(1), "Nothing should lead into the start.");
            for (int node = 2; node <= 7; node++)
            {
                Assert.IsNotNull(graph.ArrowInto(node), "BFS left no arrow into " + GraphModel.Name(node) + ".");
            }

            Assert.AreEqual(string.Empty, graph.Waiting(0).Value, "The queue should be empty at the end.");

            yield return Click(FindButton(graph, "shortest path A to F"));
            yield return Settled(graph, 40f);
            Assert.AreEqual("7", graph.CostOf(6), "F's cost should be 7, through C, G and E.");
            Assert.AreEqual("Node E", graph.ArrowInto(6).From.name, "The cheapest way into F is from E.");
            Assert.AreEqual(graph.PathColour, graph.ColourOf(6), "F is not painted as on the path.");

            int cg = graph.Model.EdgeBetween(3, 7);
            yield return Click(FindButton(graph, "edge C–G"));
            yield return Settled(graph, 10f);
            Assert.IsFalse(graph.LineShown(cg), "Taking out C–G did not hide its line.");

            yield return Click(FindButton(graph, "shortest path A to F"));
            yield return Settled(graph, 40f);
            Assert.AreEqual("10", graph.CostOf(6), "Without C–G the cheapest way to F costs 10.");
        }

        [UnityTest]
        public IEnumerator TheTreeMenuInsertsAValue()
        {
            yield return Open();
            TreeLab lab = Object.FindAnyObjectByType<TreeLab>();
            int before = lab.Tree.Count;

            yield return Click(FindButton(GameObject.Find("Tree Menu").transform, "insert a value"));
            yield return Seconds(0.2f);

            Assert.AreEqual(before + 1, lab.Tree.Count, "The tree menu's insert did not add a node.");
            Assert.IsTrue(lab.Tree.Contains(45), "The first value the menu inserts is 45.");
        }
    }
}
