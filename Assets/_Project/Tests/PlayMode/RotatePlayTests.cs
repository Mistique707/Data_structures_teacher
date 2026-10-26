using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Pivot.Core;
using Pivot.Interaction;
using Pivot.Structures;
using Pivot.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Pivot.PlayTests
{
    /// <summary>
    /// Rotation by twisting a held node, through the real mouse button and the real keys.
    ///
    /// Grab a node in the tree and it is the pivot; one twist rotates the tree at it, the
    /// child on that side rising into its place, and the in-order sequence is unchanged.
    /// A twist the node cannot make is refused and the tree is left alone.
    /// </summary>
    public class RotatePlayTests : LabInputFixture
    {
        TreeLab _lab;
        LabConsole _console;
        MouseRayInteractor _interactor;
        DesktopLocomotion _rig;

        IEnumerator Open()
        {
            yield return LoadLab();
            _lab = Object.FindAnyObjectByType<TreeLab>();
            _console = Object.FindAnyObjectByType<LabConsole>();
            _interactor = Object.FindAnyObjectByType<MouseRayInteractor>();
            _rig = Locomotion();
            Assert.IsNotNull(_lab);
            Assert.IsNotNull(_console);
        }

        IEnumerator Hold(string node)
        {
            AimAt(_rig, FindNode(node));
            yield return Seconds(0.1f);
            yield return PressAction(_mouse.leftButton, PivotActions.Instance.Grab, "grab click");
            yield return Until(() => _lab.View.HeldNodeId() != 0, 1f, () => "Pressing on " + node + " did not pick it up.");
        }

        IEnumerator LetGo()
        {
            yield return ReleaseAction(_mouse.leftButton, PivotActions.Instance.Grab, "grab click");
            yield return Until(() => _lab.View.HeldNodeId() == 0, 1f, () => "Letting go did not drop the node.");
        }

        /// <summary>One twist: press and release a key on the Rotate Held axis.</summary>
        IEnumerator Twist(KeyControl key, string name)
        {
            InputAction rotate = PivotActions.Instance.RotateHeld;
            yield return Edge(key, true, () => Mathf.Abs(rotate.ReadValue<float>()) > 0.5f, "The " + name + " press");
            yield return Edge(key, false, () => Mathf.Abs(rotate.ReadValue<float>()) < 0.5f, "The " + name + " release");
        }

        List<int> InOrder()
        {
            List<int> ids = new List<int>();
            _lab.Tree.Traverse(TraversalKind.InOrder, ids);
            List<int> values = new List<int>();
            for (int i = 0; i < ids.Count; i++) values.Add(_lab.Tree.GetById(ids[i]).Value);
            return values;
        }

        [UnityTest]
        public IEnumerator HoldingATreeNodeSaysWhatEachTwistWouldDo()
        {
            yield return Open();
            yield return Hold("Node 50");

            Assert.AreEqual("Holding 50", _console.Headline);
            StringAssert.Contains("E rotates right: 30 rises into its place.", _console.Body);
            StringAssert.Contains("Q rotates left: 70 rises into its place.", _console.Body);

            yield return LetGo();
        }

        [UnityTest]
        public IEnumerator TwistingAHeldNodeRotatesTheTreeAtIt()
        {
            yield return Open();
            List<int> before = InOrder();

            yield return Hold("Node 50");
            yield return Twist(_keyboard.eKey, "E");

            yield return Until(() => _lab.Tree.Root.Value == 30, 1f,
                () => "E on a held 50 did not rotate right; the root is " + _lab.Tree.Root.Value + ".");

            BstNode fifty = _lab.Tree.Find(50);
            Assert.AreEqual(30, fifty.Parent.Value, "50 should now hang under 30.");
            Assert.AreEqual(40, fifty.Left.Value, "30's right child, 40, should have moved across to 50's left.");
            Assert.IsTrue(_lab.Tree.IsValidBst(), "A rotation broke the search order.");
            CollectionAssert.AreEqual(before, InOrder(), "A rotation must not change the in-order sequence.");
            Assert.AreEqual(7, _lab.Count);

            Assert.AreEqual("Rotated", _console.Headline);
            yield return Until(() => _console.Body.Contains("30 rotates up over 50"), 2f,
                () => "The rotation was not narrated. The console reads:\n" + _console.Body);

            // Let go, and the pivot springs to where the new shape puts it. The console keeps
            // showing what the rotation did rather than snapping back to the objective.
            yield return LetGo();
            Assert.AreEqual("Rotated", _console.Headline, "Letting go wiped the rotation off the console.");
            NodeView view;
            _lab.View.TryGetNode(fifty.Id, out view);
            yield return Until(() => Vector3.Distance(view.transform.localPosition, view.BasePosition) < 0.01f, 2f,
                () => "50 did not settle into its place in the rotated tree.");
        }

        [UnityTest]
        public IEnumerator HoldingTheKeyRotatesOnlyOnce()
        {
            yield return Open();
            yield return Hold("Node 50");

            InputAction rotate = PivotActions.Instance.RotateHeld;
            yield return Edge(_keyboard.eKey, true, () => rotate.ReadValue<float>() > 0.5f, "The E press");
            yield return Seconds(0.6f);

            Assert.AreEqual(30, _lab.Tree.Root.Value, "One press should rotate exactly once.");
            Assert.AreEqual(50, _lab.Tree.Root.Right.Value, "A held key rotated again.");

            yield return Edge(_keyboard.eKey, false, () => rotate.ReadValue<float>() < 0.5f, "The E release");
            yield return LetGo();
        }

        [UnityTest]
        public IEnumerator ATwistTheNodeCannotMakeIsRefused()
        {
            yield return Open();
            yield return Hold("Node 20");
            StringAssert.Contains("no right child, so it cannot.", _console.Body);

            yield return Twist(_keyboard.qKey, "Q");
            yield return Until(() => _console.Headline == "Not possible", 1f,
                () => "Q on a leaf was not refused. The console reads: " + _console.Headline);

            StringAssert.Contains("Needs a right child to rotate left", _console.Body);
            Assert.AreEqual(50, _lab.Tree.Root.Value, "A refused rotation changed the tree.");
            Assert.AreEqual(20, _lab.Tree.Find(30).Left.Value);

            yield return LetGo();
        }
    }
}
