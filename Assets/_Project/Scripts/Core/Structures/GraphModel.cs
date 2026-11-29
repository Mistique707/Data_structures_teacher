using System.Collections.Generic;
using System.Text;

namespace Pivot.Core
{
    /// <summary>
    /// A small undirected graph with weighted edges, and the three searches every course
    /// teaches on one: breadth-first, depth-first, and Dijkstra's shortest path.
    ///
    /// Node ids are 1..Count and their names are letters, A first. Neighbours are always
    /// taken in alphabetical order, so a search visits in the order a textbook would.
    ///
    /// What the steps mean here:
    /// Visit: the search takes this node and deals with it now.
    /// Link (Next): the search reaches node B along the edge from node A; A = 0 for the start.
    /// Link (Path): the edge between A and B is on the answer.
    /// Update: node A's best known distance is now Value.
    /// Frontier: what waits to be visited, front first.
    /// </summary>
    public sealed class GraphModel
    {
        public readonly struct Edge
        {
            public readonly int A;
            public readonly int B;
            public readonly int Weight;

            public Edge(int a, int b, int weight)
            {
                A = a;
                B = b;
                Weight = weight;
            }
        }

        readonly int _count;
        readonly List<Edge> _edges = new List<Edge>(16);
        readonly bool[] _on;
        readonly bool[] _seen;
        readonly int[] _distance;
        readonly int[] _parent;
        readonly List<int> _waiting = new List<int>(16);
        readonly List<int> _order = new List<int>(16);
        readonly StringBuilder _text = new StringBuilder(64);

        public const int Unreached = int.MaxValue;

        public GraphModel(int count, IReadOnlyList<Edge> edges)
        {
            _count = count;
            _edges.AddRange(edges);
            _on = new bool[edges.Count];
            for (int i = 0; i < _on.Length; i++) _on[i] = true;
            _seen = new bool[count + 1];
            _distance = new int[count + 1];
            _parent = new int[count + 1];
        }

        public int Count
        {
            get { return _count; }
        }

        public int EdgeCount
        {
            get { return _edges.Count; }
        }

        public Edge EdgeAt(int index)
        {
            return _edges[index];
        }

        /// <summary>Whether an edge is in the graph right now. Edges can be taken out and put back.</summary>
        public bool IsOn(int index)
        {
            return _on[index];
        }

        public int EdgesOn
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _on.Length; i++)
                {
                    if (_on[i]) n++;
                }

