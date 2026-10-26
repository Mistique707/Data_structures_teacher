using System.Collections.Generic;
using System.Text;
using Pivot.Core;
using Pivot.Interaction;
using Pivot.Structures;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Pivot.UI
{
    /// <summary>
    /// What to do next, written on the console in the room.
    ///
    /// World-space text on purpose. An overlay drawn with OnGUI or a screen canvas does
    /// not exist in a headset, so the instructions live on an object in the lab where
    /// both rigs can read them. The desktop rig also carries a copy on screen, because
    /// a monitor at standing distance cannot resolve text that size; the VR rig simply
    /// has no such surface, and nothing here asks which rig is running. Every surface
    /// shows the same words.
    ///
    /// It follows the player through one loop: pick a value up, carry it, line it up,
    /// see what happened. Refusals are shown exactly as the rules word them, because the
    /// interval they name is the lesson; nothing here paraphrases one.
    ///
    /// Text is only rebuilt when something happens, never per frame.
    /// </summary>
    public sealed class LabConsole : MonoBehaviour
    {
        [SerializeField] TreeLab _lab;
        [SerializeField] OrbBin _bin;

        [Header("Surfaces")]
        [Tooltip("Every place the objective is shown, all given the same words.")]
        [SerializeField] TMP_Text[] _headlines = new TMP_Text[0];
        [SerializeField] TMP_Text[] _bodies = new TMP_Text[0];
        [SerializeField] TMP_Text[] _readouts = new TMP_Text[0];

        [Tooltip("Seconds a result stays up before the console goes back to the next objective.")]
        [SerializeField, Range(1f, 15f)] float _resultHold = 6f;

        readonly StringBuilder _text = new StringBuilder(512);

        float _holdLeft;
        bool _narrating;
        bool _walking;
        bool _lesson;
        int _heldNode;
        bool _overBin;

        public string Headline
        {
            get { return First(_headlines); }
        }

        public string Body
        {
            get { return First(_bodies); }
        }

        public string Readout
        {
            get { return First(_readouts); }
        }

        /// <summary>How many surfaces show the objective.</summary>
        public int SurfaceCount
        {
            get { return _bodies.Length; }
        }

        static string First(TMP_Text[] surfaces)
        {
            return surfaces.Length > 0 && surfaces[0] != null ? surfaces[0].text : null;
        }

        static void Write(TMP_Text[] surfaces, string text)
        {
            for (int i = 0; i < surfaces.Length; i++)
            {
                if (surfaces[i] != null) surfaces[i].text = text;
            }
        }

        void OnEnable()
        {
            if (_lab != null)
            {
                _lab.Changed += OnTreeChanged;
                if (_lab.View != null)
                {
                    _lab.View.StepShown += OnStep;
                    _lab.View.StepsFinished += OnStepsFinished;
                }
            }

            if (_bin != null)
            {
                _bin.PickedUp += OnPickedUp;
                _bin.AimChanged += OnAimChanged;
                _bin.Dropped += OnDropped;
            }
        }

        void OnDisable()
        {
            if (_lab != null)
            {
                _lab.Changed -= OnTreeChanged;
                if (_lab.View != null)
                {
                    _lab.View.StepShown -= OnStep;
                    _lab.View.StepsFinished -= OnStepsFinished;
                }
            }

            if (_bin != null)
            {
                _bin.PickedUp -= OnPickedUp;
                _bin.AimChanged -= OnAimChanged;
                _bin.Dropped -= OnDropped;
            }
        }

        void Start()
        {
            ShowObjective();
            OnTreeChanged();
        }

        void Update()
        {
            WatchHeldNode();

            if (_holdLeft <= 0f) return;

            _holdLeft -= Time.deltaTime;
            if (_holdLeft > 0f) return;

            if (_bin == null || _bin.Carried == null) ShowObjective();
        }

        // ------------------------------------------------------------ held node

        /// <summary>
        /// A node of the tree in the hand is the pivot of a rotation, so the console says
        /// what each twist would do to this particular node before it is tried.
        /// </summary>
        void WatchHeldNode()
        {
            if (_lab == null || _lab.View == null) return;

            int held = _lab.View.HeldNodeId();
            bool overBin = held != 0 && _bin != null && _bin.TreeNodeOverBin;
            if (held == _heldNode && overBin == _overBin) return;
            _heldNode = held;
            _overBin = overBin;

            if (held != 0)
            {
                BstNode node = _lab.Tree.GetById(held);
                if (overBin && node != null)
                {
                    Set("Delete " + node.Value + "?", "Let go now and " + node.Value + " comes out of the tree.");
                    return;
                }

                ShowHolding(node);
                return;
            }

            // Let go: back to the objective, unless what just happened is still being shown.
            if (!_narrating && _holdLeft <= 0f && (_bin == null || _bin.Carried == null)) ShowObjective();
        }

        void ShowHolding(BstNode node)
        {
            if (node == null) return;

            _holdLeft = 0f;
            _narrating = false;

            string right = node.Left != null
                ? node.Left.Value + " rises into its place."
                : "no left child, so it cannot.";
            string left = node.Right != null
                ? node.Right.Value + " rises into its place."
                : "no right child, so it cannot.";

            Set("Holding " + node.Value,
                RotateKey("positive") + " rotates right: " + right + "\n" +
                RotateKey("negative") + " rotates left: " + left + "\n" +
                "Or carry it to the bin and let go to delete it.");
        }

        /// <summary>The key on one side of the Rotate Held axis, read from the bindings.</summary>
        static string RotateKey(string part)
        {
            PivotActions actions = PivotActions.Instance;
            InputAction rotate = actions != null ? actions.RotateHeld : null;
            if (rotate == null) return part;

            for (int i = 0; i < rotate.bindings.Count; i++)
            {
                if (rotate.bindings[i].isPartOfComposite && rotate.bindings[i].name == part)
                    return rotate.GetBindingDisplayString(i);
            }

            return part;
        }

        // ------------------------------------------------------------- objective

        void ShowObjective()
        {
            _holdLeft = 0f;
            _narrating = false;

            if (_lesson)
            {
                ShowOrderLesson();
                return;
            }

            PivotActions actions = PivotActions.Instance;
            string walk = actions != null ? PivotActions.Describe(actions.Traverse) : "T";

            if (_bin != null && _bin.Waiting == 0)
            {
                Set("Every value is in the tree",
                    "Each one had exactly one place it could go, and you found every one.\n" +
                    "Press " + walk + " to walk it in order.");
                return;
            }

            Set("Pick up a number",
                "Aim at an orb in the bin and hold " + GrabWords() + ".\n" +
                "Every value has exactly one place it can go in this tree.\n" +
                "Press " + walk + " to walk the tree in order.");
        }

        /// <summary>
        /// Insertion order is the only thing that decides a tree's shape. The same values in
        /// sorted order make a list; middle first, they make a bushy tree. The console asks
        /// for both and says which one the player has built.
        /// </summary>
        void ShowOrderLesson()
        {
            List<int> sorted = new List<int>(_lab.OrderLessonValues ?? new int[0]);
            sorted.Sort();

            List<int> middleFirst = new List<int>(sorted.Count);
            MiddleFirst(sorted, 0, sorted.Count - 1, middleFirst);

            PivotActions actions = PivotActions.Instance;
            string again = actions != null ? PivotActions.Describe(actions.OrderLesson) : "O";

            BinarySearchTree tree = _lab.Tree;
            string now = "";
            if (tree.Count > 0)
            {
                now = "\nNow " + tree.Count + " nodes, height " + tree.Height;
                now += tree.Count > 2 && tree.Height == tree.Count - 1
                    ? ": every node has one child, so it is a list."
                    : ".";
            }

            Set("Order matters",
                "Insert " + string.Join(", ", sorted) + " in that order, and watch the shape.\n" +
                "Then press " + again + " and insert them middle first: " + string.Join(", ", middleFirst) + "." +
                now);
        }

        /// <summary>The middle value, then the middles of each half: an order that builds a balanced tree.</summary>
        static void MiddleFirst(List<int> sorted, int low, int high, List<int> into)
        {
            if (low > high) return;
            int middle = (low + high) / 2;
            into.Add(sorted[middle]);
            MiddleFirst(sorted, low, middle - 1, into);
            MiddleFirst(sorted, middle + 1, high, into);
        }

        void OnPickedUp(BinOrb orb)
        {
            _holdLeft = 0f;
            _narrating = false;

            Set("Where does " + orb.Value + " go?", CarryHint(orb, null));
        }

        void OnAimChanged(BinOrb orb, int slot)
        {
            if (_bin == null || _bin.Slots == null) return;

            string lined = null;
            if (slot >= 0)
            {
                EmptySlot target = _bin.Slots.SlotAt(slot);
                lined = "This ring takes " + BstRules.DescribeInterval(target.Low, target.High) + ".";
            }

            Write(_bodies, CarryHint(orb, lined));
        }

        static string CarryHint(BinOrb orb, string lined)
        {
            return "Each ring takes one range of values. Only one contains " + orb.Value +
                   ": the big ring.\n" +
                   (lined ?? "Line " + orb.Value + " up with a ring and let go.");
        }

        void OnDropped(BinOrb orb, DropOutcome outcome, string reason)
        {
            switch (outcome)
            {
                case DropOutcome.Placed:
                    // The body is already filling in, beat by beat, as the comparisons
                    // that led it to its slot play back.
                    Write(_headlines, orb.Value + " is in the tree");
                    break;

                case DropOutcome.Refused:
                    Set("Not there", reason + "\n" + orb.Value + " went back to the bin.");
                    _holdLeft = _resultHold;
                    break;

                default:
                    Set("Not placed", orb.Value + " was not lined up with a ring, so it went back.");
                    _holdLeft = _resultHold;
                    break;
            }
        }

        // ------------------------------------------------------------- narration

        /// <summary>
        /// Any change the tree plays back is narrated here, a line per beat. The first beat
        /// of a playback starts the text afresh: it arrives while the change is still being
        /// made, before whoever made it has said so.
        /// </summary>
        void OnStep(TreeStep step)
        {
            // Picking the next value up before the last one finished narrating: what to do
            // with the new one matters more than the end of the old story.
            if (_bin != null && _bin.Carried != null) return;

            if (_lab.View.CurrentBeat == 0 || !_narrating)
            {
                _narrating = true;
                _walking = step.Kind == StepKind.Visit;
                _holdLeft = 0f;
                _text.Length = 0;

                // An insert names itself when the bin reports the drop; these do not.
                if (step.Kind == StepKind.Rotate) Write(_headlines, "Rotated");
                else if (step.Kind == StepKind.Remove) Write(_headlines, "Deleted");
                else if (step.Kind == StepKind.Reject) Write(_headlines, "Not possible");
                else if (step.Kind == StepKind.Visit) Write(_headlines, "In order");
            }

            // Undo, redo and reset say what they did in a word, and the keys underneath. An
            // emptied tree is the start of the order lesson, which the objective carries.
            if (step.Kind == StepKind.Reflow)
            {
                _lesson = _lab.Count == 0;
                if (_lesson)
                {
                    _narrating = false;
                    ShowObjective();
                    return;
                }

                Set(Capitalised(step.Caption), HistoryKeys());
                return;
            }

            string line = step.Caption;
            if (step.Kind == StepKind.Attach && line == null) line = DescribeAttach(step);
            if (string.IsNullOrEmpty(line)) return;

            // A walk is one line of values; everything else is a line per step.
            if (_text.Length > 0) _text.Append(step.Kind == StepKind.Visit ? "  " : "\n");
            _text.Append(line);
            Write(_bodies, _text.ToString());
        }

        void OnStepsFinished()
        {
            if (!_narrating) return;
            _narrating = false;
            _holdLeft = _resultHold;

            if (!_walking) return;
            _walking = false;
            _text.Append("\nSmallest to largest: an in-order walk of a binary search tree always comes out sorted.");
            Write(_bodies, _text.ToString());
        }

        static string Capitalised(string text)
        {
            return string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
        }

        static string HistoryKeys()
        {
            PivotActions actions = PivotActions.Instance;
            if (actions == null) return "";
            return PivotActions.Describe(actions.Undo) + " undoes, " + PivotActions.Describe(actions.Redo) +
                   " redoes, " + PivotActions.Describe(actions.Reset) + " goes back to the start.";
        }

        string DescribeAttach(TreeStep step)
        {
            if (_lab == null) return null;

            BstNode node = _lab.Tree.GetById(step.NodeId);
            if (node == null || node.Parent == null) return null;

            return node.Value + " hangs " + (node.IsLeftChild ? "left" : "right") + " of " + node.Parent.Value + ".";
        }

        // ---------------------------------------------------------------- readout

        void OnTreeChanged()
        {
            if (_lab == null || _lab.Tree == null) return;

            BinarySearchTree tree = _lab.Tree;
            Write(_readouts, tree.Count + " nodes    height " + tree.Height + "    " +
                             (tree.IsBalanced ? "balanced" : "not balanced"));
        }

        // ---------------------------------------------------------------- helpers

        void Set(string headline, string body)
        {
            Write(_headlines, headline);
            Write(_bodies, body);
        }

        static string GrabWords()
        {
            PivotActions actions = PivotActions.Instance;
            return actions != null ? PivotActions.Describe(actions.Grab) : "grab";
        }

#if UNITY_EDITOR
        public void EditorBind(TreeLab lab, OrbBin bin, TMP_Text[] headlines, TMP_Text[] bodies, TMP_Text[] readouts)
        {
            _lab = lab;
            _bin = bin;
            _headlines = headlines;
            _bodies = bodies;
            _readouts = readouts;
        }
#endif
    }
}
