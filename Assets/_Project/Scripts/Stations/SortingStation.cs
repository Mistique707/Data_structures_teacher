using System.Collections.Generic;
using Pivot.Core;
using Pivot.Structures;
using UnityEngine;

namespace Pivot.Stations
{
    /// <summary>
    /// An array to sort and search. Each item stands above its slot at a height set by its
    /// value, so an unsorted array is a jagged skyline and a sorted one is a staircase, and
    /// every swap is two items trading places along the row. A stalk under each item turns
    /// the row into a bar chart.
    ///
    /// A slot turns green once the sort knows its item is in its final place. Merge sort
    /// brings out a second, temporary row underneath, and binary search shows low, mid and
    /// high under the slots, greying out the half it has thrown away.
    /// </summary>
    public sealed class SortingStation : Station
    {
        [Header("Array")]
        [Tooltip("One per slot, slot 0 first, authored in the scene as a row.")]
        [SerializeField] CellView[] _cells = new CellView[0];

        [Tooltip("Merge sort's temporary array, one per slot, shown only while it merges.")]
        [SerializeField] CellView[] _temp = new CellView[0];

        [SerializeField] GameObject _tempLabel;

        [Tooltip("A thin bar under each item, item 1 first, so the row reads as a bar chart.")]
        [SerializeField] Transform[] _stalks = new Transform[0];
        [SerializeField] MarkerView _low;
        [SerializeField] MarkerView _mid;
        [SerializeField] MarkerView _high;

        [Tooltip("How high an item stands above its slot: base height, plus this much per unit of value.")]
        [SerializeField] float _rise = 0.016f;
        [SerializeField] float _lift = 0.26f;
        [SerializeField] float _markerDrop = 0.36f;
        [SerializeField] float _markerSpread = 0.12f;
        [SerializeField] Color _settledColour = new Color(0.42f, 0.78f, 0.58f);
        [SerializeField] Color _discardedColour = new Color(0.36f, 0.38f, 0.48f);
        [SerializeField] int[] _start = { 38, 12, 55, 7, 26, 49, 3, 31 };

        SortingModel _model;
        readonly Dictionary<int, int> _slotOf = new Dictionary<int, int>(16);
        enum Doing
        {
            Nothing,
            Sorting,
            Merging,
            Linear,
            Binary
        }

        Doing _doing;
        string _rule;
        int _searchLow = -1;
        int _searchHigh = -1;

        public SortingModel Model
        {
            get { return _model; }
        }

        public CellView Cell(int slot)
        {
            return _cells[slot];
        }

        public MarkerView Low
        {
            get { return _low; }
        }

        public MarkerView Mid
        {
            get { return _mid; }
        }

        public MarkerView High
        {
            get { return _high; }
        }

        /// <summary>Where an item of a given value stands over a slot, in the stage's space.</summary>
        public Vector3 Over(int slot, int value)
        {
            if (slot >= _cells.Length) return _temp[slot - _cells.Length].transform.localPosition + Vector3.up * 0.04f;
            return _cells[slot].transform.localPosition + Vector3.up * (_lift + value * _rise);
        }

        protected override void Awake()
        {
            base.Awake();
            _model = new SortingModel(_start);
            for (int i = 0; i < _cells.Length; i++) _cells[i].Show(i, _cells[i].transform.localPosition, Plain);
            for (int i = 0; i < _temp.Length; i++) _temp[i].Show(i, _temp[i].transform.localPosition, Plain);
            ShowTemp(false);
            HideSearch();
        }

        Color Plain
        {
            get { return _theme != null ? _theme.EmptySlot : Color.grey; }
        }

        // ------------------------------------------------------------- buttons

        public void BubbleSort()
        {
            Run("Bubble sort", () => Sort(_model.BubbleSort, Doing.Sorting,
                "Bubble sort walks along comparing neighbours. When the left one is bigger they swap, so big values bubble to the end."));
        }

        public void SelectionSort()
        {
            Run("Selection sort", () => Sort(_model.SelectionSort, Doing.Sorting,
                "Selection sort finds the smallest value not yet sorted, and swaps it to the front of the unsorted part."));
        }

        public void InsertionSort()
        {
            Run("Insertion sort", () => Sort(_model.InsertionSort, Doing.Sorting,
                "Insertion sort keeps the left part sorted: each new item slides left past every bigger one."));
        }

        public void QuickSort()
        {
            Run("Quick sort", () => Sort(_model.QuickSort, Doing.Sorting,
                "Quick sort moves everything smaller than the pivot to its left, then drops the pivot in between."));
        }

        public void MergeSort()
        {
            Run("Merge sort", () =>
            {
                ShowTemp(true);
                Sort(_model.MergeSort, Doing.Merging,
                    "Merging takes the smaller front item of the two sorted runs each time, so the result stays sorted.");
            });
        }