                return n;
            }
        }

        /// <summary>The order of the last search's visits.</summary>
        public IReadOnlyList<int> Order
        {
            get { return _order; }
        }

        /// <summary>The distance the last Dijkstra run settled on, or <see cref="Unreached"/>.</summary>
        public int DistanceTo(int node)
        {
            return _distance[node];
        }

        public static string Name(int node)
        {
            return ((char)('A' + node - 1)).ToString();
        }

        /// <summary>The index of the edge between two nodes, or -1 if they have none.</summary>
        public int EdgeBetween(int a, int b)
        {
            for (int i = 0; i < _edges.Count; i++)
            {
                Edge e = _edges[i];
                if ((e.A == a && e.B == b) || (e.A == b && e.B == a)) return i;
            }

            return -1;
        }

        public void PutAllEdgesBack()
        {
            for (int i = 0; i < _on.Length; i++) _on[i] = true;
        }

        // ------------------------------------------------------------------ operations

        /// <summary>Takes an edge out of the graph, or puts it back.</summary>
        public void Toggle(int index, List<OpStep> steps)
        {
            Edge e = _edges[index];
            _on[index] = !_on[index];
            Add(steps, OpStep.Note(_on[index]
                ? "Put the edge " + Name(e.A) + "–" + Name(e.B) + " back, weight " + e.Weight + "."
                : "Take the edge " + Name(e.A) + "–" + Name(e.B) + " out of the graph."));
            Add(steps, OpStep.Settle());
        }

        /// <summary>Reads out each node's neighbours, which is how the graph is stored.</summary>
        public void AdjacencyList(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("Stored as an adjacency list: each node keeps a list of its neighbours, " +
                                   "with each edge's weight."));
            for (int node = 1; node <= _count; node++)
            {
                _text.Length = 0;
                _text.Append(Name(node)).Append(": ");
                bool any = false;
                for (int next = 1; next <= _count; next++)
                {
                    int edge = Live(node, next);
                    if (edge < 0) continue;
                    if (any) _text.Append(", ");
                    _text.Append(Name(next)).Append(" (").Append(_edges[edge].Weight).Append(')');
                    any = true;
                }

                if (!any) _text.Append("no neighbours");
                Add(steps, OpStep.Visit(node, _text.ToString()));
            }
        }

        /// <summary>
        /// Visits in waves out from the start: everything one edge away, then two, using a
        /// queue. The edges it arrives by are a shortest route in edges, ignoring weights.
        /// </summary>
        public void BreadthFirst(int start, List<OpStep> steps)
        {
            Begin();
            Add(steps, OpStep.Note("Breadth-first search from " + Name(start) + ": visit in waves, nearest first, " +
                                   "using a queue."));
            _seen[start] = true;
            _waiting.Add(start);
            Add(steps, OpStep.Link(Pointer.Next, 0, start, "Mark " + Name(start) + " as seen and put it in the queue."));
            Add(steps, Waiting(null));

            while (_waiting.Count > 0)
            {
                int node = _waiting[0];
                _waiting.RemoveAt(0);
                _order.Add(node);
                Add(steps, OpStep.Visit(node, "Take " + Name(node) + " from the front of the queue and visit it."));
                Add(steps, Waiting(null));

                for (int next = 1; next <= _count; next++)
                {
                    if (Live(node, next) < 0) continue;
                    if (_seen[next])
                    {
                        Add(steps, OpStep.Note(Name(next) + " is already seen: skip it."));
                        continue;
                    }

                    _seen[next] = true;
                    _waiting.Add(next);
                    Add(steps, OpStep.Link(Pointer.Next, node, next, Name(next) + " is new: mark it seen and add it " +
                                                                     "to the back of the queue."));
                    Add(steps, Waiting(null));
                }
            }

            Add(steps, OpStep.Note("The queue is empty. Visited in the order " + OrderText() + "."));
        }

        /// <summary>
        /// Goes as deep as it can along one path before backing up, recursively. The call
        /// stack is what waits: the path from the start to where the search is.
        /// </summary>
        public void DepthFirst(int start, List<OpStep> steps)
        {
            Begin();
            Add(steps, OpStep.Note("Depth-first search from " + Name(start) + ": go as deep as possible, then back up. " +
                                   "The call stack remembers the way back."));
            Add(steps, OpStep.Link(Pointer.Next, 0, start, "Start at " + Name(start) + "."));
            Deeper(start, steps);
            Add(steps, OpStep.Note("Back at the start with nothing left. Visited in the order " + OrderText() + "."));
        }

        /// <summary>
        /// Dijkstra's algorithm: always settle the closest unsettled node, and see if going
        /// through it makes any neighbour cheaper to reach. Stops when the target is settled
        /// and traces the cheapest path back.
        /// </summary>
        public int ShortestPath(int start, int target, List<OpStep> steps)
        {
            Begin();
            Add(steps, OpStep.Note("Dijkstra from " + Name(start) + " to " + Name(target) + ": settle the closest node " +
                                   "first, and see if going through it is cheaper for its neighbours."));
            for (int node = 1; node <= _count; node++) _distance[node] = Unreached;
            _distance[start] = 0;
            _waiting.Add(start);
            Add(steps, OpStep.Update(start, 0, Name(start) + " costs 0 to reach. Every other node is unknown so far."));
            Add(steps, OpStep.Link(Pointer.Next, 0, start, null));
            Add(steps, Waiting(_distance));

            while (_waiting.Count > 0)
            {
                int best = 0;
                for (int i = 1; i < _waiting.Count; i++)
                {
                    if (_distance[_waiting[i]] < _distance[_waiting[best]]) best = i;
                }

                int node = _waiting[best];
                _waiting.RemoveAt(best);
                _seen[node] = true;
                _order.Add(node);
                Add(steps, OpStep.Visit(node, "The closest unsettled node is " + Name(node) + ", at " + _distance[node] +
                                              ". That cost is now final."));
                Add(steps, Waiting(_distance));

                if (node == target)
                {
                    Add(steps, OpStep.Found(node, "Reached " + Name(target) + ". The cheapest way costs " +
                                                  _distance[target] + "."));
                    Trace(start, target, steps);
                    return _distance[target];
                }

                for (int next = 1; next <= _count; next++)
                {
                    int edge = Live(node, next);
                    if (edge < 0 || _seen[next]) continue;

                    int weight = _edges[edge].Weight;
                    int through = _distance[node] + weight;
                    string sum = Name(next) + " via " + Name(node) + " costs " + _distance[node] + " + " + weight + " = " + through;
                    if (through < _distance[next])
                    {
                        bool first = _distance[next] == Unreached;
                        Add(steps, OpStep.Link(Pointer.Next, node, next, sum + (first
                            ? ". The first way found there."
                            : ", cheaper than " + _distance[next] + ".")));
                        if (first) _waiting.Add(next);
                        _distance[next] = through;
                        _parent[next] = node;
                        Add(steps, OpStep.Update(next, through, null));
                        Add(steps, Waiting(_distance));
                    }
                    else
                    {
                        Add(steps, OpStep.Note(sum + ", no cheaper than " + _distance[next] + ". Keep the old way."));
                    }
                }
            }

            Add(steps, OpStep.Fail("Nothing left to settle, and " + Name(target) + " was never reached: no path."));
            return Unreached;
        }

        // ---------------------------------------------------------------- internals

        void Deeper(int node, List<OpStep> steps)
        {
            _seen[node] = true;
            _order.Add(node);
            _waiting.Add(node);
            Add(steps, OpStep.Visit(node, "Visit " + Name(node) + "."));
            Add(steps, Waiting(null));

            for (int next = 1; next <= _count; next++)
            {
                if (Live(node, next) < 0) continue;
                if (_seen[next])
                {
                    Add(steps, OpStep.Note(Name(next) + " is already visited: skip it."));
                    continue;
                }

                Add(steps, OpStep.Link(Pointer.Next, node, next, Name(next) + " is not visited yet: go deeper, along " +
                                                                 Name(node) + "–" + Name(next) + "."));
                Deeper(next, steps);
                Add(steps, OpStep.Visit(node, "Back at " + Name(node) + "."));
            }

            _waiting.RemoveAt(_waiting.Count - 1);
            Add(steps, Waiting(null));
            Add(steps, OpStep.Note(Name(node) + " has nothing left to explore: back up."));
        }

        void Trace(int start, int target, List<OpStep> steps)
        {
            _text.Length = 0;
            int node = target;
            List<int> path = new List<int>(_count);
            while (node != 0)
            {
                path.Add(node);
                if (node == start) break;
                node = _parent[node];
            }

            for (int i = path.Count - 1; i >= 0; i--)
            {
                _text.Append(Name(path[i]));
                if (i > 0) _text.Append(" – ");
            }

            for (int i = path.Count - 1; i > 0; i--) Add(steps, OpStep.Link(Pointer.Path, path[i], path[i - 1], null));
            Add(steps, OpStep.Note("Follow each node back to the one it was reached from: " + _text + "."));
        }

        void Begin()
        {
            _waiting.Clear();
            _order.Clear();
            for (int i = 0; i <= _count; i++)
            {
                _seen[i] = false;
                _distance[i] = Unreached;
                _parent[i] = 0;
            }
        }

        /// <summary>The live edge between two nodes, or -1.</summary>
        int Live(int a, int b)
        {
            int edge = EdgeBetween(a, b);
            return edge >= 0 && _on[edge] ? edge : -1;
        }

        OpStep Waiting(int[] distance)
        {
            _text.Length = 0;
            for (int i = 0; i < _waiting.Count; i++)
            {
                if (i > 0) _text.Append(' ');
                _text.Append(Name(_waiting[i]));
                if (distance != null) _text.Append(':').Append(distance[_waiting[i]]);
            }

            return OpStep.Frontier(_text.ToString(), null);
        }

        string OrderText()
        {
            _text.Length = 0;
            for (int i = 0; i < _order.Count; i++)
            {
                if (i > 0) _text.Append(", ");
                _text.Append(Name(_order[i]));
            }

            return _text.ToString();
        }

        static void Add(List<OpStep> steps, OpStep step)
        {
            if (steps != null) steps.Add(step);
        }
    }
}
