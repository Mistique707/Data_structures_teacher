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
            Station.SetByHand(false);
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
            string controls = title.ControlsText;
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

            yield return Click(FindButton(stack, "Step"));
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

            yield return Click(FindButton(queue, "Speed"));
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

        /// <summary>
        /// Merge sort lifts the array into a row and splits it level by level: at the bottom
        /// every item sits alone, a gap apart from its neighbours. Then it all merges back up
        /// and drops onto the slots as bars again.
        /// </summary>
        [UnityTest]
        public IEnumerator MergeSortSplitsIntoLevelsAndComesBackAsBars()
        {
            yield return Open();
            SortingStation sorting = Object.FindAnyObjectByType<SortingStation>();

            yield return Click(FindButton(sorting, "merge sort"));
            int first = sorting.Model.IdAt(0);
            yield return Until(() => sorting.DepthOf(first) == 3, 20f, () => "Merge sort never split down to single items.");

            float spacing = sorting.Cell(1).transform.localPosition.x - sorting.Cell(0).transform.localPosition.x;
            Assert.Greater(sorting.At(4, 1).x - sorting.At(3, 1).x, spacing + 0.05f, "The two halves should have a gap between them.");
            Assert.Less(sorting.At(0, 3).y, sorting.At(0, 0).y, "Each level down should sit lower.");

            yield return Settled(sorting, 60f);
            Assert.IsTrue(sorting.Model.IsSorted(), "merge sort did not sort the array.");
            for (int slot = 0; slot < sorting.Model.Count; slot++)
            {
                Assert.AreEqual(-1, sorting.DepthOf(sorting.Model.IdAt(slot)), "An item was left on a level after the sort.");
            }

            yield return Seconds(0.5f);
            AssertStandsOverSlots(sorting);
        }

        /// <summary>
        /// A button pressed while an operation plays does not wait its turn: the operation
        /// playing stops, its items snap to where it ends, and the new one starts at once.
        /// </summary>
        [UnityTest]
        public IEnumerator ShufflePressedMidSortStartsAtOnce()
        {
            yield return Open();
            SortingStation sorting = Object.FindAnyObjectByType<SortingStation>();
            TweenRunner.SpeedMultiplier = 1f;

            yield return Click(FindButton(sorting, "quick sort"));
            yield return Until(() => sorting.Progress > 0.2f, 20f, () => "Quick sort never got going.");
            Assert.AreEqual("Quick sort", sorting.Operation);

            yield return Click(FindButton(sorting, "shuffle"));
            Assert.AreEqual("Shuffle", sorting.Operation, "Shuffle waited behind the sort instead of starting.");
            TweenRunner.SpeedMultiplier = 4f;
            yield return Settled(sorting, 20f);
            yield return Seconds(0.5f);
            AssertStandsOverSlots(sorting);
        }

        /// <summary>By hand, a merge is made by dragging the smaller front item up into the row above.</summary>
        [UnityTest]
        public IEnumerator AMergeByHandDragsTheSmallerItemUpALevel()
        {
            yield return Open();
            Station.SetByHand(true);
            SortingStation sorting = Object.FindAnyObjectByType<SortingStation>();

            yield return Click(FindButton(sorting, "merge sort"));
            yield return Until(() => sorting.AwaitingHand, 30f, () => "Merge sort never waited for a hand.");
            HandTask task = sorting.Task;
            NodeView smaller = sorting.ElementOf(task.Element);
            int other = task.Focus == task.Element ? task.FocusToo : task.Focus;
            Assert.Less(smaller.Value, sorting.ElementOf(other).Value, "The task should be to move the smaller of the two.");

            int count = sorting.Model.Count;
            Transform stage = sorting.Cell(0).transform.parent;
            Vector3 place = stage.TransformPoint(sorting.At(task.Target % count, task.Target / count));
            Assert.Greater(place.y, smaller.transform.position.y, "The merged row should be above the halves.");

            yield return Drag(sorting, smaller, place);
            yield return Until(() => sorting.Handled == 1, 2f, () => "Dragging the smaller item up did not place it.");

            Station.SetByHand(false);
            yield return Settled(sorting, 60f);
            Assert.IsTrue(sorting.Model.IsSorted(), "The rest of the sort did not play out.");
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

        // ---------------------------------------------------------------- by hand

        /// <summary>Stands at a station's stop, where its whole stage is in view.</summary>
        static void StandAt(Station station)
        {
            Transform stop = station.transform;
            Locomotion().StandAt(stop.Find("Stand").position, stop.Find("Focus").position);
        }

        /// <summary>Takes an element with the real mouse, carries it to a point, and lets go.</summary>
        IEnumerator Drag(Station station, NodeView item, Vector3 to)
        {
            DesktopLocomotion rig = Locomotion();
            StandAt(station);
            yield return null;
            LookAt(rig, item.transform.position);
            yield return Seconds(0.1f);

            int mistakes = station.Mistakes;
            yield return PressAction(_mouse.leftButton, PivotActions.Instance.Grab, "grab " + item.Value);
            yield return Until(() => station.Carrying || station.Mistakes > mistakes, 1f,
                () => "Pressing on " + item.Value + " did not take it.");

            LookAt(rig, to);
            yield return Seconds(0.2f);
            yield return ReleaseAction(_mouse.leftButton, PivotActions.Instance.Grab, "drop " + item.Value);
            yield return Seconds(0.15f);
        }

        /// <summary>Grabs an element with the real mouse and lets go: a pick.</summary>
        IEnumerator Pick(Station station, NodeView item)
        {
            DesktopLocomotion rig = Locomotion();
            StandAt(station);
            yield return null;
            LookAt(rig, item.transform.position);
            yield return Seconds(0.05f);

            int handled = station.Handled;
            int mistakes = station.Mistakes;
            yield return PressAction(_mouse.leftButton, PivotActions.Instance.Grab, "pick " + item.name);
            yield return Until(() => station.Handled > handled || station.Mistakes > mistakes, 1f,
                () => "Picking did not register.");
            yield return ReleaseAction(_mouse.leftButton, PivotActions.Instance.Grab, "let go");
        }

        [UnityTest]
        public IEnumerator TheTitleModeButtonSwitchesEveryBoard()
        {
            yield return Open();
            TitleScreen title = Object.FindAnyObjectByType<TitleScreen>();
            StackStation stack = Object.FindAnyObjectByType<StackStation>();

            yield return Click(FindButton(title, "By hand"));
            Assert.IsTrue(Station.ByHand, "The title's By hand button did not switch to by hand.");
            Assert.IsTrue(FindButton(title, "By hand").Selected, "The title does not show By hand as chosen.");
            Assert.IsNotNull(FindButton(stack, "Mode: By hand"), "The stack's board does not show the new mode.");
            StringAssert.Contains("BY HAND", stack.transform.Find("Board/Canvas/Mode Chip/Mode").GetComponent<TMP_Text>().text,
                "The stack's mode chip does not show the new mode.");

            yield return Click(FindButton(stack, "Mode"));
            Assert.IsFalse(Station.ByHand, "The board's mode button did not switch back to watching.");
        }

        /// <summary>
        /// By hand, push waits with the new item on the tray. Dropping it in the wrong slot
        /// sends it back and counts a miss; dropping it on top pushes it.
        /// </summary>
        [UnityTest]
        public IEnumerator PushByHandWaitsForTheItemToBeDroppedOnTop()
        {
            yield return Open();
            Station.SetByHand(true);
            StackStation stack = Object.FindAnyObjectByType<StackStation>();

            yield return Click(FindButton(stack, "push"));
            yield return Until(() => stack.AwaitingHand, 10f, () => "push never waited for a hand.");
            Assert.AreEqual(HandKind.Move, stack.Task.Kind);
            Assert.AreEqual(3, stack.Task.Target, "Three items in: the new one goes in slot 3.");
            StringAssert.Contains("Your turn", stack.Board.Headline, "The board does not say what to do.");

            NodeView item = stack.ElementOf(stack.Task.Element);
            Assert.IsNotNull(item, "The new item is not on the tray.");
            Transform cells = stack.transform.Find("Stage");

            yield return Drag(stack, item, cells.Find("Cell 5").position);
            Assert.AreEqual(1, stack.Misses, "A drop in the wrong slot should count as a miss.");
            Assert.IsTrue(stack.AwaitingHand, "A wrong drop should not do the step.");

            yield return Drag(stack, item, cells.Find("Cell 3").position);
            yield return Settled(stack, 10f);
            Assert.AreEqual(4, stack.Model.Count, "Dropping it on top did not push it.");
            Assert.AreEqual(1, stack.Handled, "The push was not counted as done by hand.");
            StringAssert.Contains("1 of 1 step by hand, 1 miss", stack.Board.Headline, "The summary is wrong.");
        }

        /// <summary>By hand, BFS waits for each node to be grabbed in the order it visits them.</summary>
        [UnityTest]
        public IEnumerator BreadthFirstByHandIsPickedNodeByNode()
        {
            yield return Open();
            Station.SetByHand(true);
            GraphStation graph = Object.FindAnyObjectByType<GraphStation>();

            yield return Click(FindButton(graph, "BFS from A"));
            yield return Until(() => graph.AwaitingHand, 10f, () => "BFS never waited for a hand.");
            Assert.AreEqual(HandKind.Pick, graph.Task.Kind);

            yield return Pick(graph, graph.ElementOf(4));
            Assert.AreEqual(1, graph.Mistakes, "Grabbing D first should be wrong: BFS starts at A.");

            int picks = 0;
            while (graph.Busy && picks < 12)
            {
                yield return Until(() => graph.AwaitingHand || !graph.Busy, 15f, () => "BFS stalled.");
                if (!graph.AwaitingHand) break;
                yield return Pick(graph, graph.ElementOf(graph.Task.Element));
                picks++;
            }

            yield return Settled(graph, 15f);
            Assert.AreEqual(7, graph.Handled, "Every visit should have been picked by hand.");
            Assert.AreEqual(7, graph.Model.Order.Count);
        }

        /// <summary>The step button does the waiting move instead, and the operation carries on.</summary>
        [UnityTest]
        public IEnumerator TheStepButtonDoesTheMoveForYou()
        {
            yield return Open();
            Station.SetByHand(true);
            HeapStation heap = Object.FindAnyObjectByType<HeapStation>();

            yield return Click(FindButton(heap, "insert"));
            int helped = 0;
            while (heap.Busy && helped < 10)
            {
                yield return Until(() => heap.AwaitingHand || !heap.Busy, 15f, () => "insert stalled.");
                if (!heap.AwaitingHand) break;
                yield return Click(FindButton(heap, "Step"));
                helped++;
            }

            yield return Settled(heap, 15f);
            Assert.Greater(helped, 0, "insert should have waited at least once.");
            Assert.AreEqual(7, heap.Model.Count);
            Assert.IsTrue(heap.Model.IsHeap(), "Steps done for you broke heap order.");
            StringAssert.Contains("0 of", heap.Board.Headline, "The summary should say none were by hand.");
        }

        /// <summary>
        /// By hand, bubble sort's first swap is made by dragging 12 onto 38; switching back to
        /// watching lets the rest play out.
        /// </summary>
        [UnityTest]
        public IEnumerator ASwapByHandThenWatchTheRest()
        {
            yield return Open();
            Station.SetByHand(true);
            SortingStation sorting = Object.FindAnyObjectByType<SortingStation>();

            yield return Click(FindButton(sorting, "bubble sort"));
            yield return Until(() => sorting.AwaitingHand, 10f, () => "bubble sort never waited for a hand.");
            NodeView twelve = sorting.ElementOf(sorting.Task.Other);
            Assert.AreEqual(12, twelve.Value, "The first swap is 38 and 12.");

            yield return Drag(sorting, twelve, sorting.Cell(0).transform.position);
            yield return Until(() => sorting.Handled == 1, 2f, () => "Dragging 12 onto 38's slot did not swap them.");

            Station.SetByHand(false);
            yield return Settled(sorting, 60f);
            Assert.IsTrue(sorting.Model.IsSorted(), "The rest of the sort did not play out.");
        }

        [UnityTest]
        public IEnumerator InorderWritesTheTreeOutSorted()
        {
            yield return Open();
            TraversalStation walk = Object.FindAnyObjectByType<TraversalStation>();

            yield return Click(FindButton(walk, "inorder"));
            yield return Settled(walk, 40f);
            string[] sorted = { "10", "20", "30", "40", "50", "60", "65", "70", "80" };
            for (int i = 0; i < sorted.Length; i++)
            {
                Assert.AreEqual(sorted[i], walk.Output(i).Value, "Visit " + i + " of inorder is wrong.");
            }
        }

        /// <summary>The probing demo: 42 and 32 probe past 22, 42 leaves a tombstone, 19 wraps to slot 0.</summary>
        [UnityTest]
        public IEnumerator TheProbingDemoLeavesATombstoneAndWraps()
        {
            yield return Open();
            ProbingStation probing = Object.FindAnyObjectByType<ProbingStation>();

            yield return Click(FindButton(probing, "Demo"));
            yield return Settled(probing, 90f);
            Assert.AreEqual(2, probing.Model.SlotOf(22));
            Assert.AreEqual(4, probing.Model.SlotOf(32), "32 should sit past 22 and the tombstone.");
            Assert.AreEqual(0, probing.Model.SlotOf(19), "19 should have wrapped round to slot 0.");
            Assert.AreEqual("deleted", probing.Cell(3).Value, "42's slot should show a tombstone.");

            NodeView nineteen = probing.ElementOf(probing.Model.IdAt(0));
            Assert.Less(Vector3.Distance(probing.Slot(0), nineteen.BasePosition), 1e-3f, "19 is not drawn in slot 0.");
        }

        /// <summary>By hand, a key dropped in its taken home slot goes back; dropped where probing ends, it goes in.</summary>
        [UnityTest]
        public IEnumerator ProbingByHandMeansFindingTheFreeSlot()
        {
            yield return Open();
            Station.SetByHand(true);
            ProbingStation probing = Object.FindAnyObjectByType<ProbingStation>();
            Transform stage = probing.transform.Find("Stage");

            yield return Click(FindButton(probing, "insert 22"));
            yield return Until(() => probing.AwaitingHand, 10f, () => "insert 22 never waited.");
            yield return Drag(probing, probing.ElementOf(probing.Task.Element), stage.Find("Cell 2").position);
            yield return Settled(probing, 10f);

            yield return Click(FindButton(probing, "insert 42"));
            yield return Until(() => probing.AwaitingHand, 10f, () => "insert 42 never waited.");
            NodeView key = probing.ElementOf(probing.Task.Element);
            yield return Drag(probing, key, stage.Find("Cell 2").position);
            Assert.AreEqual(1, probing.Misses, "Slot 2 is taken by 22: dropping 42 there is wrong.");

            yield return Drag(probing, key, stage.Find("Cell 3").position);
            yield return Settled(probing, 10f);
            Assert.AreEqual(3, probing.Model.SlotOf(42), "42 should be in slot 3.");
        }

        // ------------------------------------------------------------------- pages

        [UnityTest]
        public IEnumerator TheTitlePagesAndTabsSwitch()
        {
            yield return Open();
            TitleScreen title = Object.FindAnyObjectByType<TitleScreen>();
            Assert.AreEqual(0, title.Page, "The title should open on Home.");

            yield return Click(FindButton(title, "Controls"));
            Assert.AreEqual(1, title.Page, "The Controls tab did not open the Controls page.");
            StringAssert.Contains("Next station: N", title.ControlsText, "The keyboard page does not say N is Next station.");
            StringAssert.Contains("Watch / by hand: M", title.ControlsText, "The keyboard page does not list the mode key.");

            yield return Click(FindButton(title, "VR controllers"));
            Assert.IsTrue(FindButton(title, "VR controllers").Selected, "The VR controllers tab is not shown as chosen.");
            Assert.IsTrue(title.transform.Find("Title Panel/Canvas/Page Controls/Controllers").gameObject.activeSelf,
                "The VR controllers tab did not show the controllers.");
            TMP_Text a = title.transform.Find("Title Panel/Canvas/Page Controls/Controllers/Right controller/Cap 2/Key")
                .GetComponent<TMP_Text>();
            Assert.AreEqual("A", a.text, "Step should be on the right controller's A button.");

            yield return Click(FindButton(title, "Settings"));
            Assert.AreEqual(2, title.Page);
            yield return Click(FindButton(title, "0.5"));
            Assert.AreEqual(0.5f, TweenRunner.SpeedMultiplier, 1e-4f, "The 0.5x setting did not halve the pace.");
            Assert.IsTrue(FindButton(title, "0.5").Selected, "0.5x is not shown as chosen.");

            yield return Click(FindButton(title, "Home"));
            Assert.AreEqual(0, title.Page);
        }

        /// <summary>The desktop card says what to do at the nearest station; G hides it, M switches mode, H goes home.</summary>
        [UnityTest]
        public IEnumerator TheTaskCardFollowsTheNearestStationAndTheShortcutsWork()
        {
            yield return Open();
            TaskPanel card = null;
            foreach (TaskPanel panel in Object.FindObjectsByType<TaskPanel>(FindObjectsSortMode.None))
            {
                if (panel.name == "Card") card = panel;
            }

            Assert.IsNotNull(card, "No task card on the desktop.");
            StackStation stack = Object.FindAnyObjectByType<StackStation>();

            yield return Tap(_keyboard.mKey, PivotActions.Instance.ToggleMode, "M");
            Assert.IsTrue(Station.ByHand, "M did not switch to by hand.");

            yield return Click(FindButton(stack, "push"));
            yield return Until(() => stack.AwaitingHand, 10f, () => "push never waited.");
            StandAt(stack);
            yield return Seconds(0.3f);
            Assert.AreEqual("Stack", card.Place, "The card does not name the nearest station.");
            StringAssert.Contains("YOUR TURN", card.Status, "The card does not say it is the learner's turn.");

            yield return Tap(_keyboard.gKey, PivotActions.Instance.Guide, "G");
            yield return Seconds(0.4f);
            Assert.IsFalse(card.Visible, "G did not hide the card.");
            yield return Tap(_keyboard.gKey, PivotActions.Instance.Guide, "G");
            yield return Seconds(0.4f);
            Assert.IsTrue(card.Visible, "G did not bring the card back.");

            yield return Tap(_keyboard.hKey, PivotActions.Instance.Title, "H");
            yield return Seconds(0.1f);
            Assert.Less(FloorDistance(Viewer(), Stand("Title Stop").position), 0.6f, "H did not go back to the title.");
        }

        /// <summary>
        /// The headset's wrist menu shows while the left palm faces the eyes and hides when it turns away,
        /// unless pinned. Driven with the headset rig switched on and its left controller posed by hand.
        /// </summary>
        [UnityTest]
        public IEnumerator TheWristMenuShowsWhenThePalmTurnsToTheEyes()
        {
            yield return Open();
            TaskPanel wrist = null;
            foreach (TaskPanel panel in Object.FindObjectsByType<TaskPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (panel.name == "Hand Menu") wrist = panel;
            }

            Assert.IsNotNull(wrist, "No wrist menu on the headset rig.");
            Transform left = wrist.transform.parent;
            Transform origin = left.parent.parent;
            origin.gameObject.SetActive(true);
            foreach (UnityEngine.InputSystem.XR.TrackedPoseDriver driver in
                     origin.GetComponentsInChildren<UnityEngine.InputSystem.XR.TrackedPoseDriver>(true)) driver.enabled = false;
            foreach (MonoBehaviour behaviour in origin.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour.GetType().Name == "XRInputModalityManager") behaviour.enabled = false;
            }

            left.gameObject.SetActive(true);
            Transform eye = RigManager.Instance.Viewer;
            Vector3 at = eye.position + eye.forward * 0.35f - Vector3.up * 0.15f;
            Vector3 toEye = (eye.position - at).normalized;

            left.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.Cross(toEye, Vector3.up), Vector3.up));
            yield return Seconds(0.5f);
            Assert.IsTrue(wrist.Visible, "Turning the left palm to the eyes did not show the menu.");

            left.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.Cross(-toEye, Vector3.up), Vector3.up));
            yield return Seconds(0.5f);
            Assert.IsFalse(wrist.Visible, "Turning the palm away did not hide the menu.");

            wrist.ToggleGuide();
            yield return Seconds(0.5f);
            Assert.IsTrue(wrist.Visible, "A pinned menu should show with the palm turned away.");
            origin.gameObject.SetActive(false);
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
