using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Pivot.Core;
using Pivot.Interaction;
using Pivot.Structures;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Pivot.PlayTests
{
    /// <summary>
    /// Building the tree by hand, through the real mouse button.
    ///
    /// Each test picks a value out of the bin the way a player does — stand in front of
    /// it, press — turns the view to line it up with a slot, and lets go. What has to
    /// come out is the lesson: every empty slot shows the range it takes, exactly one
    /// takes the carried value, letting go there inserts it into the live model, and
    /// letting go anywhere else is refused with the range named in so many words and the
    /// value sent home. It is never moved to the right slot on the player's behalf.
    /// </summary>
    public class InsertPlayTests : LabInputFixture
    {
        TreeLab _lab;
        OrbBin _bin;
        SlotField _slots;
        MouseRayInteractor _interactor;
        DesktopLocomotion _rig;

        readonly List<string> _refusals = new List<string>();
        readonly List<DropOutcome> _outcomes = new List<DropOutcome>();

        IEnumerator Open()
        {
            yield return LoadLab();

            _lab = Object.FindAnyObjectByType<TreeLab>();
            _bin = Object.FindAnyObjectByType<OrbBin>();
            _interactor = Object.FindAnyObjectByType<MouseRayInteractor>();
            _rig = Locomotion();
            Assert.IsNotNull(_lab, "No TreeLab in the running scene.");
            Assert.IsNotNull(_bin, "No OrbBin in the running scene.");
            _slots = _bin.Slots;
            Assert.IsNotNull(_slots, "The bin has no slot field to show.");

            _refusals.Clear();
            _outcomes.Clear();
            _bin.Dropped += Record;
        }

        public override void TearDown()
        {
            if (_bin != null) _bin.Dropped -= Record;
            base.TearDown();
        }

        void Record(BinOrb orb, DropOutcome outcome, string reason)
        {
            _outcomes.Add(outcome);
            if (reason != null) _refusals.Add(reason);
        }

        BinOrb Orb(int value)
        {
            for (int i = 0; i < _bin.Orbs.Count; i++)
            {
                if (_bin.Orbs[i].Value == value) return _bin.Orbs[i];
            }

            Assert.Fail("The bin has no orb for " + value + ".");
            return null;
        }

        /// <summary>Stands in front of the orb, presses the real button, and steps back to see the tree.</summary>
        IEnumerator PickUp(int value)
        {
            BinOrb orb = Orb(value);
            Assert.IsTrue(orb.gameObject.activeInHierarchy, value + " is not waiting in the bin.");

            AimAt(_rig, orb.transform);
            yield return Seconds(0.1f);

            yield return PressAction(_mouse.leftButton, PivotActions.Instance.Grab, "grab click");
            yield return Until(() => _bin.Carried == orb, 1f,
                () => "Pressing on " + value + " did not pick it up; carrying " +
                      (_bin.Carried != null ? _bin.Carried.Value.ToString() : "nothing") + ".");

            // Walk back to where the whole tree is in view. The orb comes along on the ray.
            _rig.transform.position = new Vector3(0f, _rig.transform.position.y, -1.4f);
        }

        int SlotIndex(int parentValue, ChildSide side)
        {
            BstNode parent = _lab.Tree.Find(parentValue);
            Assert.IsNotNull(parent, parentValue + " is not in the tree.");

            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots.SlotAt(i).Is(parent.Id, side)) return i;
            }

            Assert.Fail("No empty slot " + side + " of " + parentValue + " is showing.");
            return -1;
        }

        /// <summary>Turns the view until the carried orb is lined up with that slot.</summary>
        IEnumerator LineUpWith(int slot)
        {
            Vector3 world = _lab.View.NodeRoot.TransformPoint(_slots.SlotAt(slot).LocalPosition);
            LookAt(_rig, world);

            yield return Until(() => _slots.AimedIndex == slot, 1f,
                () => "Looking straight at slot " + slot + " (" + _slots.ViewAt(slot).Label +
                      "), the carried orb is lined up with " + _slots.AimedIndex + ".");
        }

        IEnumerator LetGo()
        {
            int before = _outcomes.Count;
            yield return ReleaseAction(_mouse.leftButton, PivotActions.Instance.Grab, "grab click");
            yield return Until(() => _outcomes.Count > before, 1f, () => "Letting go was never reported by the bin.");
        }

        /// <summary>Picks a value up and drops it into the one slot that takes it.</summary>
        IEnumerator Place(int value)
        {
            yield return PickUp(value);

            int parentId;
            ChildSide side;
            Assert.IsTrue(_lab.TryFindSlot(value, out parentId, out side), value + " has no slot to go to.");

            yield return LineUpWith(SlotIndex(_lab.Tree.GetById(parentId).Value, side));
            yield return LetGo();
            Assert.AreEqual(DropOutcome.Placed, _outcomes[_outcomes.Count - 1],
                value + " was let go on its own slot and not placed.");
        }

        // --------------------------------------------------------------------- tests

        [UnityTest]
        public IEnumerator CarryingAValueShowsEverySlotLabelledWithWhatItTakes()
        {
            yield return Open();
            yield return PickUp(45);

            Assert.IsTrue(_slots.IsShowing, "Picking up 45 did not show the tree's empty slots.");
            Assert.AreEqual(8, _slots.Count, "The seed tree has eight empty slots under its four leaves.");

            // Left to right, the labels tile the number line: no gap, no overlap.
            List<int> order = new List<int>();
            for (int i = 0; i < _slots.Count; i++) order.Add(i);
            order.Sort((a, b) => _slots.SlotAt(a).LocalPosition.x.CompareTo(_slots.SlotAt(b).LocalPosition.x));

            string[] expected = { "< 20", "20–30", "30–40", "40–50", "50–60", "60–70", "70–80", "> 80" };
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.AreEqual(expected[i], _slots.ViewAt(order[i]).Label,
                    "Slot " + i + " from the left is labelled wrongly.");
            }

            // Exactly one takes 45, and it is the one singled out.
            int takers = 0;
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots.SlotAt(i).Accepts(45)) takers++;
            }

            Assert.AreEqual(1, takers, "45 should have exactly one legal home.");
            Assert.AreEqual(SlotIndex(40, ChildSide.Right), _slots.LegalIndex,
                "The slot singled out for 45 is not the one right of 40.");

            yield return LetGo();
        }

        [UnityTest]
        public IEnumerator LettingGoOnItsSlotInsertsItIntoTheLiveTree()
        {
            yield return Open();
            BinOrb orb = Orb(45);

            yield return Place(45);

            BstNode placed = _lab.Tree.Find(45);
            Assert.IsNotNull(placed, "45 was placed but is not in the model.");
            Assert.AreEqual(8, _lab.Count);
            Assert.AreEqual(40, placed.Parent.Value, "45 should hang under 40.");
            Assert.IsFalse(placed.IsLeftChild, "45 should be the right child of 40.");
            Assert.IsTrue(_lab.Tree.IsValidBst());
            Assert.IsFalse(_slots.IsShowing, "The slots stayed up after the value was placed.");

            yield return Until(() => !orb.gameObject.activeSelf, 1f,
                () => "The 45 orb is still in the bin after 45 went into the tree.");

            NodeView view;
            Assert.IsTrue(_lab.View.TryGetNode(placed.Id, out view), "The view never drew the new node.");
            yield return Until(() => Vector3.Distance(view.transform.localPosition, view.BasePosition) < 0.01f, 2f,
                () => "The new node never arrived in its slot.");
        }

        [UnityTest]
        public IEnumerator LettingGoOnTheWrongSlotRefusesAndNamesTheInterval()
        {
            yield return Open();
            BinOrb orb = Orb(45);
            Vector3 home = orb.HomePosition;

            yield return PickUp(45);
            yield return LineUpWith(SlotIndex(60, ChildSide.Left));
            yield return LetGo();

            Assert.AreEqual(DropOutcome.Refused, _outcomes[0], "45 let go on the 50–60 slot was not refused.");
            Assert.AreEqual(1, _refusals.Count);
            Assert.AreEqual("45 can't go here — this slot only accepts values between 50 and 60.", _refusals[0],
                "The refusal has to name the interval, verbatim.");

            Assert.AreEqual(7, _lab.Count, "A refused drop changed the tree.");
            Assert.IsNull(_lab.Tree.Find(45), "45 went into the tree anyway.");

            yield return Until(() => Vector3.Distance(orb.transform.position, home) < 0.01f, 1.5f,
                () => "The refused orb did not go home; it is " +
                      Vector3.Distance(orb.transform.position, home) + " m away.");
            Assert.IsTrue(orb.gameObject.activeSelf, "The refused orb vanished instead of going home.");
        }

        [UnityTest]
        public IEnumerator LettingGoOverNothingSendsItHome()
        {
            yield return Open();
            BinOrb orb = Orb(25);

            yield return PickUp(25);
            LookAt(_rig, _rig.transform.position + new Vector3(0f, 4f, 3f));
            yield return Until(() => _slots.AimedIndex < 0, 1f, () => "Looking at the sky is still aimed at a slot.");
            yield return LetGo();

            Assert.AreEqual(DropOutcome.NotAimed, _outcomes[0]);
            Assert.AreEqual(7, _lab.Count);
            yield return Until(() => Vector3.Distance(orb.transform.position, orb.HomePosition) < 0.01f, 1.5f,
                () => "The orb let go over nothing did not go home.");
        }

        /// <summary>
        /// The console has to say what to do at every point of the loop, in the words the
        /// rules use: pick up, carry, the range the lined-up ring takes, the refusal as the
        /// rules word it, and the comparisons that took an inserted value to its slot.
        /// </summary>
        [UnityTest]
        public IEnumerator TheConsoleSaysWhatToDoAtEveryStep()
        {
            yield return Open();
            Pivot.UI.LabConsole console = Object.FindAnyObjectByType<Pivot.UI.LabConsole>();
            Assert.IsNotNull(console, "No console in the running scene.");
            Assert.GreaterOrEqual(console.SurfaceCount, 2,
                "The objective should be on the console in the room and on the desktop screen.");

            Assert.AreEqual("Pick up a number", console.Headline);
            StringAssert.Contains(PivotActions.Describe(PivotActions.Instance.Grab), console.Body,
                "The first instruction should name the grab key, read from the bindings.");
            Assert.AreEqual("7 nodes    height 2    balanced", console.Readout);

            // Carrying.
            yield return PickUp(45);
            Assert.AreEqual("Where does 45 go?", console.Headline);

            yield return LineUpWith(SlotIndex(60, ChildSide.Left));
            StringAssert.Contains("This ring takes values between 50 and 60.", console.Body);

            // Refused, in the rules' own words.
            yield return LetGo();
            Assert.AreEqual("Not there", console.Headline);
            StringAssert.StartsWith("45 can't go here — this slot only accepts values between 50 and 60.",
                console.Body);

            // Placed, with the path that led there played back a line per beat.
            yield return Seconds(0.6f);
            yield return Place(45);
            Assert.AreEqual("45 is in the tree", console.Headline);

            yield return Until(() => console.Body.Contains("45 hangs right of 40."), 4f,
                () => "The insert was never narrated to its end. The console reads:\n" + console.Body);

            string[] lines = console.Body.Split('\n');
            Assert.AreEqual(4, lines.Length, "Expected three comparisons and where it hangs:\n" + console.Body);
            Assert.AreEqual("45 < 50  → left", lines[0]);
            Assert.AreEqual("45 > 30  → right", lines[1]);
            Assert.AreEqual("45 > 40  → right", lines[2]);

            Assert.AreEqual("8 nodes    height 3    balanced", console.Readout);
        }

        /// <summary>
        /// The whole bin, by hand, one value at a time. Every value lands somewhere it is
        /// legal, the result is a valid search tree, and with these values in this order
        /// it is a perfect tree of fifteen.
        /// </summary>
        [UnityTest]
        public IEnumerator EveryValueInTheBinCanBePlacedByHand()
        {
            yield return Open();

            int[] values = { 10, 25, 35, 45, 55, 65, 75, 90 };
            for (int i = 0; i < values.Length; i++)
            {
                yield return Place(values[i]);
                yield return Seconds(0.2f);
            }

            Assert.AreEqual(15, _lab.Count);
            Assert.IsTrue(_lab.Tree.IsValidBst(), "Placing by hand produced a tree that is not a BST.");
            Assert.AreEqual(3, _lab.Tree.Height);
            Assert.IsTrue(_lab.Tree.IsBalanced);
            Assert.AreEqual(0, _bin.Waiting, "Orbs are still waiting after every value went in.");
            Assert.AreEqual(0, _refusals.Count, "A value let go on its own slot was refused: " +
                                                string.Join(" / ", _refusals));
        }
    }
}
