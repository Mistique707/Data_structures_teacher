using System;
using System.Collections.Generic;
using Pivot.Core;
using Pivot.Core.Commands;
using Pivot.Utils;
using UnityEngine;

namespace Pivot.Structures
{
    /// <summary>One empty place in the tree where a value could hang, and what it accepts.</summary>
    public readonly struct EmptySlot
    {
        /// <summary>The node the slot hangs under, or 0 for the root slot of an empty tree.</summary>
        public readonly int ParentId;
        public readonly ChildSide Side;

        /// <summary>Where the slot sits, in the same space as the tree's node positions.</summary>
        public readonly Vector3 LocalPosition;

        /// <summary>The open interval the slot accepts. int.MinValue / int.MaxValue mean unbounded.</summary>
        public readonly int Low;
        public readonly int High;

        public EmptySlot(int parentId, ChildSide side, Vector3 localPosition, int low, int high)
        {
            ParentId = parentId;
            Side = side;
            LocalPosition = localPosition;
            Low = low;
            High = high;
        }

        public bool Accepts(int value)
        {
            return value > Low && value < High;
        }

        public bool Is(int parentId, ChildSide side)
        {
            return ParentId == parentId && (parentId == 0 || Side == side);
        }
    }

    /// <summary>
    /// The live tree. Owns the model, lays it out, and hands the result to the view, so
    /// what stands in the scene is always the model's current shape.
    ///
    /// The scene is authored with the seed tree already standing, and BuildFrom assigns
    /// ids in insertion order, so the first reconcile matches every authored sphere by id
    /// and adopts it where it stands. Nothing is respawned and nothing moves.
    ///
    /// Every change goes through a <see cref="CommandHistory"/>, so undo is a restore of a
    /// snapshot that keeps node ids and the view animates backwards rather than rebuilding.
    /// </summary>
    [RequireComponent(typeof(TreeView))]
    public sealed class TreeLab : MonoBehaviour
    {
        [SerializeField] StartupConfig _config;
        [SerializeField] TreeView _view;

        [Tooltip("Levels below the root that fit above the bench, counting the level of empty " +
                 "slots under the deepest node. A deeper tree is lifted a level for each level " +
                 "beyond this, so neither a node nor a slot ever sinks into the bench.")]
        [SerializeField] int _levelsAboveBench = 3;

        [Tooltip("How far either side of a childless node its two empty slots sit, as a " +
                 "fraction of the sibling spacing. Small, because the neighbouring leaf's " +
                 "slots are just as close on the other side.")]
        [SerializeField, Range(0.1f, 0.5f)] float _leafSlotSpread = 0.25f;

        BstModule _module;
        CommandHistory _history;

        readonly Dictionary<int, LayoutPoint> _layout = new Dictionary<int, LayoutPoint>(64);
        readonly List<TreeStep> _steps = new List<TreeStep>(32);
        readonly List<int> _ids = new List<int>(64);

        /// <summary>Raised after every change, once the view has been told the new shape.</summary>
        public event Action Changed;

        public BinarySearchTree Tree
        {
            get { return _module.Tree; }
        }

        public TreeView View
        {
            get { return _view; }
        }

        public CommandHistory History
        {
            get { return _history; }
        }

        public int Count
        {
            get { return _module.Tree.Count; }
        }

        /// <summary>The narration of the most recent change, as the model emitted it.</summary>
        public IReadOnlyList<TreeStep> LastSteps
        {
            get { return _steps; }
        }

        void Awake()
        {
            if (_view == null) _view = GetComponent<TreeView>();

            _module = new BstModule(_config != null ? _config.SeedValues : null);
            _module.View = _view;
            _history = new CommandHistory();
        }

        /// <summary>
        /// Start rather than Awake: TreeView adopts the authored spheres in its own Awake,
        /// and the first reconcile has to find them already registered.
        /// </summary>
        void Start()
        {
            Reflow();
        }

        // ------------------------------------------------------------- queries

        /// <summary>
        /// The one empty slot this value belongs in, found by the same descent an insert
        /// makes. False only for a value already in the tree, which has no home to go to.
        /// </summary>
        public bool TryFindSlot(int value, out int parentId, out ChildSide side)
        {
            parentId = 0;
            side = ChildSide.Left;

            BstNode cur = Tree.Root;
            while (cur != null)
            {
                if (value == cur.Value) return false;

                side = value < cur.Value ? ChildSide.Left : ChildSide.Right;
                BstNode next = cur.Child(side);
                if (next == null)
                {
                    parentId = cur.Id;
                    return true;
                }

                cur = next;
            }

            return true;
        }

        /// <summary>Whether a bare value may go into this slot, with the refusal in the words the rules use.</summary>
        public ValidationResult ValidateInto(int value, int parentId, ChildSide side)
        {
            return BstRules.CheckValueIntoSlot(Tree, value, parentId, side);
        }