        public void Shuffle()
        {
            Run("Shuffle", () => Sort(_model.Scramble, Doing.Nothing, null));
        }

        public void LinearSearch49()
        {
            Run("Linear search for 49", () =>
            {
                HideSearch();
                _doing = Doing.Linear;
                _model.LinearSearch(49, Steps);
            });
        }

        public void BinarySearch31()
        {
            BinarySearch(31);
        }

        public void BinarySearch40()
        {
            BinarySearch(40);
        }

        int _target;

        void BinarySearch(int target)
        {
            _target = target;
            Run("Binary search for " + target, () =>
            {
                HideSearch();
                _doing = Doing.Binary;
                _model.BinarySearch(target, Steps);
            });
        }

        public void ResetArray()
        {
            Run("Start again", () =>
            {
                HideSearch();
                _model.Reset();
                Steps.Add(OpStep.Note("Back to the starting order."));
                Steps.Add(OpStep.Settle());
            });
        }

        /// <summary>The show: shuffle, quick sort, then find 31 by halving.</summary>
        public void DemoSortThenSearch()
        {
            Sequence(() =>
            {
                Shuffle();
                QuickSort();
                BinarySearch31();
            });
        }

        void Sort(System.Action<List<OpStep>> sort, Doing doing, string rule)
        {
            _doing = doing;
            _rule = rule;
            HideSearch();
            for (int i = 0; i < _cells.Length; i++) _cells[i].SetColour(Plain);
            sort(Steps);
        }

        // ------------------------------------------------------------- by hand

        protected override void Starting()
        {
            _doing = Doing.Nothing;
            _rule = null;
        }

        protected override bool AsTask(OpStep step, out HandTask task)
        {
            task = default(HandTask);
            switch (_doing)
            {
                case Doing.Sorting:
                {
                    if (step.Kind != OpKind.Swap) return false;
                    int a, b;
                    if (!_slotOf.TryGetValue(step.A, out a) || !_slotOf.TryGetValue(step.B, out b)) return false;
                    int va = _model.ValueOf(step.A);
                    int vb = _model.ValueOf(step.B);
                    string action;
                    if (OperationName.StartsWith("Insertion"))
                        action = "Move " + Key(va) + " one step left: drag it onto " + Key(vb) + ".";
                    else if (OperationName.StartsWith("Selection"))
                        action = "Swap the smallest, " + Key(vb) + ", into place: drag it onto " + Key(va) + ".";
                    else
                        action = "Swap " + Key(va) + " and " + Key(vb) + ": drag one onto the other.";
                    task = HandTask.Swap(step.A, b, step.B, a, action, _rule);
                    return true;
                }

                case Doing.Merging:
                {
                    // The comparison is the decision; the move into the temporary array that follows is its answer.
                    if (step.Kind != OpKind.Compare) return false;
                    OpStep next = PeekNext();
                    if (next.Kind != OpKind.Place || next.B < _cells.Length) return false;
                    task = HandTask.Move(next.A, next.B,
                        "Drag the smaller of " + Key(_model.ValueOf(step.A)) + " and " + Key(_model.ValueOf(step.B)) +
                        " down into the " + Key("next empty slot") + " below.", _rule, step.A, step.B);
                    return true;
                }

                case Doing.Linear:
                    if (step.Kind != OpKind.Visit && step.Kind != OpKind.Found) return false;
                    task = HandTask.Pick(step.A, "Grab the " + Key("next item") + " to check, going from left to right.",
                        "Linear search looks at every slot in turn until it finds 49.");
                    return true;

                case Doing.Binary:
                    if (step.Kind != OpKind.Marker || step.Pointer != Pointer.Mid || step.B < 0) return false;
                    task = HandTask.Pick(_model.IdAt(step.B),
                        "Grab the item in the " + Key("middle") + " of the bright slots, between low and high.",
                        "Binary search checks the middle. If it isn't " + _target + ", it throws away the half that can't hold it.");
                    return true;
            }

            return false;
        }

        protected override int Target(Vector3 local)
        {
            bool temp = local.y < -0.35f;
            CellView[] row = temp ? _temp : _cells;
            for (int i = 0; i < row.Length; i++)
            {
                if (Mathf.Abs(row[i].transform.localPosition.x - local.x) < 0.18f) return temp ? _cells.Length + i : i;
            }

            return NoTarget;
        }

        // ---------------------------------------------------------------- view

        protected override void Build()
        {
            for (int slot = 0; slot < _model.Count; slot++)
            {
                Spawn(_model.IdAt(slot), _model.ValueAt(slot), Over(slot, _model.ValueAt(slot)));
                _slotOf[_model.IdAt(slot)] = slot;
            }
        }

