using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Pivot.Core;
using Pivot.Interaction;
using Pivot.Structures;
using Pivot.UI;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Pivot.PlayTests
{
    /// <summary>
    /// The in-order walk and the history keys, through the real keyboard.
    ///
    /// The walk is the payoff: whatever the tree's shape, the values come out sorted, a
    /// node at a time on screen and a value at a time on the rail. Undo, redo and reset
    /// put the tree, and the bin's orbs with it, back as they were.
    /// </summary>
    public class WalkAndHistoryPlayTests : LabInputFixture
    {
        TreeLab _lab;
        OrbBin _bin;
        LabConsole _console;
        TraversalRail _rail;

        readonly List<int> _visited = new List<int>();
        bool _finished;

        IEnumerator Open()
        {
            yield return LoadLab();
            _lab = Object.FindAnyObjectByType<TreeLab>();
            _bin = Object.FindAnyObjectByType<OrbBin>();
            _console = Object.FindAnyObjectByType<LabConsole>();
            _rail = Object.FindAnyObjectByType<TraversalRail>();
            Assert.IsNotNull(_rail, "No in-order rail in the running scene.");

            _visited.Clear();
            _lab.View.StepShown += Visit;
            _lab.View.StepsFinished += Finished;
        }

        public override void TearDown()
        {
            if (_lab != null && _lab.View != null)
            {
                _lab.View.StepShown -= Visit;
                _lab.View.StepsFinished -= Finished;
            }

            base.TearDown();
        }

        void Visit(TreeStep step)
        {
            if (step.Kind == StepKind.Visit) _visited.Add(_lab.Tree.GetById(step.NodeId).Value);
        }

        void Finished()
        {
            _finished = true;
        }

        IEnumerator Walk()
        {
            _visited.Clear();
            _finished = false;
            yield return Tap(_keyboard.tKey, PivotActions.Instance.Traverse, "T");
            yield return Until(() => _finished, 12f, () => "The walk never finished.");
        }

        BinOrb Orb(int value)
        {
            for (int i = 0; i < _bin.Orbs.Count; i++)
            {
                if (_bin.Orbs[i].Value == value) return _bin.Orbs[i];
            }

            return null;
        }

        [UnityTest]
        public IEnumerator PressingTWalksTheTreeInOrderAndItComesOutSorted()
        {
            yield return Open();
            yield return Walk();

            CollectionAssert.AreEqual(new[] { 20, 30, 40, 50, 60, 70, 80 }, _visited,
                "The walk lit the nodes in the wrong order.");
            StringAssert.StartsWith("20   30   40   50   60   70   80", _rail.Text);
            StringAssert.Contains(">sorted<", _rail.Text, "The rail did not call the walk sorted.");

            Assert.AreEqual("In order", _console.Headline);
            StringAssert.Contains("always comes out sorted", _console.Body);
        }

        /// <summary>A different shape, the same sequence: rotation never changes the in-order walk.</summary>
        [UnityTest]
        public IEnumerator ARotatedTreeStillWalksSorted()
        {
            yield return Open();
            Assert.IsTrue(_lab.TryRotate(_lab.Tree.Root.Id, false));
            Assert.AreEqual(30, _lab.Tree.Root.Value);
            yield return Seconds(1f);

            yield return Walk();
            CollectionAssert.AreEqual(new[] { 20, 30, 40, 50, 60, 70, 80 }, _visited);
        }

        [UnityTest]
        public IEnumerator UndoAndRedoReverseAnInsert()
        {
            yield return Open();
            int id;
            Assert.IsTrue(_lab.TryInsert(45, out id));
            BinOrb orb = Orb(45);
            yield return Until(() => !orb.gameObject.activeSelf, 1f, () => "45's orb did not leave the bin.");
            yield return Seconds(1.5f);

            yield return Tap(_keyboard.zKey, PivotActions.Instance.Undo, "Z");
            yield return Until(() => _lab.Tree.Find(45) == null, 1f, () => "Z did not undo the insert.");
            Assert.AreEqual(7, _lab.Count);
            yield return Until(() => orb.gameObject.activeSelf, 1f, () => "Undoing 45 did not bring its orb back.");
            Assert.AreEqual("Undid insert 45", _console.Headline);

            yield return Tap(_keyboard.yKey, PivotActions.Instance.Redo, "Y");
            yield return Until(() => _lab.Tree.Find(45) != null, 1f, () => "Y did not redo the insert.");
            Assert.AreEqual(id, _lab.Tree.Find(45).Id, "Redo should bring back the same node, by id.");
            yield return Until(() => !orb.gameObject.activeSelf, 1f, () => "Redoing 45 left its orb in the bin.");
            Assert.AreEqual("Redid insert 45", _console.Headline);
        }

        [UnityTest]
        public IEnumerator ResetPutsTheSeedTreeBack()
        {
            yield return Open();
            int id;
            _lab.TryInsert(45, out id);
            _lab.TryInsert(10, out id);
            _lab.TryRotate(_lab.Tree.Root.Id, true);
            yield return Seconds(1f);

            yield return Tap(_keyboard.rKey, PivotActions.Instance.Reset, "R");
            yield return Until(() => _lab.Count == 7 && _lab.Tree.Root.Value == 50, 1f,
                () => "R did not go back to the seed tree.");

            yield return Until(() => Orb(45).gameObject.activeSelf && Orb(10).gameObject.activeSelf, 1f,
                () => "Reset did not bring the placed orbs back to the bin.");
            Assert.AreEqual("Back to the starting tree", _console.Headline);
        }
    }
}
