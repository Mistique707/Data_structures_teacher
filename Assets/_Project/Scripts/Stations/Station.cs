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
    /// In "by hand" mode the model still runs, so the station knows the right answer, but
    /// each step a hand could do (put an item in a slot, swap two, take one out, pick the
    /// node a search visits next) waits for the learner to do it. The board says what to
    /// do, a wrong move goes back and says why, and the step button does the move for you.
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

        [Header("By hand")]
        [Tooltip("The board's mode button. Its label says which mode the lab is in.")]
        [SerializeField] MenuButton _modeButton;

        [Tooltip("Where a new item waits to be put in place by hand. Optional; shown only by hand.")]
        [SerializeField] Transform _tray;

        [Tooltip("Where an item is dropped to take it out. Optional; shown only by hand.")]
        [SerializeField] Transform _out;

        [SerializeField] float _outRadius = 0.3f;

        public const int NoTarget = -1;
        public const int OutTarget = -2;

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
        bool _queueing;
        bool _stepping;
        bool _stepRequested;
        int _lit;
        int _litToo;
        float _idle;
        string _headline;

        // By hand: the step waiting for the learner, and the element in their hand.
        bool _awaiting;
        OpStep _taskStep;
        HandTask _task;
        int _misses;
        int _doneByHand;
        int _doneForThem;
        int _missesThisRun;
        NodeView _dragging;
        ElementGrab _dragGrab;
        bool _dropPending;

        static bool s_byHand;

        const string StepHint = "Stepping: press Enter, or the step button, for the next step.";
        const string MoveHint = "Grab the item, point where it goes, and let go.   Stuck? Press Step.";
        const string PickHint = "Point at the item and grab it.   Stuck? Press Step.";
        static readonly float[] Speeds = { 1f, 0.5f, 0.25f, 2f };
        static readonly string[] SpeedNames = { "normal", "half speed", "quarter speed", "double speed" };

        // ------------------------------------------------------------------ mode

        /// <summary>True when operations wait for the learner to do each step by hand.</summary>
        public static bool ByHand
        {
            get { return s_byHand; }
        }

        /// <summary>Raised when the lab switches between watching and doing by hand.</summary>
        public static event Action ByHandChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetMode()
        {
            s_byHand = false;
            ByHandChanged = null;
        }

        /// <summary>Switches every station in the lab at once. Not saved.</summary>
        public static void SetByHand(bool byHand)
        {
            if (s_byHand == byHand) return;
            s_byHand = byHand;
            Action handler = ByHandChanged;
            if (handler != null) handler();
        }

        /// <summary>The mode button on a board.</summary>
        public void ToggleByHand()
        {
            SetByHand(!s_byHand);
        }

        public static string ModeLabel
        {
            get { return s_byHand ? "Mode: By hand" : "Mode: Watch"; }
        }

        // ------------------------------------------------------------------ state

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

        /// <summary>True while a step waits for the learner's hand.</summary>
        public bool AwaitingHand
        {
            get { return _awaiting; }
        }

        /// <summary>The step waiting for the learner's hand, when <see cref="AwaitingHand"/>.</summary>
        public HandTask Task
        {
            get { return _task; }
        }

        /// <summary>True while the learner carries an element.</summary>
        public bool Carrying
        {
            get { return _dragging != null; }
        }

        /// <summary>Steps done right by hand since the lab started.</summary>
        public int Handled { get; private set; }

        /// <summary>Wrong moves since the lab started.</summary>
        public int Mistakes { get; private set; }

        /// <summary>How many wrong moves the learner has made on the current step.</summary>
        public int Misses
        {
            get { return _misses; }
        }

        /// <summary>The operation playing, or null when the station is idle.</summary>
        public string Operation
        {
            get { return _playing ? _headline : null; }
        }

        /// <summary>The name of the operation running or about to run, as its board shows it.</summary>
        protected string OperationName
        {
            get { return _headline ?? string.Empty; }
        }

        /// <summary>How far through the operation playing, 0 to 1; 0 when idle.</summary>
        public float Progress
        {
            get { return _playing && _beats.Count > 0 ? _beat / (float)_beats.Count : 0f; }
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

        protected virtual void OnEnable()
        {
            ByHandChanged += ModeChanged;
        }

        protected virtual void OnDisable()
        {
            ByHandChanged -= ModeChanged;
        }

        protected virtual void Start()
        {
            if (_board != null)
            {
                _board.SetTitle(_title);
                ShowIdle("Ready");
            }

            Build();
            Settle(true);
            ShowReadout();
            ShowMode();
        }

        void ModeChanged()
        {
            ShowMode();
            if (!s_byHand && _awaiting) Complete(true);
            if (!Busy) ShowIdle(s_byHand ? "By hand" : "Watch");
        }

        /// <summary>The now card while nothing runs: what to press, and what will happen in this mode.</summary>
        void ShowIdle(string label)
        {
            if (_board == null) return;
            _board.Show(label, "Press an operation below to start.",
                s_byHand
                    ? "By hand mode: the board will tell you each move, and you make it."
                    : "Watch mode: it plays step by step. Press Step to pause on each one.",
                Neutral, false);
        }

        /// <summary>
        /// Picks out a key word in a hand task's text, such as the item to drag or where it
        /// goes, so a beginner's eye lands on it first.
        /// </summary>
        public static string Key(string text)
        {
            return "<color=#FFD166><b>" + text + "</b></color>";
        }

        /// <summary>The same for a number.</summary>
        public static string Key(int value)
        {
            return Key(value.ToString());
        }

        void ShowMode()
        {
            if (_modeButton != null) _modeButton.SetLabel(ModeLabel);
            if (_board != null) _board.SetMode(s_byHand);
            ShowDishes();
            foreach (KeyValuePair<int, NodeView> pair in Elements) Grabbable(pair.Value);
        }

        /// <summary>
        /// The tray and the bin show only while this station runs an operation by hand, so a
        /// neighbouring station's drop zones never sit beside this one's and confuse which is which.
        /// </summary>
        void ShowDishes()
        {
            bool show = s_byHand && (_playing || _waiting.Count > 0);
            if (_tray != null && _tray.gameObject.activeSelf != show) _tray.gameObject.SetActive(show);
            if (_out != null && _out.gameObject.activeSelf != show) _out.gameObject.SetActive(show);
        }

        void Grabbable(NodeView view)
        {
            ElementGrab grab = view.GetComponent<ElementGrab>();
            if (grab != null) grab.Bind(this, s_byHand);
        }

        // ------------------------------------------------------------- operations

        /// <summary>
        /// Runs an operation now. The operation calls the model, which narrates into
        /// <see cref="Steps"/>; the headline names the operation.
        ///
        /// A press while another operation plays stops that one at once (see <see cref="Stop"/>)
        /// and starts straight away, so a button never waits behind a sort, or behind a step
        /// left for the learner's hand. Only inside <see cref="Sequence"/> do operations queue.
        /// </summary>
        protected void Run(string headline, Action operation)
        {
            Action run = () =>
            {
                _headline = headline;
                _doneByHand = 0;
                _doneForThem = 0;
                _missesThisRun = 0;
                if (_board != null)
                {
                    _board.ClearLog();
                    _board.Show("Now", headline, null, Neutral, false);
                }

                Steps.Clear();
                Starting();
                operation();
                _beats.Clear();
                _beats.AddRange(Steps);
                Steps.Clear();
                _beat = 0;
                _beatLeft = 0f;
                _playing = true;
                ShowDishes();
            };

            if (Busy && !_queueing) Stop();
            if (Busy) _waiting.Enqueue(run);
            else run();
        }

        /// <summary>
        /// Plays several operations one after another, as a demo does. Whatever was playing
        /// stops first; then every operation the calls start waits its turn.
        /// </summary>
        protected void Sequence(Action operations)
        {
            Stop();
            _queueing = true;
            try
            {
                operations();
            }
            finally
            {
                _queueing = false;
            }
        }

        /// <summary>
        /// Ends whatever is playing, and drops anything queued behind it. The model already
        /// holds where the operation ends, so the picture snaps straight there.
        /// </summary>
        void Stop()
        {
            if (!Busy) return;
            _waiting.Clear();
            _awaiting = false;
            EndDrag();
            Unlight();
            _playing = false;
            _stepping = false;
            _stepRequested = false;
            _beats.Clear();
            _beat = 0;
            Settle(true);
            ShowDishes();
            if (_board != null) _board.SetProgress(0f, false);
        }

        /// <summary>
        /// Takes whatever is playing one beat at a time from here on: this press shows the
        /// next beat, and so does every press after it. Timed playback comes back once the
        /// operation, and anything queued behind it, has finished. Does nothing when idle.
        ///
        /// While a step waits for the learner's hand, it does that step for them instead.
        /// </summary>
        public void Step()
        {
            if (!Busy) return;
            if (_awaiting)
            {
                _stepRequested = true;
                return;
            }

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
            if (_board != null && !Busy) _board.Show("Speed", "Animations now play at " + SpeedNames[next] + ".", null, Neutral, false);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;

            PivotActions actions = PivotActions.Instance;
            if (actions != null && actions.Step != null && actions.Step.WasPressedThisFrame()) Step();

            if (_dragging != null)
            {
                if (_dropPending) Drop();
                else Drag();
            }

            if (_playing)
            {
                if (_awaiting)
                {
                    if (_stepRequested)
                    {
                        _stepRequested = false;
                        Complete(true);
                    }
                }
                else if (_stepping)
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
                Summarise();
                ShowDishes();
                if (_board != null) _board.SetProgress(0f, false);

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
            if (_board != null) _board.SetProgress(_beat / (float)_beats.Count, true);

            HandTask task;
            if (s_byHand && AsTask(step, out task))
            {
                Begin(step, task);
                return;
            }

            Play(step);
        }

        void Play(OpStep step)
        {
            // Beats with nothing to read go quickly: settling, and clearing away before a rebuild.
            _beatLeft = step.Kind == OpKind.Settle ? Beat * 0.6f : step.Caption == null ? Beat * 0.25f : Beat;

            if (step.Caption != null && _board != null)
            {
                _board.Append(step.Caption);
                _board.SetWhy(step.Caption);
            }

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
                    if (_board != null) _board.Show("Can't do that", step.Caption, null, _theme != null ? _theme.InvalidDrop : Color.red, false);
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

        // ---------------------------------------------------------------- by hand

        /// <summary>After an operation done by hand, how it went.</summary>
        void Summarise()
        {
            int steps = _doneByHand + _doneForThem;
            if (steps == 0 || _board == null) return;

            string text = _headline + " done: " + _doneByHand + " of " + steps + (steps == 1 ? " step" : " steps") +
                          " by hand, " + _missesThisRun + (_missesThisRun == 1 ? " miss." : " misses.");
            bool clean = _doneForThem == 0 && _missesThisRun == 0;
            _board.Show("Finished", text, clean ? "Every step right first time. Well done!" : "Press it again to practise.",
                clean && _theme != null ? _theme.ValidDrop : Neutral, false);
            _doneByHand = 0;
            _doneForThem = 0;
            _missesThisRun = 0;
        }

        void Begin(OpStep step, HandTask task)
        {
            _awaiting = true;
            _taskStep = step;
            _task = task;
            _misses = 0;
            _stepRequested = false;

            Prepare(step, task);
            if (task.Focus != 0) Light(task.Focus, _theme != null ? _theme.ComparisonPath : Color.yellow);
            if (task.FocusToo != 0)
            {
                _litToo = _lit;
                Light(task.FocusToo, _theme != null ? _theme.ComparisonPath : Color.yellow);
            }

            if (_board != null)
            {
                _board.Show("Your turn", task.Action, task.Why, _theme != null ? _theme.Held : Color.yellow, true);
                _board.SetReadout(task.Kind == HandKind.Pick ? PickHint : MoveHint);
            }

            AudioService.Fire(Sfx.Chime);
        }

        /// <summary>The step is done, by the learner or for them; it now plays as it would have.</summary>
        void Complete(bool forThem)
        {
            if (!_awaiting) return;
            _awaiting = false;
            EndDrag();
            Unlight();

            if (forThem) _doneForThem++;
            else
            {
                _doneByHand++;
                Handled++;
            }

            if (_board != null)
            {
                if (forThem) _board.Show("Done for you", "Here is that move. Watch what it changed.", null, Neutral, false);
                else _board.Show("Nice!", "That's right.", null, _theme != null ? _theme.ValidDrop : Color.green, false);
                ShowReadout();
            }

            if (!forThem) AudioService.Fire(Sfx.Snap, 1.1f);
            Play(_taskStep);
        }

        void Wrong(string reason)
        {
            _misses++;
            _missesThisRun++;
            Mistakes++;
            if (_board != null)
            {
                if (_misses < 2 || _taskStep.Caption == null)
                {
                    _board.Show("Not quite", reason + " Try again.", "Remember: " + _task.Action,
                        _theme != null ? _theme.InvalidDrop : Color.red, true);
                }
                else
                {
                    _board.Show("Here's a hint", "The glowing item is the one to use.", "The step is: " + _taskStep.Caption,
                        _theme != null ? _theme.Held : Color.yellow, true);
                }
            }

            // From the second miss on, the element the step is about lights up.
            if (_misses >= 2)
            {
                Unlight();
                Color hint = _theme != null ? _theme.ValidDrop : Color.green;
                Light(_task.Element, hint);
                if (_task.Other != 0)
                {
                    _litToo = _lit;
                    Light(_task.Other, hint);
                }
            }

            AudioService.Fire(Sfx.Error);
        }

        /// <summary>Called by an element when a hand takes it.</summary>
        public void Grabbed(NodeView view, ElementGrab grab)
        {
            if (!_awaiting || view == null) return;
            int id = view.NodeId;

            if (_task.Kind == HandKind.Pick)
            {
                if (id == _task.Element) Complete(false);
                else Wrong("That's not the one.");
                return;
            }

            if (!_task.Moves(id))
            {
                Wrong("That item doesn't move in this step.");
                return;
            }

            EndDrag();
            _dragging = view;
            _dragGrab = grab;
            _dropPending = false;
            TweenRunner.Instance.CancelAll(view.transform);
            view.Held = true;
            view.IdleSuspended = true;
            if (_theme != null) view.SetHighlight(_theme.Held, 0.35f);
            AudioService.Fire(Sfx.Whoosh);
        }

        /// <summary>Called by an element when the hand lets go. Dealt with next frame, once the release has finished.</summary>
        public void Released(NodeView view)
        {
            if (view != null && view == _dragging) _dropPending = true;
        }

        /// <summary>
        /// Slides the held element over the station's plane, to where the hand points from
        /// the viewer's eye: under the cursor on a desktop, under the controller in a headset.
        /// </summary>
        void Drag()
        {
            Transform viewer = Viewer();
            Vector3 hand = _dragGrab != null ? _dragGrab.HandPoint : _dragging.transform.position;
            Vector3 point = hand;
            if (viewer != null)
            {
                Vector3 normal = _stage.forward;
                Vector3 direction = hand - viewer.position;
                float along = Vector3.Dot(direction, normal);
                if (Mathf.Abs(along) > 1e-4f)
                {
                    float t = Vector3.Dot(_stage.position - viewer.position, normal) / along;
                    if (t > 0f) point = viewer.position + direction * t;
                }
            }

            // Just in front of everything else on the stage, so it is never hidden while carried.
            _dragging.transform.position = point - _stage.forward * 0.12f;
        }

        void Drop()
        {
            NodeView view = _dragging;
            Vector3 local = _stage.InverseTransformPoint(view.transform.position);
            int target = TargetUnder(local);
            bool right = _awaiting && _task.Accepts(view.NodeId, target);
            EndDrag();

            if (right)
            {
                Complete(false);
                return;
            }

            MoveTo(view.NodeId, view.BasePosition, false);
            Wrong(target == NoTarget ? "Let go right over a slot or the bin." : "That's not where it goes.");
        }

        void EndDrag()
        {
            if (_dragging == null) return;
            _dragging.Held = false;
            _dragging.IdleSuspended = false;
            _dragging.SetHighlight(Color.white, 0f);
            _dragging = null;
            _dragGrab = null;
            _dropPending = false;
        }

        /// <summary>What a drop at a point on the stage lands on: the bin, or one of the station's own targets.</summary>
        int TargetUnder(Vector3 local)
        {
            if (_out != null)
            {
                Vector3 bin = _stage.InverseTransformPoint(_out.position);
                bin.z = local.z;
                if (Vector3.Distance(bin, local) < _outRadius) return OutTarget;
            }

            return Target(local);
        }

        /// <summary>Where new items wait to be placed by hand, in the stage's space.</summary>
        protected Vector3 TrayPoint
        {
            get { return _tray != null ? _stage.InverseTransformPoint(_tray.position) : Vector3.zero; }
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
        /// By hand: whether this step is one the learner does, and what doing it looks like.
        /// Steps that are not stay narration and play by themselves. None by default.
        /// </summary>
        protected virtual bool AsTask(OpStep step, out HandTask task)
        {
            task = default(HandTask);
            return false;
        }

        /// <summary>An operation is about to run. For a station to reset what it noted about the last one.</summary>
        protected virtual void Starting()
        {
        }

        /// <summary>The step after the one playing, or a Note if there is none. For a task decided by what follows.</summary>
        protected OpStep PeekNext()
        {
            return _beat < _beats.Count ? _beats[_beat] : OpStep.Note(null);
        }

        /// <summary>
        /// By hand: gets a step ready for the learner. By default, an item about to be
        /// created appears on the tray, to be dragged into place.
        /// </summary>
        protected virtual void Prepare(OpStep step, HandTask task)
        {
            if (step.Kind == OpKind.Create && task.Kind == HandKind.Move && ElementOf(step.A) == null)
            {
                Spawn(step.A, step.Value, TrayPoint);
            }
        }

        /// <summary>By hand: which of the station's drop targets is at a point on the stage, or <see cref="NoTarget"/>.</summary>
        protected virtual int Target(Vector3 local)
        {
            return NoTarget;
        }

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

        /// <summary>
        /// Draws an element for a model id. One already drawn (an item put in place by hand
        /// before its step played) is kept and moved instead of drawn twice.
        /// </summary>
        protected NodeView Spawn(int id, int value, Vector3 localPosition)
        {
            NodeView existing;
            if (Elements.TryGetValue(id, out existing))
            {
                existing.SetValue(value);
                MoveTo(id, localPosition, false);
                return existing;
            }

            NodeView view = _elementPool.Rent();
            view.Acquire(id, value, localPosition, _theme != null ? _theme.ColourForDepth(1) : Color.cyan, _theme);
            Elements[id] = view;
            Grabbable(view);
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
            if (_dragging == view) EndDrag();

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
            EndDrag();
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
            if (view == _dragging) return;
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

        /// <summary>The nearest of some points to a point on the stage, within a reach; or <see cref="NoTarget"/>.</summary>
        protected static int Nearest(Vector3 local, Vector3[] points, int count, float reach)
        {
            int best = NoTarget;
            float bestDistance = reach * reach;
            for (int i = 0; i < count; i++)
            {
                float dx = points[i].x - local.x;
                float dy = points[i].y - local.y;
                float distance = dx * dx + dy * dy;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            return best;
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
            if (_lit != 0 && Elements.TryGetValue(_lit, out view) && view != _dragging) view.SetHighlight(Color.white, 0f);
            if (_litToo != 0 && Elements.TryGetValue(_litToo, out view) && view != _dragging) view.SetHighlight(Color.white, 0f);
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

        public void EditorBindHands(MenuButton modeButton, Transform tray, Transform bin)
        {
            _modeButton = modeButton;
            _tray = tray;
            _out = bin;
        }
#endif
    }
}
