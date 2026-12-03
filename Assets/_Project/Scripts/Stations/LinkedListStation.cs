using System.Collections.Generic;
using Pivot.Core;
using Pivot.Structures;
using Pivot.Utils;
using UnityEngine;

namespace Pivot.Stations
{
    /// <summary>
    /// The linked list: nodes in a row, a next arrow out of every node above the line and,
    /// when the list is doubly linked, a prev arrow back below it. Head and tail are markers
    /// over the first and last node, and a null stands at each open end.
    ///
    /// Every reference the model re-points swings its arrow across to the new target on its
    /// own beat, so a delete is seen as what it is: the neighbours are pointed past a node,
    /// one reference at a time, until nothing refers to it and it falls away. Only then does
    /// the row close up.
    /// </summary>
    public sealed class LinkedListStation : Station
    {
        [Header("Linked list")]
        [SerializeField] MarkerView _head;
        [SerializeField] MarkerView _tail;
        [SerializeField] Transform _nullAfter;
        [SerializeField] Transform _nullBefore;
        [SerializeField] float _spacing = 0.62f;
        [SerializeField] int _room = 8;
        [SerializeField] bool _doubly = true;
        [SerializeField] int[] _start = { 10, 20, 30, 40, 50 };

        static readonly int[] HeadValues = { 5, 3, 1, 7 };
        static readonly int[] TailValues = { 60, 70, 80, 90 };
        static readonly int[] AfterValues = { 35, 33, 37, 31 };

        static readonly Vector3 NextLane = new Vector3(0f, 0.06f, 0f);
        static readonly Vector3 PrevLane = new Vector3(0f, -0.06f, 0f);

        LinkedListModel _model;
        readonly Dictionary<int, ArrowView> _next = new Dictionary<int, ArrowView>(16);
        readonly Dictionary<int, ArrowView> _prev = new Dictionary<int, ArrowView>(16);
        readonly List<int> _order = new List<int>(16);
        int _headIndex;
        int _tailIndex;
        int _afterIndex;

        public LinkedListModel Model
        {
            get { return _model; }
        }

        /// <summary>The arrow drawn for a node's next (or prev) reference, or null if none is drawn.</summary>
        public ArrowView ArrowOf(int id, Pointer pointer)
        {
            ArrowView arrow;
            Dictionary<int, ArrowView> lane = pointer == Pointer.Prev ? _prev : _next;
            return lane.TryGetValue(id, out arrow) ? arrow : null;
        }

        public Transform NullAfter
        {
            get { return _nullAfter; }
        }

        protected override void Awake()
        {
            base.Awake();
            _model = new LinkedListModel(_doubly);
            _model.BuildFrom(_start);
        }

        Color NextColour
        {
            get { return _theme != null ? _theme.ComparisonPath : Color.yellow; }
        }

        Color PrevColour
        {
            get { return _theme != null ? _theme.ColourForDepth(3) : Color.cyan; }
        }

        // ------------------------------------------------------------- buttons

        public void InsertHead()
        {
            int value = HeadValues[_headIndex++ % HeadValues.Length];
            Run("insertAtHead(" + value + ")", () =>
            {
                if (Full()) return;
                _model.InsertHead(value, Steps);
            });
        }

        public void InsertTail()
        {
            int value = TailValues[_tailIndex++ % TailValues.Length];
            Run("insertAtTail(" + value + ")", () =>
            {
                if (Full()) return;
                _model.InsertTail(value, Steps);
            });
        }

        public void InsertAfter30()
        {
            int value = AfterValues[_afterIndex++ % AfterValues.Length];
            Run("insertAfter(30, " + value + ")", () =>
            {
                if (Full()) return;
                _model.InsertAfter(30, value, Steps);
            });
        }

        public void DeleteHead()
        {
            Run("deleteHead()", () => _model.DeleteHead(Steps));
        }

        public void DeleteTail()
        {
            Run("deleteTail()", () => _model.DeleteTail(Steps));
        }