        /// <summary>
        /// Every empty slot in the tree, positioned where a child put there would stand.
        ///
        /// A node with one child gets its other slot where the layout's phantom sibling
        /// is, which is the mirror of the real child; a leaf gets two slots tucked in
        /// close, because its neighbour's slots are as close on the other side.
        /// </summary>
        public void CollectSlots(List<EmptySlot> into)
        {
            into.Clear();

            if (Tree.Root == null)
            {
                into.Add(new EmptySlot(0, ChildSide.Left, _view.WorldPosition(new LayoutPoint(0f, Lift())),
                    int.MinValue, int.MaxValue));
                return;
            }

            float levelSpacing = _module.TreeLayout.LevelSpacing;
            float spread = _module.TreeLayout.SiblingSpacing * _leafSlotSpread;

            Tree.CollectIds(_ids);
            for (int i = 0; i < _ids.Count; i++)
            {
                BstNode node = Tree.GetById(_ids[i]);
                LayoutPoint at;
                if (node == null || !_layout.TryGetValue(node.Id, out at)) continue;

                for (int s = 0; s < 2; s++)
                {
                    ChildSide side = s == 0 ? ChildSide.Left : ChildSide.Right;
                    if (node.Child(side) != null) continue;

                    BstNode sibling = node.Child(side == ChildSide.Left ? ChildSide.Right : ChildSide.Left);
                    LayoutPoint siblingAt;

                    float x = sibling != null && _layout.TryGetValue(sibling.Id, out siblingAt)
                        ? at.X * 2f - siblingAt.X
                        : at.X + (side == ChildSide.Left ? -spread : spread);

                    int low, high;
                    BstRules.SlotBounds(Tree, node.Id, side, 0, out low, out high);

                    into.Add(new EmptySlot(node.Id, side,
                        _view.WorldPosition(new LayoutPoint(x, at.Y + levelSpacing)), low, high));
                }
            }
        }

        // ------------------------------------------------------------- changes

        /// <summary>
        /// Inserts a value. On success the tree reflows and the comparisons that led the
        /// value to its slot are played back one beat at a time.
        /// </summary>
        public bool TryInsert(int value, out int nodeId)
        {
            InsertCommand insert = new InsertCommand(Tree, value);
            nodeId = 0;

            if (!Run(insert)) return false;

            nodeId = insert.NewNodeId;
            return true;
        }

        public bool TryRotate(int nodeId, bool left)
        {
            return Run(new RotateCommand(Tree, nodeId, left));
        }

        public bool TryDelete(int nodeId)
        {
            return Run(new DeleteCommand(Tree, nodeId));
        }

        public bool Undo()
        {
            string name = _history.NextUndoName;
            if (!_history.Undo()) return false;
            Announce("Undid " + Lower(name));
            return true;
        }

        public bool Redo()
        {
            string name = _history.NextRedoName;
            if (!_history.Redo()) return false;
            Announce("Redid " + Lower(name));
            return true;
        }

        /// <summary>
        /// Walks the tree in order and plays the walk back a node per beat. On a binary
        /// search tree the values come out sorted, whatever shape it is in; that is the
        /// payoff the whole lab builds towards.
        /// </summary>
        public void PlayInOrder()
        {
            _steps.Clear();
            Tree.Traverse(TraversalKind.InOrder, _ids);
            for (int i = 0; i < _ids.Count; i++)
            {
                BstNode node = Tree.GetById(_ids[i]);
                _steps.Add(new TreeStep(StepKind.Visit, node.Id, node.Value.ToString()));
            }

            _view.PlaySteps(_steps);
        }

        /// <summary>Reflows after a change that has no narration of its own, and says what it was.</summary>
        void Announce(string caption)
        {
            _steps.Clear();
            _steps.Add(new TreeStep(StepKind.Reflow, 0, caption));
            Reflow();
            _view.PlaySteps(_steps);
        }

        static string Lower(string name)
        {
            return string.IsNullOrEmpty(name) ? name : char.ToLowerInvariant(name[0]) + name.Substring(1);
        }

        public void ResetToSeed()
        {
            Run(new ResetCommand(Tree, _module.Seed));
        }

        /// <summary>Empties the tree for the order lesson. Undo brings the old tree back.</summary>
        public void StartEmpty()
        {
            Run(new ClearCommand(Tree));
        }

        /// <summary>The values the order lesson asks for, in the order that makes a list.</summary>
        public IReadOnlyList<int> OrderLessonValues
        {
            get { return _config != null ? _config.OrderLessonValues : null; }
        }

        bool Run(ICommand command)
        {
            _steps.Clear();
            if (!_history.Run(command, _steps))
            {
                // Nothing changed, but the model said why; play the refusal so it is seen.
                _view.PlaySteps(_steps);
                return false;
            }

            Reflow();
            _view.PlaySteps(_steps);
            return true;
        }

        /// <summary>Lays the model out again and brings the view in line with it.</summary>
        public void Reflow()
        {
            _module.Layout.Compute(Tree, _layout);
            LiftClearOfTheBench();

            _view.Reconcile(Tree, _layout);

            Action handler = Changed;
            if (handler != null) handler();
        }

        /// <summary>
        /// The layout grows downward from the root, and the authored root sits high enough
        /// for the seed tree and the empty slots under its leaves. A deeper tree is raised
        /// instead, so its slot level always hangs where the seed tree's slots do.
        /// </summary>
        void LiftClearOfTheBench()
        {
            float lift = Lift();
            if (lift == 0f) return;

            Tree.CollectIds(_ids);
            for (int i = 0; i < _ids.Count; i++)
            {
                LayoutPoint p;
                if (!_layout.TryGetValue(_ids[i], out p)) continue;
                _layout[_ids[i]] = new LayoutPoint(p.X, p.Y + lift);
            }
        }

        /// <summary>Layout units to add to every Y. Negative raises, because layout Y grows downward.</summary>
        float Lift()
        {
            int extra = Tree.Height + 1 - _levelsAboveBench;
            return extra > 0 ? -extra * _module.TreeLayout.LevelSpacing : 0f;
        }

#if UNITY_EDITOR
        public void EditorBind(StartupConfig config, TreeView view)
        {
            _config = config;
            _view = view;
        }
#endif
    }
}
