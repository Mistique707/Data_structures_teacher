using System.Collections.Generic;
using NUnit.Framework;
using Pivot.Core;

namespace Pivot.Tests
{
    /// <summary>
    /// Validating a value into a slot, which is what inserting from the bin needs, and
    /// which has to agree word for word with what a dragged node would be told.
    ///
    /// The refusal sentences are the teaching. If a value dropped from the bin is refused
    /// in different words from the same value dragged out of the tree, the learner is
    /// being taught that they are different rules, and they are not.
    /// </summary>
    public class SlotValidationTests
    {
        static BinarySearchTree Tree(params int[] values)
        {
            BinarySearchTree tree = new BinarySearchTree();
            tree.BuildFrom(values);
            return tree;
        }

        [Test]
        public void ALegalSlotAcceptsTheValue()
        {
            BinarySearchTree tree = Tree(50, 30, 70);
            int thirty = tree.Find(30).Id;

            // 30's right slot inherits (30, 50).
            Assert.IsTrue(BstRules.CheckValueIntoSlot(tree, 40, thirty, ChildSide.Right).Ok);
        }

        [Test]
        public void ARefusalNamesTheIntervalTheSlotAccepts()
        {
            BinarySearchTree tree = Tree(50, 30, 70);
            int thirty = tree.Find(30).Id;

            ValidationResult result = BstRules.CheckValueIntoSlot(tree, 60, thirty, ChildSide.Right);

            Assert.IsFalse(result.Ok);
            Assert.AreEqual("60 can't go here — this slot only accepts values between 30 and 50.",
                result.Reason);
        }

        [Test]
        public void AnOpenEndedSlotIsDescribedAsOpenEnded()
        {
            BinarySearchTree tree = Tree(50, 30, 70);
            int twenty = tree.Insert(20) ? tree.Find(20).Id : 0;

            // 20's left slot has no lower bound at all.
            ValidationResult result = BstRules.CheckValueIntoSlot(tree, 25, twenty, ChildSide.Left);

            Assert.IsFalse(result.Ok);
            Assert.AreEqual("25 can't go here — this slot only accepts values below 20.",
                result.Reason);
        }

        [Test]
        public void AnOccupiedSlotSaysWhatIsAlreadyThere()
        {
            BinarySearchTree tree = Tree(50, 30, 70);
            int fifty = tree.Find(50).Id;

            ValidationResult result = BstRules.CheckValueIntoSlot(tree, 40, fifty, ChildSide.Left);

            Assert.IsFalse(result.Ok);
            Assert.AreEqual("The left slot under 50 already holds 30.", result.Reason);
        }

        /// <summary>
        /// The one that stops the two paths drifting. A value checked into a slot and a
        /// single node dragged into the same slot must be refused identically.
        /// </summary>
        [Test]
        public void TheValueCheckAndTheDropRulesRefuseInTheSameWords()
        {
            BinarySearchTree tree = Tree(50, 30, 70, 60);
            int thirty = tree.Find(30).Id;
            int sixty = tree.Find(60).Id;

            ValidationResult byValue =
                BstRules.CheckValueIntoSlot(tree, 60, thirty, ChildSide.Right);

            ValidationResult byDrop = BstRules.CheckAll(
                BstRules.Default, tree, new DropAttempt(sixty, thirty, ChildSide.Right));

            Assert.IsFalse(byValue.Ok);
            Assert.IsFalse(byDrop.Ok);
            Assert.AreEqual(byDrop.Reason, byValue.Reason,
                "Dropping 60 from the bin and dragging the node holding 60 into the same " +
                "slot are refused in different words. The sentence is the lesson, so it " +
                "has to be written once.");
        }

        // -------------------------------------------------- where a value belongs

        [Test]
        public void EveryValueHasExactlyOneLegalSlot()
        {
            BinarySearchTree tree = Tree(50, 30, 70, 20, 40, 60, 80);

            // Walk every empty slot in the tree and count how many accept 45.
            List<int> ids = new List<int>();
            tree.CollectIds(ids);

            int accepting = 0;
            for (int i = 0; i < ids.Count; i++)
            {
                if (tree.ChildOf(ids[i], ChildSide.Left) == 0 &&
                    BstRules.CheckValueIntoSlot(tree, 45, ids[i], ChildSide.Left).Ok)
                {
                    accepting++;
                }

                if (tree.ChildOf(ids[i], ChildSide.Right) == 0 &&
                    BstRules.CheckValueIntoSlot(tree, 45, ids[i], ChildSide.Right).Ok)
                {
                    accepting++;
                }
            }

            Assert.AreEqual(1, accepting,
                "The empty slots of a valid tree partition the number line, so exactly " +
                "one of them accepts 45. " + accepting + " did, which would mean a " +
                "placement is a choice rather than a consequence.");
        }
    }
}