        /// <summary>Deletes whichever node is in the middle of the list right now.</summary>
        public void DeleteMiddle()
        {
            Run("delete from the middle", () =>
            {
                _model.CollectIds(_order);
                if (_order.Count == 0)
                {
                    Steps.Add(OpStep.Fail("The list is empty, so there is nothing to delete."));
                    return;
                }

                _model.DeleteValue(_model.ValueOf(_order[_order.Count / 2]), Steps);
            });
        }

        public void Search40()
        {
            Run("search(40)", () =>
            {
                _walking = true;
                _model.Search(40, Steps);
            });
        }

        public void Reverse()
        {
            Run("reverse()", () => _model.Reverse(Steps));
        }

        public void Size()
        {
            Run("size()", () => _model.Size(Steps));
        }

        public void ToggleKind()
        {
            bool doubly = !_model.Doubly;
            Run(doubly ? "Make it doubly linked" : "Make it singly linked", () =>
            {
                _quiet = true;
                _model.SetDoubly(doubly, Steps);
            });
        }

        public void Clear()
        {
            Run("clear()", () =>
            {
                _quiet = true;
                _model.Clear(Steps);
            });
        }

        public void ResetList()
        {
            Run("Start again", () =>
            {
                _model.BuildFrom(_start);
                Steps.Add(OpStep.Note("Back to " + string.Join(", ", _start) + "."));
                Steps.Add(OpStep.Settle());
            });
        }

        /// <summary>The show: a doubly linked list of five, and the middle one deleted a reference at a time.</summary>
        public void DemoDeleteMiddle()
        {
            Sequence(() =>
            {
                Run("Demo: delete from a doubly linked list", () =>
                {
                    _model.SetDoubly(true, null);
                    _model.BuildFrom(_start);
                    Steps.Add(OpStep.Note("A doubly linked list of " + _start.Length + ": every node points both ways."));
                    Steps.Add(OpStep.Settle());
                });
                DeleteMiddle();
            });
        }

        bool Full()
        {
            if (_model.Count < _room) return false;
            Steps.Add(OpStep.Fail("The bench has room for " + _room + " nodes. Delete one first."));
            return true;
        }

        // ------------------------------------------------------------- by hand

        bool _walking;
        bool _quiet;

        protected override void Starting()
        {
            _walking = false;
            _quiet = false;
        }

        /// <summary>Why the arrows are changing, in the words of the operation running.</summary>
        string LinkWhy
        {
            get
            {
                string name = OperationName;
                if (name.StartsWith("insert")) return "To insert a node, it is linked into the chain one arrow at a time.";
                if (name.StartsWith("delete") || name.StartsWith("Demo")) return "To delete a node, the arrows around it must skip over it.";
                if (name.StartsWith("reverse")) return "Reversing turns every arrow round to point the other way.";
                return "Each arrow says which node comes next (or, for prev, before).";
            }
        }

        protected override bool AsTask(OpStep step, out HandTask task)
        {
            task = default(HandTask);
            if (_quiet) return false;

            switch (step.Kind)
            {
                case OpKind.Link:
                {
                    if (step.B == 0) return false;
                    string action;
                    switch (step.Pointer)
                    {
                        case Pointer.Next:
                        case Pointer.Prev:
                            action = "Point " + Key(ValueText(step.A)) + "'s " + Key(step.Pointer == Pointer.Next ? "next" : "prev") +
                                     " arrow somewhere new: grab the node it should point to.";
                            break;
                        case Pointer.Head:
                            action = "Move " + Key("head") + ": grab the node the list should start at now.";
                            break;
                        case Pointer.Tail:
                            action = "Move " + Key("tail") + ": grab the node the list should end at now.";
                            break;
                        default:
                            return false;
                    }

                    task = HandTask.Pick(step.B, action, LinkWhy,
                        step.Pointer == Pointer.Next || step.Pointer == Pointer.Prev ? step.A : 0);
                    return true;
                }

                case OpKind.Remove:
                    task = HandTask.Move(step.A, OutTarget,
                        "Drag the unlinked node, " + Key(ValueText(step.A)) + ", into the " + Key("bin") + ".",
                        "Nothing points to it any more, so it can be freed.");
                    return true;

                case OpKind.Visit:
                case OpKind.Found:
                    if (!_walking) return false;
                    task = HandTask.Pick(step.A, "Grab the " + Key("next node") + " to check: start at head and follow the next arrows.",
                        "A linked list can only be searched one node at a time, from the front.");
                    return true;
            }

            return false;
        }

