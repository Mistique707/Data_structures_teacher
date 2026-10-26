using System.Collections;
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
    /// Deleting by carrying a node of the tree to the bin and letting go, through the real
    /// mouse button. The three cases of a BST delete have to be told apart by what is seen
    /// and said: a leaf just goes, a node with one child is replaced by that child, and a
    /// node with two children is replaced by its in-order successor, which travels up into
    /// the gap.
    /// </summary>
    public class DeletePlayTests : LabInputFixture
    {
        TreeLab _lab;
        OrbBin _bin;
        LabConsole _console;
        DesktopLocomotion _rig;

        IEnumerator Open()
        {
            yield return LoadLab();
            _lab = Object.FindAnyObjectByType<TreeLab>();
            _bin = Object.FindAnyObjectByType<OrbBin>();
            _console = Object.FindAnyObjectByType<LabConsole>();
            _rig = Locomotion();
        }

        /// <summary>Steps back from the tree and turns until the held node is lined up with the bin.</summary>
        IEnumerator CarryToTheBin()
        {
            _rig.transform.position = new Vector3(0f, _rig.transform.position.y, -1.4f);
            LookAt(_rig, _bin.transform.position + Vector3.up * 0.3f);
            yield return Until(() => _bin.TreeNodeOverBin, 1f, () => "The held node never lined up with the bin.");
        }

        IEnumerator DeleteByHand(string node)
        {
            int before = _lab.Count;
            yield return HoldTreeNode(_lab.View, node);
            yield return CarryToTheBin();
            yield return LetGoOfTreeNode(_lab.View);

            // The bin acts on the release at the end of that frame, after this has seen it.
            yield return Until(() => _lab.Count < before, 1f,
                () => "Letting go of " + node + " over the bin did not delete it.");
        }

        IEnumerator NarrationEndsWith(string line)
        {
            yield return Until(() => _console.Body.Contains(line), 2f,
                () => "Expected the console to say '" + line + "'. It reads:\n" + _console.Body);
        }

        [UnityTest]
        public IEnumerator CarryingANodeToTheBinOffersToDeleteIt()
        {
            yield return Open();
            yield return HoldTreeNode(_lab.View, "Node 20");
            StringAssert.Contains("carry it to the bin", _console.Body.ToLowerInvariant());

            yield return CarryToTheBin();
            Assert.AreEqual("Delete 20?", _console.Headline);

            // Turned away again, it is just being held, and letting go deletes nothing.
            LookAt(_rig, new Vector3(0f, 2.2f, 0f));
            yield return Until(() => !_bin.TreeNodeOverBin, 1f, () => "Still lined up with the bin.");
            Assert.AreEqual("Holding 20", _console.Headline);

            yield return LetGoOfTreeNode(_lab.View);
            yield return Seconds(0.3f);
            Assert.AreEqual(7, _lab.Count, "Letting go away from the bin deleted something.");
        }

        [UnityTest]
        public IEnumerator ALeafLetGoOverTheBinJustGoes()
        {
            yield return Open();
            yield return DeleteByHand("Node 20");

            Assert.AreEqual(6, _lab.Count);
            Assert.IsNull(_lab.Tree.Find(20), "20 is still in the tree.");
            Assert.IsNull(_lab.Tree.Find(30).Left, "30 should have lost its left child.");
            Assert.IsTrue(_lab.Tree.IsValidBst());

            Assert.AreEqual("Deleted", _console.Headline);
            yield return NarrationEndsWith("20 is a leaf — just pop it");
        }

        [UnityTest]
        public IEnumerator ANodeWithOneChildIsReplacedByThatChild()
        {
            yield return Open();
            int ten;
            Assert.IsTrue(_lab.TryInsert(10, out ten));
            yield return Seconds(0.6f);

            yield return DeleteByHand("Node 20");

            Assert.AreEqual(30, _lab.Tree.Find(10).Parent.Value, "10 should have moved up under 30.");
            Assert.IsTrue(_lab.Tree.IsValidBst());
            yield return NarrationEndsWith("20 has one child — 10 takes its place");
        }

        [UnityTest]
        public IEnumerator ANodeWithTwoChildrenIsReplacedByItsSuccessor()
        {
            yield return Open();
            BstNode sixty = _lab.Tree.Find(60);
            NodeView sixtyView;
            _lab.View.TryGetNode(sixty.Id, out sixtyView);

            yield return DeleteByHand("Node 50");

            Assert.AreEqual(60, _lab.Tree.Root.Value, "50's in-order successor, 60, should be the new root.");
            Assert.AreEqual(sixty.Id, _lab.Tree.Root.Id, "The successor should move up as itself, not as a copy.");
            Assert.IsTrue(_lab.Tree.IsValidBst());
            yield return NarrationEndsWith("50 has two children — successor 60 moves in");

            // And it is seen to travel there: the same view, now standing where the root goes.
            NodeView rootView;
            _lab.View.TryGetNode(sixty.Id, out rootView);
            Assert.AreSame(sixtyView, rootView, "60 is drawn by a different object after the delete.");
            yield return Until(() => Vector3.Distance(rootView.transform.localPosition, rootView.BasePosition) < 0.01f, 2f,
                () => "60 never arrived at the root's place.");
        }

        [UnityTest]
        public IEnumerator DeletingABinValueSendsItsOrbBackToTheBin()
        {
            yield return Open();
            int id;
            Assert.IsTrue(_lab.TryInsert(45, out id));

            BinOrb orb = null;
            for (int i = 0; i < _bin.Orbs.Count; i++)
            {
                if (_bin.Orbs[i].Value == 45) orb = _bin.Orbs[i];
            }

            yield return Until(() => !orb.gameObject.activeSelf, 1f, () => "45 went into the tree but its orb stayed.");

            NodeView view;
            _lab.View.TryGetNode(id, out view);
            yield return Seconds(0.8f);
            yield return DeleteByHand(view.name);

            Assert.IsNull(_lab.Tree.Find(45));
            yield return Until(() => orb.gameObject.activeSelf, 1f, () => "45 left the tree but its orb never came back.");
            Assert.That(Vector3.Distance(orb.transform.position, orb.HomePosition), Is.LessThan(0.01f));
        }
    }
}
