using System.Collections.Generic;
using Pivot.Core;
using Pivot.Structures;
using TMPro;
using UnityEngine;

namespace Pivot.Stations
{
    /// <summary>
    /// A weighted, undirected graph, and the searches that run on one. The nodes and edges
    /// stay where they are; what changes is colour. A node turns sand when a search first
    /// reaches it and blue once it has been visited, and an orange arrow shows the edge it
    /// was reached by, so the arrows left at the end are the search's tree. Dijkstra writes
    /// each node's best cost beside it and finishes by turning the cheapest path green.
    ///
    /// The row underneath is what waits to be visited: BFS's queue, DFS's call stack, or
    /// Dijkstra's priority queue with each node's cost.
    /// </summary>
    public sealed class GraphStation : Station
    {
        [Header("Graph")]
        [Tooltip("Where each node sits, A first, authored in the scene.")]
        [SerializeField] Transform[] _nodes = new Transform[0];

        [Tooltip("One drawn line per edge, in the order of the edge list below.")]
        [SerializeField] GameObject[] _lines = new GameObject[0];

        [Tooltip("Each edge's weight label, in the same order.")]
        [SerializeField] GameObject[] _weights = new GameObject[0];

        [Tooltip("The best known cost beside each node, A first. Blank outside Dijkstra.")]
        [SerializeField] TMP_Text[] _costs = new TMP_Text[0];

        [Tooltip("What waits to be visited, front first.")]
        [SerializeField] CellView[] _waiting = new CellView[0];

        [SerializeField] TMP_Text _waitingLabel;

        [Tooltip("Lightest to darkest, so the states read apart by brightness as well as hue.")]
        [SerializeField] Color _plainColour = new Color(0.72f, 0.75f, 0.82f);
        [SerializeField] Color _seenColour = new Color(1.00f, 0.84f, 0.42f);
        [SerializeField] Color _doneColour = new Color(0.30f, 0.56f, 0.92f);
        [SerializeField] Color _treeColour = new Color(0.96f, 0.56f, 0.20f);
        [SerializeField] Color _pathColour = new Color(0.16f, 0.72f, 0.36f);

        /// <summary>A–B 4, A–C 1, B–C 2, B–D 5, C–E 8, C–G 2, E–G 3, D–F 6, E–F 1.</summary>
        public static readonly GraphModel.Edge[] Edges =
        {
            new GraphModel.Edge(1, 2, 4), new GraphModel.Edge(1, 3, 1), new GraphModel.Edge(2, 3, 2),
            new GraphModel.Edge(2, 4, 5), new GraphModel.Edge(3, 5, 8), new GraphModel.Edge(3, 7, 2),
            new GraphModel.Edge(5, 7, 3), new GraphModel.Edge(4, 6, 6), new GraphModel.Edge(5, 6, 1)
        };

        const int A = 1;
        const int F = 6;

        GraphModel _model;
        ArrowView[] _into;
        bool _colourVisits;
        string _visitRule;
        string _visitWhy;

        public GraphModel Model
        {
            get { return _model; }
        }

        /// <summary>The arrow drawn into a node, or null if none is.</summary>
        public ArrowView ArrowInto(int node)
        {
            return _into[node];
        }

        public CellView Waiting(int slot)
        {
            return _waiting[slot];
        }

        public string CostOf(int node)
        {
            return _costs[node - 1].text;
        }

        public bool LineShown(int edge)
        {
            return _lines[edge].activeSelf;
        }

        public Color PathColour
        {
            get { return _pathColour; }
        }

        public Color ColourOf(int node)
        {
            NodeView view = ElementOf(node);
            return view != null ? view.AuthoredColour : Color.clear;
        }

        protected override void Awake()
        {
            base.Awake();
            _model = new GraphModel(_nodes.Length, Edges);
            _into = new ArrowView[_nodes.Length + 1];
            for (int i = 0; i < _waiting.Length; i++)
            {
                _waiting[i].Show(i, _waiting[i].transform.localPosition, _theme != null ? _theme.EmptySlot : Color.grey);
            }
        }

        // ------------------------------------------------------------- buttons

        public void BreadthFirstFromA()
        {
            Run("Breadth-first search from A", () =>
            {
                Clean("queue (front on the left)", "Grab the node at the " + Key("front of the queue") + " (the row below).",
                    "Breadth-first search visits nodes in the order it found them, so the nearest come first.");
                _model.BreadthFirst(A, Steps);
            });
        }

        public void DepthFirstFromA()
        {
            Run("Depth-first search from A", () =>
            {
                Clean("call stack (top on the right)", "Grab the node depth-first search " + Key("moves to next") + ".",
                    "It goes deeper to an unvisited neighbour, A to Z, whenever it can. With none left, it backs up the way it came.");
                _model.DepthFirst(A, Steps);
            });
        }

        public void ShortestPathAToF()
        {
            Run("Shortest path from A to F", () =>
            {
                Clean("priority queue (node:cost)", "Grab the unvisited node with the " + Key("lowest cost") + " (the orange numbers).",
                    "Dijkstra always settles the cheapest node next: no other route can make it any cheaper.");
                for (int node = 1; node <= _model.Count; node++) _costs[node - 1].text = "?";
                _model.ShortestPath(A, F, Steps);
            });
        }

        public void AdjacencyList()
        {
            Run("Adjacency list", () =>
            {
                Clean(string.Empty, null, null);
                _model.AdjacencyList(Steps);
            });
        }