        string ValueText(int id)
        {
            NodeView view = ElementOf(id);
            return view != null && view.Value != int.MinValue ? view.Value.ToString() : "This node";
        }

        // ---------------------------------------------------------------- view

        Vector3 Place(int index, int count)
        {
            return new Vector3((index - (count - 1) * 0.5f) * _spacing, 0f, 0f);
        }

        int IndexOf(int id)
        {
            _model.CollectIds(_order);
            return _order.IndexOf(id);
        }

        Transform Target(int id, Pointer pointer)
        {
            NodeView view;
            if (id != 0 && Elements.TryGetValue(id, out view)) return view.transform;
            return pointer == Pointer.Prev ? _nullBefore : _nullAfter;
        }

        float GapFor(int id)
        {
            return id != 0 && Elements.ContainsKey(id) ? ElementRadius * 1.05f : 0.08f;
        }

        protected override void Build()
        {
            _model.CollectIds(_order);
            for (int i = 0; i < _order.Count; i++) Spawn(_order[i], _model.ValueOf(_order[i]), Place(i, _order.Count));
        }

        protected override void Apply(OpStep step)
        {
            switch (step.Kind)
            {
                case OpKind.Create:
                {
                    // Held up above the row, over the place it will end up in, while the
                    // references are wired to it.
                    int index = IndexOf(step.A);
                    Vector3 at = Place(Mathf.Max(index, 0), _model.Count) + Vector3.up * 0.5f;
                    Spawn(step.A, step.Value, at);
                    break;
                }

                case OpKind.Link:
                    SinkUnlinked();
                    if (step.Pointer == Pointer.Next || step.Pointer == Pointer.Prev) Repoint(step.A, step.B, step.Pointer);
                    else if (step.Pointer == Pointer.Head) PointMarker(_head, step.B, "head", false);
                    else if (step.Pointer == Pointer.Tail) PointMarker(_tail, step.B, "tail", false);
                    break;

                case OpKind.Remove:
                    DropArrows(step.A);
                    Despawn(step.A, Vector3.down * 0.55f);
                    break;
            }
        }

        void Repoint(int from, int to, Pointer pointer)
        {
            Dictionary<int, ArrowView> lane = pointer == Pointer.Prev ? _prev : _next;
            NodeView source;
            if (!Elements.TryGetValue(from, out source)) return;

            // A singly linked list draws no back references at all.
            if (pointer == Pointer.Prev && !_model.Doubly)
            {
                ArrowView gone;
                if (lane.TryGetValue(from, out gone))
                {
                    lane.Remove(from);
                    ReturnArrow(gone);
                }

                return;
            }

            if (pointer == Pointer.Prev && to == 0 && _nullBefore != null) _nullBefore.gameObject.SetActive(true);

            ArrowView arrow;
            if (lane.TryGetValue(from, out arrow))
            {
                arrow.Retarget(Target(to, pointer), GapFor(to), Beat * 0.8f);
                return;
            }

            lane[from] = RentArrow(source.transform, Target(to, pointer), pointer == Pointer.Prev ? PrevLane : NextLane,
                ElementRadius * 1.05f, GapFor(to), pointer == Pointer.Prev ? PrevColour : NextColour);
        }

