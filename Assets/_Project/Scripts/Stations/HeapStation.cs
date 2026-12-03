using System.Collections.Generic;
using Pivot.Core;
using Pivot.Structures;
using UnityEngine;

namespace Pivot.Stations
{
    /// <summary>
    /// The min-heap, drawn twice: as the complete binary tree it is, and underneath as the
    /// array it is stored in, the same slot numbers on both. The tree's shape never changes
    /// — slot i's children are always slots 2i + 1 and 2i + 2 — so the edges belong to the
    /// slots and stay put, and what moves is values, swapping up and down between slots.
    /// The array row changes in step, which is the point: there is no tree, only an array
    /// read as one.
    /// </summary>
    public sealed class HeapStation : Station
    {
        [Header("Heap")]
        [Tooltip("One per array slot, slot 0 first, authored in the scene as a row.")]
        [SerializeField] CellView[] _cells = new CellView[0];

        [Tooltip("Where each slot sits in the tree drawing, slot 0 at the top, authored in the scene.")]
        [SerializeField] Transform[] _slots = new Transform[0];

        [SerializeField] Color _edgeColour = new Color(0.55f, 0.60f, 0.72f);
        [SerializeField] int[] _start = { 12, 3, 20, 8, 5, 30 };

        static readonly int[] InsertValues = { 4, 17, 1, 26, 9, 40, 2, 33, 14, 7 };
        static readonly int[] BuildValues = { 35, 12, 50, 5, 20, 41, 8, 30, 3 };

        HeapModel _model;
        ArrowView[] _edges;
        readonly Dictionary<int, int> _slotOf = new Dictionary<int, int>(16);
        readonly Dictionary<int, int> _valueOf = new Dictionary<int, int>(16);
        int _nextInsert;
        bool _building;

        public HeapModel Model
        {
            get { return _model; }
        }

        /// <summary>The edge drawn into a slot from its parent, or null if none is drawn.</summary>
        public ArrowView EdgeInto(int slot)
        {
            return slot > 0 && slot < _edges.Length ? _edges[slot] : null;
        }

        public CellView Cell(int slot)
        {
            return _cells[slot];
        }

        protected override void Awake()
        {
            base.Awake();
            _model = new HeapModel(Mathf.Min(_cells.Length, _slots.Length));
            _model.BuildFrom(_start);
            _edges = new ArrowView[_slots.Length];

            Color empty = _theme != null ? _theme.EmptySlot : Color.grey;
            for (int i = 0; i < _cells.Length; i++) _cells[i].Show(i, _cells[i].transform.localPosition, empty);
        }

        /// <summary>Where a slot is drawn in the tree, in the stage's space.</summary>
        public Vector3 Tree(int slot)
        {
            return _slots[slot].localPosition;
        }

        // ------------------------------------------------------------- buttons

        public void Insert()
        {
            int value = InsertValues[_nextInsert++ % InsertValues.Length];
            Run("insert(" + value + ")", () => _model.Insert(value, Steps));
        }

        public void ExtractMin()
        {
            Run("extractMin()", () =>
            {
                int value;
                _model.ExtractMin(Steps, out value);
            });
        }

        public void Peek()
        {
            Run("peek()", () =>
            {
                int value;
                _model.Peek(Steps, out value);
            });
        }

        public void Size()
        {
            Run("size()", () => _model.Size(Steps));
        }

        public void IsEmpty()
        {
            Run("isEmpty()", () => _model.IsEmpty(Steps));
        }

        public void Clear()
        {
            Run("clear()", () =>
            {
                _building = true;
                _model.Clear(Steps);
            });
        }

        public void ResetHeap()
        {
            Run("Start again", () =>
            {
                _model.BuildFrom(_start);
                Steps.Add(OpStep.Note("Back to the starting heap."));
                Steps.Add(OpStep.Settle());
            });
        }

        public void BuildHeap()
        {
            Run("Build a heap from " + BuildValues.Length + " values", () =>
            {
                _building = true;
                _model.Heapify(BuildValues, Steps);
            });
        }

        /// <summary>The show: build a heap the fast way, then take the smallest out three times.</summary>
        public void DemoBuildAndExtract()
        {
            Sequence(() =>
            {
                BuildHeap();
                for (int i = 0; i < 3; i++) ExtractMin();
            });
        }

        // ------------------------------------------------------------- by hand

        protected override void Starting()
        {
            _building = false;
        }

        protected override bool AsTask(OpStep step, out HandTask task)
        {
            task = default(HandTask);
            switch (step.Kind)
            {
                case OpKind.Create:
                    if (_building) return false;
                    task = HandTask.Move(step.A, step.B,
                        "Drag " + Key(step.Value) + " from the tray into the " + Key("next empty slot") + ".",
                        "A heap fills its array from left to right, so the tree never has gaps. Use the tree or the array.");
                    return true;

                case OpKind.Swap:
                {
                    int a, b;
                    if (!_slotOf.TryGetValue(step.A, out a) || !_slotOf.TryGetValue(step.B, out b)) return false;
                    int va = _valueOf[step.A];
                    int vb = _valueOf[step.B];

                    // The item being sifted is A: below its partner when it rises, above it when it sinks.
                    bool rising = a > b;
                    task = HandTask.Swap(step.A, b, step.B, a,
                        rising
                            ? "Swap " + Key(va) + " with its parent " + Key(vb) + ": drag one onto the other."
                            : "Swap " + Key(va) + " with its smaller child " + Key(vb) + ": drag one onto the other.",
                        rising
                            ? va + " is smaller than " + vb + ". In a min-heap a parent is never bigger than its children, so it rises."
                            : va + " is bigger than " + vb + ". It sinks until both of its children are bigger than it.");
                    return true;
                }

                case OpKind.Remove:
                    if (_building) return false;
                    task = HandTask.Move(step.A, OutTarget,
                        "Drag the " + Key("smallest") + " item, " + Key(_valueOf[step.A]) + " at the top, into the " + Key("bin") + ".",
                        "In a min-heap the smallest item is always the root, so that is where extractMin takes from.");
                    return true;

                case OpKind.Place:
                    task = HandTask.Move(step.A, step.B,
                        "Drag the " + Key("last") + " item, " + Key(_valueOf[step.A]) + ", up into the " + Key("empty root") + ".",
                        "Filling the hole with the last item keeps the tree complete. Then it sinks to where it belongs.");
                    return true;
            }

            return false;
        }

