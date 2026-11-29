using System;
using System.Collections.Generic;
using Pivot.Core;
using Pivot.Interaction;
using Pivot.Structures;
using Pivot.Utils;
using UnityEngine;

namespace Pivot.Stations
{
    /// <summary>
    /// What every data-structure station in the lab shares: a model in Core that narrates
    /// its operations as steps, a view that plays those steps back one beat at a time, and a
    /// board that says what each beat did.
    ///
    /// Operations run one at a time. One pressed while another is still playing waits its
    /// turn, which is also how a demo strings several together: the model always matches
    /// the end of the operation on screen, so the view can settle onto it.
    ///
    /// Elements are node bubbles, the same as the tree's, pooled under the stage.
    /// </summary>
    public abstract class Station : MonoBehaviour
    {
        [Header("Station")]
        [SerializeField] string _title = "Station";
        [SerializeField] protected ThemeSO _theme;
        [SerializeField] protected StationBoard _board;

        [Tooltip("Everything the structure draws lives in this transform's space.")]
        [SerializeField] protected Transform _stage;

        [Header("Parts")]
        [SerializeField] NodeView _elementPrefab;
        [SerializeField] ArrowView _arrowPrefab;
        [SerializeField] int _prewarmElements = 10;
        [SerializeField] int _prewarmArrows = 12;

        [Tooltip("How far labels stand out from an element, as a multiple of its largest dimension.")]
        [SerializeField] float _labelPush = 0.55f;

        [Header("Pace")]
        [Tooltip("Seconds per beat, as a multiple of the theme's step beat.")]
        [SerializeField, Range(0.3f, 3f)] float _beatScale = 1.2f;

        protected readonly Dictionary<int, NodeView> Elements = new Dictionary<int, NodeView>(32);
        protected readonly List<OpStep> Steps = new List<OpStep>(64);

        ComponentPool<NodeView> _elementPool;
        ComponentPool<ArrowView> _arrowPool;
        readonly List<ArrowView> _arrows = new List<ArrowView>(32);

        readonly Queue<Action> _waiting = new Queue<Action>(8);
        readonly List<OpStep> _beats = new List<OpStep>(64);
        int _beat;
        float _beatLeft;
        bool _playing;
        bool _stepping;
        bool _stepRequested;
        int _lit;
        int _litToo;
        float _idle;

        const string StepHint = "Stepping: press Enter, or the step button, for the next step.";
        static readonly float[] Speeds = { 1f, 0.5f, 0.25f, 2f };
        static readonly string[] SpeedNames = { "normal", "half speed", "quarter speed", "double speed" };

        public string Title
        {
            get { return _title; }
        }

        public StationBoard Board
        {
            get { return _board; }
        }

        /// <summary>The element drawn for a model id, or null if none is.</summary>
        public NodeView ElementOf(int id)
        {
            NodeView view;
            return Elements.TryGetValue(id, out view) ? view : null;
        }

        /// <summary>True while an operation is playing or waiting to.</summary>
        public bool Busy
        {
            get { return _playing || _waiting.Count > 0; }
        }

        /// <summary>How many beats this station has shown since the lab started.</summary>
        public int BeatsPlayed { get; private set; }

        /// <summary>True while the running operation waits for a step between beats.</summary>
        public bool Stepping
        {
            get { return _stepping; }
        }

        /// <summary>Raised when the last queued operation has finished playing.</summary>
        public event Action Finished;

        protected float Beat
        {
            get
            {
                float speed = TweenRunner.SpeedMultiplier <= 0.01f ? 0.01f : TweenRunner.SpeedMultiplier;
                return (_theme != null ? _theme.StepBeat : 0.55f) * _beatScale / speed;
            }
        }

        protected virtual void Awake()
        {
            if (_stage == null) _stage = transform;
            _elementPool = new ComponentPool<NodeView>(_elementPrefab, _stage, _prewarmElements);
            if (_arrowPrefab != null) _arrowPool = new ComponentPool<ArrowView>(_arrowPrefab, _stage, _prewarmArrows);
        }

        protected virtual void Start()
        {
            if (_board != null)
            {
                _board.SetTitle(_title);
                _board.SetHeadline("Press a button to run an operation.", Neutral);
            }

            Build();
            Settle(true);
            ShowReadout();
        }

        // ------------------------------------------------------------- operations

        /// <summary>
        /// Runs an operation now, or after whatever is playing. The operation calls the model,
        /// which narrates into <see cref="Steps"/>; the headline names the operation.
        /// </summary>
        protected void Run(string headline, Action operation)
        {
            Action run = () =>
            {
                if (_board != null)
                {
                    _board.ClearLog();
                    _board.SetHeadline(headline, Neutral);
                }

                Steps.Clear();
                operation();
                _beats.Clear();
                _beats.AddRange(Steps);
                Steps.Clear();
                _beat = 0;
                _beatLeft = 0f;
                _playing = true;
            };

            if (Busy) _waiting.Enqueue(run);
            else run();
        }

