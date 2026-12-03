namespace Pivot.Core
{
    /// <summary>Which reference an <see cref="OpKind.Link"/> or <see cref="OpKind.Marker"/> step changes.</summary>
    public enum Pointer
    {
        None,
        Next,
        Prev,
        Head,
        Tail,
        Bucket,
        Top,
        Front,
        Rear,
        Low,
        Mid,
        High,
        Path
    }

    /// <summary>
    /// One beat of an operation on one of the lab's structures. The models emit
    /// these as they work, describing what actually changes — which slot an item lands in,
    /// which reference is re-pointed and to what — so the view can show how the operation
    /// works rather than only the state it leaves behind.
    /// </summary>
    public enum OpKind
    {
        /// <summary>Narration only.</summary>
        Note,

        /// <summary>The walk has reached element A.</summary>
        Visit,

        /// <summary>Element A is the one asked for.</summary>
        Found,

        /// <summary>The operation cannot be done. The caption says why, and nothing changed.</summary>
        Fail,

        /// <summary>Element A appears holding Value (and Key, for a map), in slot or bucket B.</summary>
        Create,

        /// <summary>Element A's value becomes Value.</summary>
        Update,

        /// <summary>Element A leaves the structure.</summary>
        Remove,

        /// <summary>
        /// A reference is re-pointed. For Next and Prev, element A's reference now points at
        /// element B. For Head and Tail, the list's own reference now points at element B.
        /// For Bucket, bucket A now starts at element B. In every case B = 0 is null.
        /// </summary>
        Link,

        /// <summary>The Top, Front, Rear, Low, Mid or High index now marks slot B; -1 marks none.</summary>
        Marker,

        /// <summary>
        /// Element A now sits in slot or bucket B. For a divide-and-conquer sort, Value is how
        /// deep in the splitting it sits: 0 is the whole array, 1 a half, and so on.
        /// </summary>
        Place,

        /// <summary>The number of buckets becomes B.</summary>
        Resize,

        /// <summary>Elements A and B trade slots.</summary>
        Swap,

        /// <summary>Elements A and B are compared. Nothing moves.</summary>
        Compare,

        /// <summary>
        /// What waits to be visited (a queue, a stack or a priority queue) now holds Key: its
        /// items, front first, separated by spaces. Empty when nothing waits.
        /// </summary>
        Frontier,

        /// <summary>The operation is over; the view settles onto the model's final state.</summary>
        Settle
    }

    public readonly struct OpStep
    {
        public readonly OpKind Kind;
        public readonly int A;
        public readonly int B;
        public readonly Pointer Pointer;
        public readonly int Value;
        public readonly string Key;
        public readonly string Caption;

        public OpStep(OpKind kind, int a, int b, Pointer pointer, int value, string key, string caption)
        {
            Kind = kind;
            A = a;
            B = b;
            Pointer = pointer;
            Value = value;
            Key = key;
            Caption = caption;
        }

        public static OpStep Note(string caption)
        {
            return new OpStep(OpKind.Note, 0, 0, Pointer.None, 0, null, caption);
        }

        public static OpStep Fail(string caption)
        {
            return new OpStep(OpKind.Fail, 0, 0, Pointer.None, 0, null, caption);
        }

        public static OpStep Visit(int id, string caption)
        {
            return new OpStep(OpKind.Visit, id, 0, Pointer.None, 0, null, caption);
        }

        public static OpStep Found(int id, string caption)
        {
            return new OpStep(OpKind.Found, id, 0, Pointer.None, 0, null, caption);
        }

        public static OpStep Create(int id, int slot, int value, string key, string caption)
        {
            return new OpStep(OpKind.Create, id, slot, Pointer.None, value, key, caption);
        }

        public static OpStep Update(int id, int value, string caption)
        {
            return new OpStep(OpKind.Update, id, 0, Pointer.None, value, null, caption);
        }

        public static OpStep Remove(int id, string caption)
        {
            return new OpStep(OpKind.Remove, id, 0, Pointer.None, 0, null, caption);
        }

        public static OpStep Link(Pointer pointer, int from, int to, string caption)
        {
            return new OpStep(OpKind.Link, from, to, pointer, 0, null, caption);
        }

        public static OpStep Marker(Pointer pointer, int slot, string caption)
        {
            return new OpStep(OpKind.Marker, 0, slot, pointer, 0, null, caption);
        }

        public static OpStep Place(int id, int slot, string caption)
        {
            return new OpStep(OpKind.Place, id, slot, Pointer.None, 0, null, caption);
        }

        /// <summary>Element A now sits in slot B, as part of the split <paramref name="depth"/> levels down.</summary>
        public static OpStep Place(int id, int slot, int depth, string caption)
        {
            return new OpStep(OpKind.Place, id, slot, Pointer.None, depth, null, caption);
        }

        public static OpStep Swap(int a, int b, string caption)
        {
            return new OpStep(OpKind.Swap, a, b, Pointer.None, 0, null, caption);
        }

        public static OpStep Compare(int a, int b, string caption)
        {
            return new OpStep(OpKind.Compare, a, b, Pointer.None, 0, null, caption);
        }

        public static OpStep Frontier(string items, string caption)
        {
            return new OpStep(OpKind.Frontier, 0, 0, Pointer.None, 0, items, caption);
        }

        public static OpStep Resize(int count, string caption)
        {
            return new OpStep(OpKind.Resize, 0, count, Pointer.None, 0, null, caption);
        }

        public static OpStep Settle()
        {
            return new OpStep(OpKind.Settle, 0, 0, Pointer.None, 0, null, null);
        }
    }
}
