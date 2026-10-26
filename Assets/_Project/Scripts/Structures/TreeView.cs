using System;
using System.Collections.Generic;
using Pivot.Core;
using Pivot.Utils;
using UnityEngine;

namespace Pivot.Structures
{
    /// <summary>
    /// Reconciles what is on screen against the model. It is never told what changed —
    /// it works that out by comparing the ids the model reports with the ids it is
    /// currently showing, which means one code path serves insert, delete, rotate,
    /// reparent, undo, redo and reset alike.
    ///
    /// Nodes are matched by id and never teleport: a node that already exists tweens to
    /// its new place, a node that has appeared pops in at its parent's position and
    /// travels out, and a node that has gone is popped rather than switched off. Node
    /// ids survive undo because commands restore snapshots that preserve them, so an
    /// undo animates backwards instead of rebuilding the tree.
    /// </summary>
    public sealed class TreeView : MonoBehaviour, IStructureView
    {
        [Header("Bindings")]
        [SerializeField] ThemeSO _theme;
        [SerializeField] NodeView _nodePrefab;
        [SerializeField] EdgeView _edgePrefab;
        [SerializeField] Transform _nodeRoot;
        [SerializeField] Transform _edgeRoot;

        [Header("Layout")]
        [Tooltip("World metres per layout unit. Matched to node diameter so siblings " +
                 "sit just clear of each other.")]
        [SerializeField] float _layoutScale = 0.28f;

        [SerializeField] float _nodeDiameter = 0.28f;

        [Tooltip("Label billboard push, as a fraction of node diameter.")]
        [SerializeField, Range(0.4f, 1f)] float _labelPush = 0.55f;

        [Header("Pooling")]
        [SerializeField] int _prewarmNodes = 24;
        [SerializeField] int _prewarmEdges = 24;

        ComponentPool<NodeView> _nodePool;
        ComponentPool<EdgeView> _edgePool;

        readonly Dictionary<int, NodeView> _nodesById = new Dictionary<int, NodeView>(64);
        readonly Dictionary<long, EdgeView> _edgesByPair = new Dictionary<long, EdgeView>(64);

        // Scratch, reused every reconcile so a steady state allocates nothing.
        readonly List<int> _modelIds = new List<int>(64);
        readonly List<int> _retired = new List<int>(16);
        readonly List<long> _retiredEdges = new List<long>(16);
        readonly Dictionary<int, LayoutPoint> _layout = new Dictionary<int, LayoutPoint>(64);

        // Narrated playback. Copied out of the caller's list so the model can change again
        // mid-playback without the beats changing underneath.
        readonly List<TreeStep> _beats = new List<TreeStep>(32);
        int _beat = -1;
        float _beatLeft;
        float _beatLength;
        int _litNode;
        EdgeView _pulsing;

        Transform _viewer;
        float _idleTime;

        public IReadOnlyDictionary<int, LayoutPoint> Layout
        {
            get { return _layout; }
        }

        public float NodeRadius
        {
            get { return _nodeDiameter * 0.5f; }
        }

        /// <summary>The space layout positions live in. <see cref="WorldPosition"/> is local to this.</summary>
        public Transform NodeRoot
        {
            get { return _nodeRoot != null ? _nodeRoot : transform; }
        }

        /// <summary>Nodes currently on screen, keyed by model id.</summary>
        public int NodeCount
        {
            get { return _nodesById.Count; }
        }

        /// <summary>True while a narrated change is being played back beat by beat.</summary>
        public bool IsPlayingSteps
        {
            get { return _beat >= 0; }
        }

        /// <summary>Which beat of the current playback is showing, from 0, or -1 when none is.</summary>
        public int CurrentBeat
        {
            get { return _beat; }
        }

        /// <summary>Raised as each beat of a narrated change is shown.</summary>
        public event Action<TreeStep> StepShown;

        /// <summary>Raised once the last beat of a narrated change has played.</summary>
        public event Action StepsFinished;