        /// <summary>
        /// Takes whatever is playing one beat at a time from here on: this press shows the
        /// next beat, and so does every press after it. Timed playback comes back once the
        /// operation, and anything queued behind it, has finished. Does nothing when idle.
        /// </summary>
        public void Step()
        {
            if (!Busy) return;
            if (!_stepping)
            {
                _stepping = true;
                if (_board != null) _board.SetReadout(StepHint);
            }

            _stepRequested = true;
        }

        /// <summary>Cycles how fast everything in the lab animates, for presenting. Not saved.</summary>
        public void CycleSpeed()
        {
            int next = 0;
            for (int i = 0; i < Speeds.Length; i++)
            {
                if (Mathf.Approximately(TweenRunner.SpeedMultiplier, Speeds[i])) next = (i + 1) % Speeds.Length;
            }

            TweenRunner.SpeedMultiplier = Speeds[next];
            if (_board != null && !Busy) _board.SetHeadline("Animation speed: " + SpeedNames[next] + ".", Neutral);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;

            PivotActions actions = PivotActions.Instance;
            if (actions != null && actions.Step != null && actions.Step.WasPressedThisFrame()) Step();

            if (_playing)
            {
                if (_stepping)
                {
                    if (_stepRequested)
                    {
                        _stepRequested = false;
                        NextBeat();
                    }
                }
                else
                {
                    _beatLeft -= dt;
                    if (_beatLeft <= 0f) NextBeat();
                }
            }

            _idle += dt;
            Transform viewer = Viewer();
            foreach (KeyValuePair<int, NodeView> pair in Elements)
            {
                NodeView view = pair.Value;
                view.ApplyIdle(_idle, _theme);
                if (viewer != null)
                {
                    Vector3 size = view.Body.lossyScale;
                    view.FaceLabel(viewer.position, Mathf.Max(size.x, Mathf.Max(size.y, size.z)) * _labelPush);
                }
            }

            for (int i = 0; i < _arrows.Count; i++) _arrows[i].Tick(dt);
            Tick(dt);
        }

        void NextBeat()
        {
            Unlight();

            if (_beat >= _beats.Count)
            {
                _playing = false;
                if (_waiting.Count == 0) _stepping = false;
                ShowReadout();

                if (_waiting.Count > 0)
                {
                    _waiting.Dequeue()();
                    return;
                }

                Action handler = Finished;
                if (handler != null) handler();
                return;
            }

            OpStep step = _beats[_beat++];
            BeatsPlayed++;
            // Beats with nothing to read go quickly: settling, and clearing away before a rebuild.
            _beatLeft = step.Kind == OpKind.Settle ? Beat * 0.6f : step.Caption == null ? Beat * 0.25f : Beat;

            if (step.Caption != null && _board != null) _board.Append(step.Caption);

            switch (step.Kind)
            {
                case OpKind.Visit:
                    Light(step.A, _theme != null ? _theme.ComparisonPath : Color.yellow);
                    Highlighted(step);
                    break;
                case OpKind.Compare:
                    Light(step.A, _theme != null ? _theme.ComparisonPath : Color.yellow);
                    _litToo = _lit;
                    Light(step.B, _theme != null ? _theme.ComparisonPath : Color.yellow);
                    Highlighted(step);
                    break;
                case OpKind.Found:
                    Light(step.A, _theme != null ? _theme.ValidDrop : Color.green);
                    Highlighted(step);
                    break;
                case OpKind.Fail:
                    if (_board != null) _board.SetHeadline(step.Caption, _theme != null ? _theme.InvalidDrop : Color.red);
                    AudioService.Fire(Sfx.Error);
                    break;
                case OpKind.Settle:
                    Settle(false);
                    break;
                default:
                    Apply(step);
                    break;
            }
        }

        // -------------------------------------------------------------- for stations

        /// <summary>Shows the model's starting state, instantly.</summary>
        protected abstract void Build();

        /// <summary>One beat that changes the picture: create, remove, link, marker, place, resize, update.</summary>
        protected abstract void Apply(OpStep step);

        /// <summary>Brings every element, arrow and marker in line with the model.</summary>
        protected abstract void Settle(bool instant);

        /// <summary>One line describing the structure's state, shown under the log.</summary>
        protected abstract string Readout();

        /// <summary>
        /// A Visit, Compare or Found beat, after the station has lit what it names. For a
        /// station that keeps a mark afterwards, such as a slot known to be sorted. Optional.
        /// </summary>
        protected virtual void Highlighted(OpStep step)
        {
        }

        /// <summary>Per-frame work beyond elements and arrows. Optional.</summary>
        protected virtual void Tick(float deltaTime)
        {
        }

        protected Color Neutral
        {
            get { return _theme != null ? _theme.Label : Color.white; }
        }

        protected NodeView Spawn(int id, int value, Vector3 localPosition)
        {
            NodeView view = _elementPool.Rent();
            view.Acquire(id, value, localPosition, _theme != null ? _theme.ColourForDepth(1) : Color.cyan, _theme);
            Elements[id] = view;
            Pulse(view);
            return view;
        }

