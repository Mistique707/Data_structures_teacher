using Pivot.Core;
using Pivot.Structures;
using UnityEngine;

namespace Pivot.Stations
{
    /// <summary>
    /// The stack: an array standing on end, slot 0 at the bottom, with the top index beside
    /// it. Push drops an item into the slot above top and moves top up; pop lifts the top
    /// item off and moves top down. Only the top is ever touched, which is the whole of
    /// last in, first out. A handful of slots, so overflow happens where it can be seen.
    /// </summary>
    public sealed class StackStation : Station
    {
        [Header("Stack")]
        [Tooltip("One per slot, bottom first, authored in the scene.")]
        [SerializeField] CellView[] _cells = new CellView[0];
        [SerializeField] MarkerView _top;
        [SerializeField] float _spacing = 0.34f;
        [SerializeField] int[] _start = { 4, 8, 15 };

        static readonly int[] PushValues = { 16, 23, 42, 7, 9, 12, 5, 31 };

        StackModel _model;
        int _nextValue;

        public StackModel Model
        {
            get { return _model; }
        }

        protected override void Awake()
        {
            base.Awake();
            _model = new StackModel(_cells.Length);
            _model.BuildFrom(_start);
            for (int i = 0; i < _cells.Length; i++) _cells[i].Show(i, Slot(i), CellColour);
        }

        Color CellColour
        {
            get { return _theme != null ? _theme.EmptySlot : Color.grey; }
        }

        Vector3 Slot(int slot)
        {
            return new Vector3(0f, slot * _spacing, 0f);
        }

        Vector3 TopMark(int slot)
        {
            return Slot(slot) + new Vector3(-0.42f, 0f, 0f);
        }

        // ------------------------------------------------------------- buttons

        public void Push()
        {
            int value = PushValues[_nextValue++ % PushValues.Length];
            Run("push(" + value + ")", () => _model.Push(value, Steps));
        }

        public void Pop()
        {
            Run("pop()", () =>
            {
                int value;
                _model.Pop(Steps, out value);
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
            Run("clear()", () => _model.Clear(Steps));
        }

        public void ResetStack()
        {
            Run("Start again", () =>
            {
                _model.BuildFrom(_start);
                Steps.Add(OpStep.Note("Back to " + string.Join(", ", _start) + ", bottom to top."));
                Steps.Add(OpStep.Settle());
            });
        }

        /// <summary>Fills the stack until it overflows, then takes two back off.</summary>
        public void DemoOverflow()
        {
            Sequence(() =>
            {
                Clear();
                for (int i = 0; i <= _cells.Length; i++) Push();
                Pop();
                Pop();
            });
        }

        // ------------------------------------------------------------- by hand

        protected override bool AsTask(OpStep step, out HandTask task)
        {
            switch (step.Kind)
            {
                case OpKind.Create:
                    task = HandTask.Move(step.A, step.B,
                        "Drag " + Key(step.Value) + " from the tray onto the " + Key("top") + " of the stack.",
                        "A stack only grows at the top, like a pile of plates: the new item goes in the first empty slot.");
                    return true;
                case OpKind.Remove:
                    task = HandTask.Move(step.A, OutTarget,
                        "Drag the " + Key("top") + " item, " + Key(ValueOf(step.A)) + ", into the " + Key("bin") + ".",
                        "A stack only takes from the top: the last item in is the first one out.");
                    return true;
            }

            task = default(HandTask);
            return false;
        }

        string ValueOf(int id)
        {
            NodeView view = ElementOf(id);
            return view != null && view.Value != int.MinValue ? view.Value.ToString() : "it";
        }

        protected override int Target(Vector3 local)
        {
            for (int i = 0; i < _cells.Length; i++)
            {
                Vector3 at = Slot(i);
                if (Mathf.Abs(at.x - local.x) < 0.25f && Mathf.Abs(at.y - local.y) < _spacing * 0.5f) return i;
            }

            return NoTarget;
        }

        // ---------------------------------------------------------------- view

        protected override void Build()
        {
            for (int slot = 0; slot < _model.Count; slot++)
            {
                Spawn(_model.IdAt(slot), _model.ValueAt(slot), Slot(slot));
            }
        }

        protected override void Apply(OpStep step)
        {
            switch (step.Kind)
            {
                case OpKind.Create:
                    // Dropped in from above, onto the slot top is about to mark.
                    Spawn(step.A, step.Value, Slot(step.B) + Vector3.up * 0.6f);
                    MoveTo(step.A, Slot(step.B), false);
                    break;
                case OpKind.Remove:
                    Despawn(step.A, Vector3.up * 0.6f);
                    break;
                case OpKind.Marker:
                    PointTop(step.B, false);
                    break;
            }
        }

        protected override void Settle(bool instant)
        {
            for (int slot = 0; slot < _model.Count; slot++)
            {
                int id = _model.IdAt(slot);
                if (!Elements.ContainsKey(id)) Spawn(id, _model.ValueAt(slot), Slot(slot));
                MoveTo(id, Slot(slot), instant);
            }

            DespawnMissing();
            PointTop(_model.Top, instant);
        }

        void DespawnMissing()
        {
            foreach (int id in new System.Collections.Generic.List<int>(Elements.Keys))
            {
                bool present = false;
                for (int slot = 0; slot < _model.Count && !present; slot++) present = _model.IdAt(slot) == id;
                if (!present) Despawn(id, Vector3.up * 0.6f);
            }
        }

        void PointTop(int slot, bool instant)
        {
            if (_top == null) return;
            _top.SetText("top = " + slot);
            _top.Point(TopMark(slot), instant);
        }

        protected override string Readout()
        {
            return _model.Count + " of " + _model.Capacity + " slots used    top = " + _model.Top;
        }

#if UNITY_EDITOR
        public float Spacing
        {
            get { return _spacing; }
        }

        public void EditorBind(CellView[] cells, MarkerView top)
        {
            _cells = cells;
            _top = top;
        }
#endif
    }
}