        /// <summary>
        /// A node the model has already let go of drops out of the row as soon as the first
        /// reference around it changes, so the arrow that now skips it is seen passing over.
        /// </summary>
        void SinkUnlinked()
        {
            foreach (KeyValuePair<int, NodeView> pair in Elements)
            {
                if (_model.Contains(pair.Key) || pair.Value.BasePosition.y < -0.1f) continue;
                MoveTo(pair.Key, pair.Value.BasePosition + Vector3.down * 0.34f, false);
            }
        }

        void DropArrows(int id)
        {
            ArrowView arrow;
            if (_next.TryGetValue(id, out arrow))
            {
                _next.Remove(id);
                ReturnArrow(arrow);
            }

            if (_prev.TryGetValue(id, out arrow))
            {
                _prev.Remove(id);
                ReturnArrow(arrow);
            }
        }

        protected override void Settle(bool instant)
        {
            _model.CollectIds(_order);
            int count = _order.Count;

            for (int i = 0; i < count; i++)
            {
                int id = _order[i];
                if (!Elements.ContainsKey(id)) Spawn(id, _model.ValueOf(id), Place(i, count));
                MoveTo(id, Place(i, count), instant);
            }

            foreach (int id in new List<int>(Elements.Keys))
            {
                if (_model.Contains(id)) continue;
                DropArrows(id);
                Despawn(id, Vector3.down * 0.55f);
            }

            for (int i = 0; i < count; i++)
            {
                int id = _order[i];
                Match(id, _model.NextOf(id), Pointer.Next);
                if (_model.Doubly) Match(id, _model.PrevOf(id), Pointer.Prev);
                else Repoint(id, 0, Pointer.Prev);
            }

            float end = (count * 0.5f + 0.15f) * _spacing;
            Move(_nullAfter, new Vector3(Mathf.Max(end, 0.4f), 0f, 0f), instant);
            Move(_nullBefore, new Vector3(-Mathf.Max(end, 0.4f), 0f, 0f), instant);
            _nullBefore.gameObject.SetActive(_model.Doubly);

            PointMarker(_head, _model.Head, "head", instant);
            PointMarker(_tail, _model.Tail, "tail", instant);
        }

        /// <summary>Makes sure the drawn arrow points where the model's reference does.</summary>
        void Match(int from, int to, Pointer pointer)
        {
            Dictionary<int, ArrowView> lane = pointer == Pointer.Prev ? _prev : _next;
            ArrowView arrow;
            if (!lane.TryGetValue(from, out arrow) || arrow.To != Target(to, pointer)) Repoint(from, to, pointer);
        }

        void Move(Transform target, Vector3 localPosition, bool instant)
        {
            if (target == null) return;
            if (instant) target.localPosition = localPosition;
            else TweenRunner.Instance.Move(target, localPosition, _theme != null ? _theme.ReflowDuration : 0.4f,
                _theme != null ? _theme.Reflow : null, null, true);
        }

        void PointMarker(MarkerView marker, int id, string name, bool instant)
        {
            if (marker == null) return;

            NodeView view;
            bool above = marker == _head;
            if (id != 0 && Elements.TryGetValue(id, out view))
            {
                marker.SetText(name);
                marker.Aim(above ? Vector3.down : Vector3.up);
                Vector3 at = view.BasePosition + (above ? Vector3.up : Vector3.down) * 0.34f;
                marker.Point(at, instant);
                return;
            }

            marker.SetText(name + " = null");
            marker.Point(new Vector3(0f, above ? 0.34f : -0.34f, 0f), instant);
        }

        protected override string Readout()
        {
            return (_model.Doubly ? "Doubly" : "Singly") + " linked    " + _model.Count + " nodes";
        }

#if UNITY_EDITOR
        public void EditorBind(MarkerView head, MarkerView tail, Transform nullAfter, Transform nullBefore)
        {
            _head = head;
            _tail = tail;
            _nullAfter = nullAfter;
            _nullBefore = nullBefore;
        }
#endif
    }
}
