using System.Collections.Generic;
using Pivot.Core;
using Pivot.Structures;
using UnityEngine;

namespace Pivot.Stations
{
    /// <summary>
    /// The queue: a circular array drawn as a ring, slot 0 at the top and the slots running
    /// clockwise, with front marked outside the ring and rear inside it. Enqueue fills the
    /// slot at rear and moves rear on; dequeue empties the slot at front and moves front on.
    /// Nothing ever shuffles round. Drawing it as a ring is what makes the wrap obvious:
    /// slot 7 is followed by slot 0.
    /// </summary>
    public sealed class QueueStation : Station
    {
        [Header("Queue")]
        [Tooltip("One per slot, slot 0 first, authored in the scene.")]
        [SerializeField] CellView[] _cells = new CellView[0];
        [SerializeField] MarkerView _front;
        [SerializeField] MarkerView _rear;
        [SerializeField] float _radius = 0.72f;
        [SerializeField] int[] _start = { 3, 1, 4 };

        static readonly int[] JoinValues = { 15, 9, 26, 5, 35, 8, 97, 93, 2, 38 };

        QueueModel _model;
        int _nextValue;

        public QueueModel Model
        {
            get { return _model; }
        }

        protected override void Awake()
        {
            base.Awake();
            _model = new QueueModel(_cells.Length);
            _model.BuildFrom(_start);
            for (int i = 0; i < _cells.Length; i++) _cells[i].Show(i, Slot(i), _theme != null ? _theme.EmptySlot : Color.grey);
        }

        public Vector3 Direction(int slot)
        {
            float angle = (90f - slot * 360f / _cells.Length) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
        }

        public Vector3 Slot(int slot)
        {
            return Direction(slot) * _radius;
        }

        // ------------------------------------------------------------- buttons

        public void Enqueue()
        {
            int value = JoinValues[_nextValue++ % JoinValues.Length];
            Run("enqueue(" + value + ")", () => _model.Enqueue(value, Steps));
        }

        public void Dequeue()
        {
            Run("dequeue()", () =>
            {
                int value;
                _model.Dequeue(Steps, out value);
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

        public void ResetQueue()
        {
            Run("Start again", () =>
            {
                _model.BuildFrom(_start);
                Steps.Add(OpStep.Note("Back to " + string.Join(", ", _start) + ", front to rear, from slot 0."));
                Steps.Add(OpStep.Settle());
            });
        }

        /// <summary>Takes from the front and adds at the rear until rear runs off the end and wraps.</summary>
        public void DemoWrap()
        {
            Sequence(() =>
            {
                for (int i = 0; i < 3; i++) Dequeue();
                for (int i = 0; i < 6; i++) Enqueue();
            });
        }

        // ------------------------------------------------------------- by hand

        protected override bool AsTask(OpStep step, out HandTask task)
        {
            switch (step.Kind)
            {
                case OpKind.Create:
                    task = HandTask.Move(step.A, step.B,
                        "Drag " + Key(step.Value) + " from the tray into the " + Key("rear") + " slot.",
                        "A queue adds new items at the back, like joining a line. The rear marker shows which slot.");
                    return true;
                case OpKind.Remove:
                    task = HandTask.Move(step.A, OutTarget,
                        "Drag the " + Key("front") + " item, " + Key(ValueOf(step.A)) + ", into the " + Key("bin") + ".",
                        "A queue serves whoever has waited longest: first in, first out.");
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
                float dx = at.x - local.x;
                float dy = at.y - local.y;
                if (dx * dx + dy * dy < 0.24f * 0.24f) return i;
            }

            return NoTarget;
        }

        // ---------------------------------------------------------------- view

        protected override void Build()
        {
            for (int slot = 0; slot < _cells.Length; slot++)
            {
                int id = _model.IdAt(slot);
                if (id != 0) Spawn(id, _model.ValueAt(slot), Slot(slot));
            }
        }

        protected override void Apply(OpStep step)
        {
            switch (step.Kind)
            {
                case OpKind.Create:
                    // Joins from outside the ring, into the slot rear was marking.
                    Spawn(step.A, step.Value, Slot(step.B) + Direction(step.B) * 0.55f);
                    MoveTo(step.A, Slot(step.B), false);
                    break;
                case OpKind.Remove:
                    NodeView view;
                    Vector3 outward = Elements.TryGetValue(step.A, out view)
                        ? view.transform.localPosition.normalized * 0.55f
                        : Vector3.zero;
                    Despawn(step.A, outward);
                    break;
                case OpKind.Marker:
                    if (step.Pointer == Pointer.Front) PointFront(step.B, false);
                    if (step.Pointer == Pointer.Rear) PointRear(step.B, false);
                    break;
            }
        }

        protected override void Settle(bool instant)
        {
            List<int> present = new List<int>(_cells.Length);
            for (int slot = 0; slot < _cells.Length; slot++)
            {
                int id = _model.IdAt(slot);
                if (id == 0) continue;

                present.Add(id);
                if (!Elements.ContainsKey(id)) Spawn(id, _model.ValueAt(slot), Slot(slot));
                MoveTo(id, Slot(slot), instant);
            }

            foreach (int id in new List<int>(Elements.Keys))
            {
                if (!present.Contains(id)) Despawn(id);
            }

            PointFront(_model.Front, instant);
            PointRear(_model.Rear, instant);
        }

        void PointFront(int slot, bool instant)
        {
            if (_front == null) return;
            _front.SetText("front = " + slot);
            _front.Aim(-Direction(slot));
            _front.Point(Direction(slot) * (_radius + 0.36f), instant);
        }

        void PointRear(int slot, bool instant)
        {
            if (_rear == null) return;
            _rear.SetText("rear = " + slot);
            _rear.Aim(Direction(slot));
            _rear.Point(Direction(slot) * (_radius - 0.36f), instant);
        }

        protected override string Readout()
        {
            return _model.Count + " of " + _model.Capacity + " slots used    front = " + _model.Front +
                   "    rear = " + _model.Rear;
        }

#if UNITY_EDITOR
        public void EditorBind(CellView[] cells, MarkerView front, MarkerView rear)
        {
            _cells = cells;
            _front = front;
            _rear = rear;
        }
#endif
    }
}