        protected override int Target(Vector3 local)
        {
            for (int slot = 0; slot < _slots.Length; slot++)
            {
                Vector3 at = Tree(slot);
                float dx = at.x - local.x;
                float dy = at.y - local.y;
                if (dx * dx + dy * dy < 0.18f * 0.18f) return slot;
            }

            for (int slot = 0; slot < _cells.Length; slot++)
            {
                Vector3 at = _cells[slot].transform.localPosition;
                if (Mathf.Abs(at.x - local.x) < 0.1f && Mathf.Abs(at.y - local.y) < 0.16f) return slot;
            }

            return NoTarget;
        }

        // ---------------------------------------------------------------- view

        protected override void Build()
        {
            for (int slot = 0; slot < _model.Count; slot++) Show(_model.IdAt(slot), _model.ValueAt(slot), slot, Tree(slot));
        }

        void Show(int id, int value, int slot, Vector3 at)
        {
            Spawn(id, value, at);
            _slotOf[id] = slot;
            _valueOf[id] = value;
            _cells[slot].SetValue(value.ToString());
        }

        protected override void Apply(OpStep step)
        {
            switch (step.Kind)
            {
                case OpKind.Create:
                    // Rises out of its array slot into the same slot of the tree.
                    Show(step.A, step.Value, step.B, _cells[step.B].transform.localPosition);
                    MoveTo(step.A, Tree(step.B), false);
                    break;

                case OpKind.Swap:
                {
                    int a, b;
                    if (!_slotOf.TryGetValue(step.A, out a) || !_slotOf.TryGetValue(step.B, out b)) break;
                    _slotOf[step.A] = b;
                    _slotOf[step.B] = a;
                    MoveTo(step.A, Tree(b), false);
                    MoveTo(step.B, Tree(a), false);
                    _cells[a].SetValue(_valueOf[step.B].ToString());
                    _cells[b].SetValue(_valueOf[step.A].ToString());
                    break;
                }

                case OpKind.Remove:
                {
                    int slot;
                    if (_slotOf.TryGetValue(step.A, out slot))
                    {
                        _cells[slot].SetValue(string.Empty);
                        _slotOf.Remove(step.A);
                    }

                    _valueOf.Remove(step.A);
                    Despawn(step.A, Vector3.up * 0.5f);
                    break;
                }

                case OpKind.Place:
                {
                    int from;
                    if (_slotOf.TryGetValue(step.A, out from)) _cells[from].SetValue(string.Empty);
                    _slotOf[step.A] = step.B;
                    _cells[step.B].SetValue(_valueOf[step.A].ToString());
                    MoveTo(step.A, Tree(step.B), false);
                    break;
                }
            }

            Edges(_slotOf.Count);
        }

        /// <summary>An edge into every occupied slot but the root, from its parent's slot.</summary>
        void Edges(int count)
        {
            float gap = ElementRadius * 1.1f;
            for (int slot = 1; slot < _edges.Length; slot++)
            {
                bool wanted = slot < count;
                if (wanted && _edges[slot] == null)
                {
                    _edges[slot] = RentArrow(_slots[HeapModel.Parent(slot)], _slots[slot], Vector3.zero, gap, gap,
                        _edgeColour);
                }
                else if (!wanted && _edges[slot] != null)
                {
                    ReturnArrow(_edges[slot]);
                    _edges[slot] = null;
                }
            }
        }

        protected override void Settle(bool instant)
        {
            _slotOf.Clear();
            for (int slot = 0; slot < _model.Count; slot++)
            {
                int id = _model.IdAt(slot);
                int value = _model.ValueAt(slot);
                if (!Elements.ContainsKey(id)) Spawn(id, value, Tree(slot));
                MoveTo(id, Tree(slot), instant);
                _slotOf[id] = slot;
                _valueOf[id] = value;
                _cells[slot].SetValue(value.ToString());
            }

            for (int slot = _model.Count; slot < _cells.Length; slot++) _cells[slot].SetValue(string.Empty);

            foreach (int id in new List<int>(Elements.Keys))
            {
                if (_slotOf.ContainsKey(id)) continue;
                _valueOf.Remove(id);
                Despawn(id, Vector3.up * 0.5f);
            }

            Edges(_model.Count);
        }

        protected override string Readout()
        {
            return _model.Count + " of " + _model.Capacity + " slots used    " +
                   (_model.Count > 0 ? "min = " + _model.ValueAt(0) : "empty");
        }

#if UNITY_EDITOR
        public void EditorBind(CellView[] cells, Transform[] slots)
        {
            _cells = cells;
            _slots = slots;
        }
#endif
    }
}
