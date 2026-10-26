using System.Collections;
using NUnit.Framework;
using Pivot.Interaction;
using Pivot.Structures;
using Pivot.UI;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Pivot.PlayTests
{
    /// <summary>
    /// Insertion order is the only thing that decides a tree's shape. O empties the tree,
    /// the console asks for the same five values twice, sorted and then middle first, and
    /// says what each order built: a list, then a bushy tree.
    /// </summary>
    public class OrderLessonPlayTests : LabInputFixture
    {
        TreeLab _lab;
        OrbBin _bin;
        LabConsole _console;

        IEnumerator Open()
        {
            yield return LoadLab();
            _lab = Object.FindAnyObjectByType<TreeLab>();
            _bin = Object.FindAnyObjectByType<OrbBin>();
            _console = Object.FindAnyObjectByType<LabConsole>();
        }

        IEnumerator Empty()
        {
            yield return Tap(_keyboard.oKey, PivotActions.Instance.OrderLesson, "O");
            yield return Until(() => _lab.Count == 0, 1f, () => "O did not empty the tree.");
            yield return Until(() => _console.Headline == "Order matters", 1f,
                () => "The console did not start the lesson; it reads " + _console.Headline);
        }

        void Insert(params int[] values)
        {
            int id;
            for (int i = 0; i < values.Length; i++) Assert.IsTrue(_lab.TryInsert(values[i], out id));
        }

        [UnityTest]
        public IEnumerator SortedOrderBuildsAListAndMiddleFirstBuildsABushyTree()
        {
            yield return Open();
            yield return Empty();

            StringAssert.Contains("Insert 10, 25, 35, 45, 55 in that order", _console.Body);
            StringAssert.Contains("middle first: 35, 10, 25, 45, 55.", _console.Body);

            // The emptied tree hands every lesson value back to the bin.
            yield return Seconds(0.3f);
            Assert.AreEqual(8, _bin.Waiting, "With the tree empty, every orb should be waiting.");

            Insert(10, 25, 35, 45, 55);
            Assert.AreEqual(4, _lab.Tree.Height, "Sorted order should make a list of height four.");
            yield return Until(() => _console.Body.Contains("Now 5 nodes, height 4: every node has one child, so it is a list."), 12f,
                () => "The console never called the sorted tree a list. It reads:\n" + _console.Body);

            yield return Empty();
            Insert(35, 10, 25, 45, 55);
            Assert.AreEqual(2, _lab.Tree.Height, "Middle-first order should make a tree of height two.");
            yield return Until(() => _console.Body.Contains("Now 5 nodes, height 2."), 12f,
                () => "The console never reported the bushy tree. It reads:\n" + _console.Body);
        }

        [UnityTest]
        public IEnumerator UndoBringsTheTreeBackFromTheLesson()
        {
            yield return Open();
            yield return Empty();

            yield return Tap(_keyboard.zKey, PivotActions.Instance.Undo, "Z");
            yield return Until(() => _lab.Count == 7 && _lab.Tree.Root.Value == 50, 1f,
                () => "Undo did not bring the seed tree back after emptying it.");
            Assert.AreNotEqual("Order matters", _console.Headline, "The lesson stayed up after undoing out of it.");
        }
    }
}