        protected override void Apply(OpStep step)
        {
            switch (step.Kind)
            {
                case OpKind.Swap:
                {
                    int a, b;
                    if (!_slotOf.TryGetValue(step.A, out a) || !_slotOf.TryGetValue(step.B, out b)) break;
                    _slotOf[step.A] = b;
                    _slotOf[step.B] = a;
                    MoveTo(step.A, Over(b, _model.ValueOf(step.A)), false);
                    MoveTo(step.B, Over(a, _model.ValueOf(step.B)), false);
                    break;
                }

                case OpKind.Place:
                    _slotOf[step.A] = step.B;
                    MoveTo(step.A, Over(step.B, _model.ValueOf(step.A)), false);
                    break;

                case OpKind.Marker:
                    Mark(step.Pointer, step.B);
                    break;
            }
        }

        /// <summary>A slot whose item is known to be in its final place turns green.</summary>
        protected override void Highlighted(OpStep step)
        {
            int slot;
            if (step.Kind == OpKind.Found && _slotOf.TryGetValue(step.A, out slot) && slot < _cells.Length)
            {
                _cells[slot].SetColour(_settledColour);
            }
        }

        void Mark(Pointer pointer, int slot)
        {
            MarkerView marker = pointer == Pointer.Low ? _low : pointer == Pointer.Mid ? _mid : pointer == Pointer.High ? _high : null;
            if (marker == null) return;

            if (pointer == Pointer.Low) _searchLow = slot;
            if (pointer == Pointer.High) _searchHigh = slot;

            if (slot < 0 || slot >= _cells.Length)
            {
                marker.Hide();
            }
            else
            {
                marker.SetText(Name(pointer));
                marker.Point(Under(pointer, slot), !marker.gameObject.activeSelf);
            }

            // The half the search has thrown away goes grey.
            Color kept = _model.IsSorted() ? _settledColour : Plain;
            for (int i = 0; i < _cells.Length; i++)
            {
                _cells[i].SetColour(i >= _searchLow && i <= _searchHigh ? kept : _discardedColour);
            }
        }

        static string Name(Pointer pointer)
        {
            return pointer == Pointer.Low ? "low" : pointer == Pointer.Mid ? "mid" : "high";
        }

        /// <summary>Under a slot, low a little left and high a little right, so all three can share one.</summary>
        Vector3 Under(Pointer pointer, int slot)
        {
            float side = pointer == Pointer.Low ? -1f : pointer == Pointer.Mid ? 0f : 1f;
            return _cells[slot].transform.localPosition + new Vector3(side * _markerSpread, -_markerDrop, 0f);
        }

        /// <summary>Stands each stalk under its item, wherever the item has got to.</summary>
        protected override void Tick(float deltaTime)
        {
            for (int i = 0; i < _stalks.Length; i++)
            {
                Transform stalk = _stalks[i];
                NodeView view = ElementOf(i + 1);
                float top = view != null ? view.transform.localPosition.y - 0.1f : 0f;
                bool show = top > 0.08f;
                if (stalk.gameObject.activeSelf != show) stalk.gameObject.SetActive(show);
                if (!show) continue;

                Vector3 at = view.transform.localPosition;
                stalk.localPosition = new Vector3(at.x, (top + 0.05f) * 0.5f, 0.02f);
                stalk.localScale = new Vector3(0.025f, top - 0.05f, 0.025f);
            }
        }

        void HideSearch()
        {
            _searchLow = -1;
            _searchHigh = -1;
            if (_low != null) _low.Hide();
            if (_mid != null) _mid.Hide();
            if (_high != null) _high.Hide();
            Color colour = _model != null && _model.IsSorted() ? _settledColour : Plain;
            for (int i = 0; i < _cells.Length; i++) _cells[i].SetColour(colour);
        }

        void ShowTemp(bool show)
        {
            for (int i = 0; i < _temp.Length; i++) _temp[i].gameObject.SetActive(show);
            if (_tempLabel != null) _tempLabel.SetActive(show);
        }

        protected override void Settle(bool instant)
        {
            _slotOf.Clear();
            for (int slot = 0; slot < _model.Count; slot++)
            {
                int id = _model.IdAt(slot);
                int value = _model.ValueAt(slot);
                NodeView view = ElementOf(id);
                if (view == null) Spawn(id, value, Over(slot, value));
                else view.SetValue(value);
                MoveTo(id, Over(slot, value), instant);
                _slotOf[id] = slot;
            }

            ShowTemp(false);
            HideSearch();
        }

        protected override string Readout()
        {
            return _model.Count + " items    " + (_model.IsSorted() ? "sorted: binary search works" : "not sorted");
        }

#if UNITY_EDITOR
        public void EditorBind(CellView[] cells, CellView[] temp, GameObject tempLabel, Transform[] stalks, MarkerView low,
            MarkerView mid, MarkerView high)
        {
            _stalks = stalks;
            _cells = cells;
            _temp = temp;
            _tempLabel = tempLabel;
            _low = low;
            _mid = mid;
            _high = high;
        }
#endif
    }
}