        /// <summary>
        /// Swells an element and lets it settle back. The theme's pop curve ends at the
        /// swollen size, so the return is its own short tween, with idle held off until then.
        /// </summary>
        protected void Pulse(NodeView view)
        {
            if (_theme == null) return;
            view.IdleSuspended = true;
            TweenRunner.Instance.Punch(view.Body, view.RestScale, _theme.SpawnPunch, _theme.PopDuration, _theme.Pop,
                () => TweenRunner.Instance.ScaleTo(view.Body, view.RestScale, 0.12f, null, () => view.IdleSuspended = false));
        }

        /// <summary>Takes an element away with a shrink, then back to the pool.</summary>
        protected void Despawn(int id)
        {
            Despawn(id, Vector3.zero);
        }

        /// <summary>Takes an element away, drifting by <paramref name="exit"/> as it shrinks.</summary>
        protected void Despawn(int id, Vector3 exit)
        {
            NodeView view;
            if (!Elements.TryGetValue(id, out view)) return;
            Elements.Remove(id);
            if (_lit == id) _lit = 0;
            if (_litToo == id) _litToo = 0;

            TweenRunner.Instance.CancelAll(view.transform);
            view.IdleSuspended = true;
            if (_theme != null) view.SetHighlight(_theme.InvalidDrop, 0.5f);
            if (exit != Vector3.zero)
            {
                TweenRunner.Instance.Move(view.transform, view.transform.localPosition + exit,
                    _theme != null ? _theme.PopDuration : 0.3f, _theme != null ? _theme.Reflow : null, null, true);
            }

            TweenRunner.Instance.ScaleTo(view.Body, Vector3.zero, _theme != null ? _theme.PopDuration : 0.3f,
                _theme != null ? _theme.Reflow : null, () =>
                {
                    view.Release();
                    _elementPool.Return(view);
                });
        }

        /// <summary>Removes every element and arrow at once, for rebuilding from scratch.</summary>
        protected void ClearAll()
        {
            foreach (KeyValuePair<int, NodeView> pair in Elements)
            {
                TweenRunner.Instance.CancelAll(pair.Value.transform);
                pair.Value.Release();
                _elementPool.Return(pair.Value);
            }

            Elements.Clear();
            for (int i = _arrows.Count - 1; i >= 0; i--) ReturnArrow(_arrows[i]);
            _lit = 0;
            _litToo = 0;
        }

        protected void MoveTo(int id, Vector3 localPosition, bool instant)
        {
            NodeView view;
            if (!Elements.TryGetValue(id, out view)) return;

            view.SetBasePosition(localPosition);
            if (instant)
            {
                TweenRunner.Instance.Cancel(view.transform, TweenChannel.LocalPosition);
                view.transform.localPosition = localPosition;
                return;
            }

            TweenRunner.Instance.Move(view.transform, localPosition, _theme != null ? _theme.ReflowDuration : 0.4f,
                _theme != null ? _theme.Reflow : null, null, true);
        }

        protected ArrowView RentArrow(Transform from, Transform to, Vector3 offset, float fromGap, float toGap, Color colour)
        {
            ArrowView arrow = _arrowPool.Rent();
            arrow.Acquire(from, to, offset, fromGap, toGap, colour);
            _arrows.Add(arrow);
            return arrow;
        }

        protected void ReturnArrow(ArrowView arrow)
        {
            if (arrow == null) return;
            arrow.Release();
            _arrows.Remove(arrow);
            _arrowPool.Return(arrow);
        }

        protected float ElementRadius
        {
            get
            {
                NodeView any = null;
                foreach (KeyValuePair<int, NodeView> pair in Elements)
                {
                    any = pair.Value;
                    break;
                }

                return any != null ? any.Body.lossyScale.x * 0.5f : 0.14f;
            }
        }

        void Light(int id, Color colour)
        {
            NodeView view;
            if (!Elements.TryGetValue(id, out view)) return;
            view.SetHighlight(colour, 0.7f);
            _lit = id;
        }

        void Unlight()
        {
            NodeView view;
            if (_lit != 0 && Elements.TryGetValue(_lit, out view)) view.SetHighlight(Color.white, 0f);
            if (_litToo != 0 && Elements.TryGetValue(_litToo, out view)) view.SetHighlight(Color.white, 0f);
            _lit = 0;
            _litToo = 0;
        }

        protected void ShowReadout()
        {
            if (_board != null) _board.SetReadout(_stepping ? StepHint : Readout());
        }

        protected static Transform Viewer()
        {
            RigManager rig = RigManager.Instance;
            return rig != null ? rig.Viewer : null;
        }

#if UNITY_EDITOR
        public void EditorBindStation(string title, ThemeSO theme, StationBoard board, Transform stage,
            NodeView elementPrefab, ArrowView arrowPrefab)
        {
            _title = title;
            _theme = theme;
            _board = board;
            _stage = stage;
            _elementPrefab = elementPrefab;
            _arrowPrefab = arrowPrefab;
        }
#endif
    }
}