        public void ToggleCG()
        {
            Toggle(_model.EdgeBetween(3, 7));
        }

        public void ToggleEF()
        {
            Toggle(_model.EdgeBetween(5, 6));
        }

        void Toggle(int edge)
        {
            GraphModel.Edge e = Edges[edge];
            Run("Edge " + GraphModel.Name(e.A) + "–" + GraphModel.Name(e.B), () =>
            {
                Clean(string.Empty, null, null);
                _model.Toggle(edge, Steps);
            });
        }

        public void ResetGraph()
        {
            Run("Start again", () =>
            {
                Clean(string.Empty, null, null);
                _model.PutAllEdgesBack();
                Steps.Add(OpStep.Note("Every edge is back, and nothing is visited."));
                Steps.Add(OpStep.Settle());
            });
        }

        /// <summary>The show: BFS finds the route with fewest edges, Dijkstra the cheapest.</summary>
        public void DemoBfsThenDijkstra()
        {
            Sequence(() =>
            {
                BreadthFirstFromA();
                ShortestPathAToF();
            });
        }

        // ------------------------------------------------------------- by hand

        protected override bool AsTask(OpStep step, out HandTask task)
        {
            task = default(HandTask);
            if (step.Kind != OpKind.Visit || _visitRule == null) return false;
            task = HandTask.Pick(step.A, _visitRule, _visitWhy);
            return true;
        }

        // ---------------------------------------------------------------- view

        /// <summary>Wipes the last search's marks, as a new operation starts.</summary>
        void Clean(string waiting, string visitAction, string visitWhy)
        {
            _visitRule = visitAction;
            _visitWhy = visitWhy;
            _colourVisits = visitAction != null;
            Color plain = Plain;
            for (int node = 1; node <= _nodes.Length; node++)
            {
                NodeView view = ElementOf(node);
                if (view != null) view.SetColour(plain);
                if (_into[node] != null)
                {
                    ReturnArrow(_into[node]);
                    _into[node] = null;
                }

                _costs[node - 1].text = string.Empty;
            }

            for (int i = 0; i < _waiting.Length; i++) _waiting[i].SetValue(string.Empty);
            if (_waitingLabel != null) _waitingLabel.text = waiting;
        }

        Color Plain
        {
            get { return _plainColour; }
        }

        protected override void Build()
        {
            for (int node = 1; node <= _nodes.Length; node++) Show(node);
        }

        void Show(int node)
        {
            NodeView view = Spawn(node, 0, _nodes[node - 1].localPosition);
            view.SetText(GraphModel.Name(node));
            view.SetColour(Plain);
        }

        protected override void Apply(OpStep step)
        {
            switch (step.Kind)
            {
                case OpKind.Link:
                    if (step.Pointer == Pointer.Path)
                    {
                        Arrow(step.A, step.B, _pathColour);
                        Colour(step.B, _pathColour);
                        Colour(step.A, _pathColour);
                        break;
                    }

                    if (ColourOf(step.B) != _doneColour) Colour(step.B, _seenColour);
                    if (step.A != 0) Arrow(step.A, step.B, _treeColour);
                    break;

                case OpKind.Update:
                    _costs[step.A - 1].text = step.Value.ToString();
                    break;

                case OpKind.Frontier:
                    Fill(step.Key);
                    break;
            }
        }

        protected override void Highlighted(OpStep step)
        {
            if (_colourVisits && step.Kind == OpKind.Visit) Colour(step.A, _doneColour);
        }

        void Colour(int node, Color colour)
        {
            NodeView view = ElementOf(node);
            if (view != null) view.SetColour(colour);
        }

        /// <summary>The one arrow into a node: a cheaper way in replaces the last one.</summary>
        void Arrow(int from, int to, Color colour)
        {
            if (_into[to] != null) ReturnArrow(_into[to]);
            float gap = ElementRadius * 1.15f;
            _into[to] = RentArrow(_nodes[from - 1], _nodes[to - 1], transform.forward * -0.02f, gap, gap, colour);
        }

        void Fill(string items)
        {
            int slot = 0;
            int start = 0;
            for (int i = 0; i <= items.Length && slot < _waiting.Length; i++)
            {
                if (i < items.Length && items[i] != ' ') continue;
                if (i > start) _waiting[slot++].SetValue(items.Substring(start, i - start));
                start = i + 1;
            }

            for (; slot < _waiting.Length; slot++) _waiting[slot].SetValue(string.Empty);
        }

        protected override void Settle(bool instant)
        {
            for (int node = 1; node <= _nodes.Length; node++)
            {
                if (ElementOf(node) == null) Show(node);
                MoveTo(node, _nodes[node - 1].localPosition, instant);
            }

            for (int edge = 0; edge < _lines.Length; edge++)
            {
                bool on = _model.IsOn(edge);
                _lines[edge].SetActive(on);
                if (edge < _weights.Length) _weights[edge].SetActive(on);
            }
        }

        protected override string Readout()
        {
            return _model.Count + " nodes, " + _model.EdgesOn + " of " + _model.EdgeCount + " edges in the graph";
        }

#if UNITY_EDITOR
        public void EditorBind(Transform[] nodes, GameObject[] lines, GameObject[] weights, TMP_Text[] costs,
            CellView[] waiting, TMP_Text waitingLabel)
        {
            _nodes = nodes;
            _lines = lines;
            _weights = weights;
            _costs = costs;
            _waiting = waiting;
            _waitingLabel = waitingLabel;
        }
#endif
    }
}