        void Awake()
        {
            if (_nodeRoot == null) _nodeRoot = transform;
            if (_edgeRoot == null) _edgeRoot = transform;

            _nodePool = new ComponentPool<NodeView>(_nodePrefab, _nodeRoot, _prewarmNodes);
            _edgePool = new ComponentPool<EdgeView>(_edgePrefab, _edgeRoot, _prewarmEdges);

            AdoptAuthoredScene();
        }

        /// <summary>
        /// Takes ownership of node and edge views that were authored into the scene
        /// rather than spawned from the pool.
        ///
        /// The seed tree exists as real GameObjects saved in the scene, which is the
        /// point, but that means this view has never seen them. Registering them by
        /// their serialised ids is what lets edges follow their nodes from the first
        /// frame, and is the same registry a live model will reconcile against later.
        /// </summary>
        public void AdoptAuthoredScene()
        {
            NodeView[] nodes = _nodeRoot.GetComponentsInChildren<NodeView>(true);
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i].NodeId == 0) continue;
                _nodesById[nodes[i].NodeId] = nodes[i];
            }

            EdgeView[] edges = _edgeRoot.GetComponentsInChildren<EdgeView>(true);
            for (int i = 0; i < edges.Length; i++)
            {
                if (edges[i].ParentId == 0 || edges[i].ChildId == 0) continue;
                _edgesByPair[PairKey(edges[i].ParentId, edges[i].ChildId)] = edges[i];
            }

            if (nodes.Length > 0 || edges.Length > 0)
            {
                Debug.Log("[Pivot] TreeView adopted " + _nodesById.Count + " authored node(s) and " +
                          _edgesByPair.Count + " edge(s).");
            }
        }

        /// <summary>The transform labels turn to face. Set by the rig once it knows which one won.</summary>
        public void SetViewer(Transform viewer)
        {
            _viewer = viewer;
        }

        public Vector3 WorldPosition(LayoutPoint point)
        {
            return new Vector3(point.X * _layoutScale, -point.Y * _layoutScale, 0f);
        }

        public bool TryGetNode(int nodeId, out NodeView view)
        {
            return _nodesById.TryGetValue(nodeId, out view);
        }

        /// <summary>The id of a tree node something is carrying, or 0 when none is.</summary>
        public int HeldNodeId()
        {
            foreach (KeyValuePair<int, NodeView> pair in _nodesById)
            {
                if (pair.Value != null && pair.Value.Held) return pair.Key;
            }

            return 0;
        }

        /// <summary>
        /// An overshoot on the node's body that is actually seen. Idle breathing rewrites the
        /// body's scale every frame, so a punch on a resting node used to be overwritten
        /// before it was drawn; idle stands aside until the punch has finished.
        /// </summary>
        void Pop(NodeView view, float amount)
        {
            if (_theme == null || amount <= 0f) return;

            view.IdleSuspended = true;
            TweenRunner.Instance.Punch(view.Body, view.RestScale, amount, _theme.PopDuration, _theme.Pop,
                () => { if (!view.Held) view.IdleSuspended = false; });
        }

        /// <summary>
        /// Starts a node that was just reconciled into existence from a world point rather
        /// than from its parent, so a value let go beside its slot is seen to travel the
        /// last stretch into it instead of appearing somewhere else.
        /// </summary>
        public void LaunchFrom(int nodeId, Vector3 worldPosition)
        {
            NodeView view;
            if (!_nodesById.TryGetValue(nodeId, out view)) return;

            view.transform.position = worldPosition;
            TweenRunner.Instance.Move(view.transform, view.BasePosition,
                _theme != null ? _theme.ReflowDuration : 0.4f, _theme != null ? _theme.Reflow : null,
                null, true);
        }

        // ------------------------------------------------------------- reconcile

        public void Reconcile(IStructureModel model, IReadOnlyDictionary<int, LayoutPoint> layout)
        {
            if (model == null) return;

            CopyLayout(layout);

            model.CollectIds(_modelIds);

            SyncNodes(model);
            SyncEdges(model);
        }

        void CopyLayout(IReadOnlyDictionary<int, LayoutPoint> layout)
        {
            if (ReferenceEquals(layout, _layout)) return;

            _layout.Clear();
            if (layout == null) return;

            foreach (KeyValuePair<int, LayoutPoint> pair in layout) _layout[pair.Key] = pair.Value;
        }

        void SyncNodes(IStructureModel model)
        {
            float duration = _theme != null ? _theme.ReflowDuration : 0.4f;
            AnimationCurve curve = _theme != null ? _theme.Reflow : null;

            for (int i = 0; i < _modelIds.Count; i++)
            {
                int id = _modelIds[i];

                LayoutPoint point;
                if (!_layout.TryGetValue(id, out point)) continue;

                Vector3 target = WorldPosition(point);
                int depth = DepthOf(model, id);
                Color colour = _theme != null ? _theme.ColourForDepth(depth) : Color.cyan;

                NodeView view;
                if (_nodesById.TryGetValue(id, out view))
                {
                    // Already on screen: move it, never jump it. Layout positions are local
                    // to the node root, so the tween is too; a world-space tween here would
                    // send every node towards the floor the first time the tree changed.
                    view.SetValue(model.ValueOf(id));
                    view.SetColour(colour);
                    view.SetBasePosition(target);

                    if (!view.Held && (view.transform.localPosition - target).sqrMagnitude > 1e-6f)
                    {
                        TweenRunner.Instance.Move(view.transform, target, duration, curve, null, true);
                    }

                    continue;
                }

                // New: born at its parent so it visibly travels out to its slot rather
                // than fading in at a position the user never saw it reach.
                view = _nodePool.Rent();
                Vector3 birth = target;

                int parentId = model.ParentOf(id);
                LayoutPoint parentPoint;
                if (parentId != 0 && _layout.TryGetValue(parentId, out parentPoint))
                {
                    birth = WorldPosition(parentPoint);
                }

                // The body keeps the size it was authored at; forcing a base scale of one
                // here made every spawned node more than three times the size of the seed.
                view.Acquire(id, model.ValueOf(id), birth, colour, _theme);
                view.SetBasePosition(target);
                _nodesById[id] = view;

                TweenRunner.Instance.Move(view.transform, target, duration, curve, null, true);
                Pop(view, _theme != null ? _theme.SpawnPunch : 0f);
            }

            // Anything still on screen that the model no longer has.
            _retired.Clear();
            foreach (KeyValuePair<int, NodeView> pair in _nodesById)
            {
                if (!ContainsId(pair.Key)) _retired.Add(pair.Key);
            }

            for (int i = 0; i < _retired.Count; i++)
            {
                NodeView view = _nodesById[_retired[i]];
                _nodesById.Remove(_retired[i]);
                TweenRunner.Instance.CancelAll(view.transform);
                Retire(view);
            }
        }

        /// <summary>
        /// A node the model no longer has shrinks away where it stands, then goes back to
        /// the pool. Switching it off would make a delete look like a glitch.
        /// </summary>
        void Retire(NodeView view)
        {
            if (_theme == null)
            {
                view.Release();
                _nodePool.Return(view);
                return;
            }

            view.IdleSuspended = true;
            view.SetHighlight(_theme.InvalidDrop, 0.5f);
            TweenRunner.Instance.ScaleTo(view.Body, Vector3.zero, _theme.PopDuration, _theme.Reflow, () =>
            {
                view.Release();
                _nodePool.Return(view);
            });
        }

        bool ContainsId(int id)
        {
            for (int i = 0; i < _modelIds.Count; i++)
            {
                if (_modelIds[i] == id) return true;
            }

            return false;
        }

        static int DepthOf(IStructureModel model, int id)
        {
            int depth = 0;
            int cursor = model.ParentOf(id);
            while (cursor != 0 && depth < 64)
            {
                depth++;
                cursor = model.ParentOf(cursor);
            }

            return depth;
        }

        static long PairKey(int parentId, int childId)
        {
            return ((long)parentId << 32) | (uint)childId;
        }

        void SyncEdges(IStructureModel model)
        {
            // Mark every edge the model currently wants, creating what is missing.
            for (int i = 0; i < _modelIds.Count; i++)
            {
                int parentId = _modelIds[i];
                TouchEdge(model, parentId, model.ChildOf(parentId, ChildSide.Left));
                TouchEdge(model, parentId, model.ChildOf(parentId, ChildSide.Right));
            }

            _retiredEdges.Clear();
            foreach (KeyValuePair<long, EdgeView> pair in _edgesByPair)
            {
                EdgeView edge = pair.Value;
                if (model.ParentOf(edge.ChildId) == edge.ParentId && edge.ParentId != 0) continue;
                _retiredEdges.Add(pair.Key);
            }

            for (int i = 0; i < _retiredEdges.Count; i++)
            {
                EdgeView edge = _edgesByPair[_retiredEdges[i]];
                _edgesByPair.Remove(_retiredEdges[i]);
                edge.Release();
                _edgePool.Return(edge);
            }
        }

        void TouchEdge(IStructureModel model, int parentId, int childId)
        {
            if (childId == 0) return;

            long key = PairKey(parentId, childId);
            EdgeView edge;

            if (!_edgesByPair.TryGetValue(key, out edge))
            {
                edge = _edgePool.Rent();
                edge.Acquire(parentId, childId);
                _edgesByPair[key] = edge;
            }

            if (_theme != null)
            {
                edge.SetColours(_theme.ColourForDepth(DepthOf(model, parentId)),
                                _theme.ColourForDepth(DepthOf(model, childId)));
            }
        }

        // ------------------------------------------------------------ per frame

        /// <summary>
        /// Edges follow the nodes rather than being told where to go, so they stay
        /// attached through every tween without anything having to coordinate them.
        /// One loop for all edges, one for all labels: no Update on any node or edge.
        /// </summary>
        void LateUpdate()
        {
            _idleTime += Time.deltaTime;
            AdvanceBeats(Time.deltaTime);

            bool hasViewer = _viewer != null;
            Vector3 viewerPosition = hasViewer ? _viewer.position : Vector3.zero;

            foreach (KeyValuePair<int, NodeView> pair in _nodesById)
            {
                NodeView node = pair.Value;
                if (node == null) continue;

                node.ApplyIdle(_idleTime, _theme);
                // Pushed out by the body's current size, not its resting one, or a held
                // node, which is drawn larger, swallows its own number.
                if (hasViewer) node.FaceLabel(viewerPosition, node.Body.lossyScale.x * _labelPush);
            }

            foreach (KeyValuePair<long, EdgeView> pair in _edgesByPair)
            {
                EdgeView edge = pair.Value;

                NodeView parent;
                NodeView child;
                if (!_nodesById.TryGetValue(edge.ParentId, out parent)) continue;
                if (!_nodesById.TryGetValue(edge.ChildId, out child)) continue;

                // World space, then converted, so an edge keeps up with a node that is
                // being carried around by an interactor outside this hierarchy.
                edge.Span(
                    edge.transform.parent.InverseTransformPoint(parent.transform.position),
                    edge.transform.parent.InverseTransformPoint(child.transform.position),
                    NodeRadius);
            }
        }

        // ------------------------------------------------------- IStructureView

        /// <summary>
        /// Plays a narrated change back one beat at a time: each comparison lights the node
        /// being compared and runs a pulse down the edge it chose, and the beat that attaches
        /// the new node lights it in the valid colour. The reconcile has already moved
        /// everything; this is the explanation of why it went there, delivered at a pace a
        /// person can follow.
        /// </summary>
        public void PlaySteps(IReadOnlyList<TreeStep> steps)
        {
            EndBeat();
            _beats.Clear();

            if (steps != null)
            {
                for (int i = 0; i < steps.Count; i++)
                {
                    if (IsBeat(steps[i])) _beats.Add(steps[i]);
                }
            }

            _beat = -1;
            if (_beats.Count == 0) return;

            _beat = 0;
            ShowBeat();
        }

        /// <summary>Which steps are worth a beat of the viewer's attention.</summary>
        static bool IsBeat(TreeStep step)
        {
            switch (step.Kind)
            {
                case StepKind.Descend:
                case StepKind.Rotate:
                case StepKind.Remove:
                case StepKind.Reject:
                    return step.Caption != null;
                case StepKind.Visit:
                case StepKind.Reflow:
                    return step.Caption != null;
                case StepKind.Attach:
                    return true;
                default:
                    return false;
            }
        }

        void ShowBeat()
        {
            TreeStep step = _beats[_beat];

            float speed = TweenRunner.SpeedMultiplier <= 0.01f ? 0.01f : TweenRunner.SpeedMultiplier;
            _beatLength = (_theme != null ? _theme.StepBeat : 0.55f) / speed;

            // A walk visits every node, so each visit gets a shorter beat than a decision does.
            if (step.Kind == StepKind.Visit) _beatLength *= 0.6f;
            _beatLeft = _beatLength;

            Color tint = Color.white;
            if (_theme != null)
            {
                tint = step.Kind == StepKind.Visit ? _theme.TraversalPulse
                     : step.Kind == StepKind.Attach || step.Kind == StepKind.Rotate || step.Kind == StepKind.Remove
                     ? _theme.ValidDrop
                     : step.Kind == StepKind.Reject ? _theme.InvalidDrop
                     : _theme.ComparisonPath;
            }

            // A rotation is about the node that rises, and a removal about the node that
            // moves into the gap, so those are the ones lit and popped.
            int lit = step.Kind == StepKind.Rotate || step.Kind == StepKind.Remove ? step.OtherId : step.NodeId;

            NodeView node;
            if (_nodesById.TryGetValue(lit, out node))
            {
                node.SetHighlight(tint, 0.7f);
                _litNode = lit;
                if (step.Kind != StepKind.Descend) Pop(node, _theme != null ? _theme.SpawnPunch : 0f);
            }

            if (step.Kind == StepKind.Descend &&
                _edgesByPair.TryGetValue(PairKey(step.NodeId, step.OtherId), out _pulsing))
            {
                _pulsing.SetPulse(0f, 1f);
            }

            Action<TreeStep> handler = StepShown;
            if (handler != null) handler(step);
        }

        void AdvanceBeats(float deltaTime)
        {
            if (_beat < 0) return;

            _beatLeft -= deltaTime;
            if (_pulsing != null) _pulsing.SetPulse(1f - Mathf.Clamp01(_beatLeft / _beatLength), 1f);
            if (_beatLeft > 0f) return;

            EndBeat();
            _beat++;

            if (_beat < _beats.Count)
            {
                ShowBeat();
                return;
            }

            _beat = -1;
            Action handler = StepsFinished;
            if (handler != null) handler();
        }

        void EndBeat()
        {
            NodeView node;
            if (_litNode != 0 && _nodesById.TryGetValue(_litNode, out node)) node.SetHighlight(Color.white, 0f);
            _litNode = 0;

            if (_pulsing != null) _pulsing.SetPulse(-0.5f, 0f);
            _pulsing = null;
        }

        public void ShowRejection(int nodeId, string reason)
        {
            NodeView view;
            if (!_nodesById.TryGetValue(nodeId, out view)) return;

            if (_theme != null)
            {
                view.SetHighlight(_theme.InvalidDrop, 1f);
                TweenRunner.Instance.Punch(view.Body, Vector3.one, -_theme.SpawnPunch * 0.5f,
                    _theme.PopDuration, _theme.Pop);
            }
        }
    }
}
