using System.Collections.Generic;

namespace Pivot.Core
{
    /// <summary>
    /// A hash table with open addressing and linear probing: one array, no chains. A key's
    /// home is key mod the table size; if that slot is taken, try the next, wrapping round
    /// at the end.
    ///
    /// Deleting leaves a tombstone rather than an empty slot, because a search stops at an
    /// empty slot: emptying it would hide every key that had probed past it. Inserts may
    /// reuse a tombstone.
    ///
    /// Steps: Marker (Bucket) points at a key's home slot; Visit is a probe that finds the
    /// slot taken by something else; Create puts a key in slot B; Found is the key; Remove
    /// takes it out and leaves a tombstone.
    /// </summary>
    public sealed class ProbingModel
    {
        readonly int[] _keys;
        readonly int[] _ids;
        readonly bool[] _tombstone;
        readonly int[] _start;
        int _nextId = 1;

        public ProbingModel(int size, IReadOnlyList<int> start)
        {
            _keys = new int[size];
            _ids = new int[size];
            _tombstone = new bool[size];
            _start = new int[start.Count];
            for (int i = 0; i < start.Count; i++) _start[i] = start[i];
            Reset();
        }

        public int Size
        {
            get { return _keys.Length; }
        }

        public int Count
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _ids.Length; i++)
                {
                    if (_ids[i] != 0) n++;
                }

                return n;
            }
        }

        public int Tombstones
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _tombstone.Length; i++)
                {
                    if (_tombstone[i]) n++;
                }

                return n;
            }
        }

        public int IdAt(int slot)
        {
            return _ids[slot];
        }

        public int KeyAt(int slot)
        {
            return _keys[slot];
        }

        public bool IsTombstone(int slot)
        {
            return _tombstone[slot];
        }

        public int Home(int key)
        {
            return key % _keys.Length;
        }

        /// <summary>The slot holding a key, or -1.</summary>
        public int SlotOf(int key)
        {
            for (int i = 0; i < _ids.Length; i++)
            {
                if (_ids[i] != 0 && _keys[i] == key) return i;
            }

            return -1;
        }

        /// <summary>Back to the starting keys, inserted in order, without narrating it.</summary>
        public void Reset()
        {
            for (int i = 0; i < _keys.Length; i++)
            {
                _keys[i] = 0;
                _ids[i] = 0;
                _tombstone[i] = false;
            }

            _nextId = 1;
            for (int i = 0; i < _start.Length; i++) Insert(_start[i], null);
        }

        // ------------------------------------------------------------------ operations

        public bool Insert(int key, List<OpStep> steps)
        {
            int home = Home(key);
            Add(steps, OpStep.Note("insert(" + key + ")"));
            Add(steps, OpStep.Marker(Pointer.Bucket, home, key + " mod " + _keys.Length + " = " + home +
                                                           ", so its home is slot " + home + "."));
            if (SlotOf(key) >= 0)
            {
                Add(steps, OpStep.Fail(key + " is already in the table."));
                return false;
            }

            for (int probe = 0; probe < _keys.Length; probe++)
            {
                int slot = (home + probe) % _keys.Length;
                if (_ids[slot] != 0)
                {
                    Add(steps, OpStep.Visit(_ids[slot], "Slot " + slot + " holds " + _keys[slot] + ": taken. Try slot " +
                                                         (slot + 1) % _keys.Length + "."));
                    continue;
                }

                bool reused = _tombstone[slot];
                _ids[slot] = _nextId++;
                _keys[slot] = key;
                _tombstone[slot] = false;
                Add(steps, OpStep.Create(_ids[slot], slot, key, null, reused
                    ? "Slot " + slot + " has a tombstone, which an insert may reuse: " + key + " goes there."
                    : "Slot " + slot + " is free: " + key + " goes there" +
                      (probe == 0 ? ", in its home." : ", " + probe + (probe == 1 ? " step" : " steps") + " from home.")));
                Add(steps, OpStep.Marker(Pointer.Bucket, -1, null));
                Add(steps, OpStep.Settle());
                return true;
            }

            Add(steps, OpStep.Fail("Every slot is taken: the table is full."));
            return false;
        }

        public int Search(int key, List<OpStep> steps)
        {
            int home = Home(key);
            Add(steps, OpStep.Note("search(" + key + "): start at its home and probe until it turns up, or an empty slot " +
                                   "says it is not here."));
            Add(steps, OpStep.Marker(Pointer.Bucket, home, key + " mod " + _keys.Length + " = " + home + "."));
            for (int probe = 0; probe < _keys.Length; probe++)
            {
                int slot = (home + probe) % _keys.Length;
                if (_ids[slot] != 0 && _keys[slot] == key)
                {
                    Add(steps, OpStep.Found(_ids[slot], "Slot " + slot + " holds " + key + ". Found after " + (probe + 1) +
                                                        (probe == 0 ? " probe." : " probes.")));
                    Add(steps, OpStep.Marker(Pointer.Bucket, -1, null));
                    return slot;
                }

                if (_ids[slot] != 0)
                {
                    Add(steps, OpStep.Visit(_ids[slot], "Slot " + slot + " holds " + _keys[slot] + ", not " + key + ": keep probing."));
                    continue;
                }

                if (_tombstone[slot])
                {
                    Add(steps, OpStep.Note("Slot " + slot + " is a tombstone: something was deleted here, so keep probing."));
                    continue;
                }

                Add(steps, OpStep.Marker(Pointer.Bucket, -1, null));
                Add(steps, OpStep.Fail("Slot " + slot + " is empty, so " + key + " is not in the table. " + (probe + 1) +
                                       (probe == 0 ? " probe." : " probes.")));
                return -1;
            }

            Add(steps, OpStep.Marker(Pointer.Bucket, -1, null));
            Add(steps, OpStep.Fail("Probed every slot: " + key + " is not in the table."));
            return -1;
        }

        public bool Delete(int key, List<OpStep> steps)
        {
            Add(steps, OpStep.Note("delete(" + key + "): find it, then leave a tombstone in its place."));
            int slot = Search(key, steps);
            if (slot < 0) return false;

            int id = _ids[slot];
            _ids[slot] = 0;
            _keys[slot] = 0;
            _tombstone[slot] = true;
            Add(steps, OpStep.Remove(id, key + " is gone. Slot " + slot + " keeps a tombstone, so searches for keys " +
                                         "that probed past it still go on past it."));
            Add(steps, OpStep.Settle());
            return true;
        }

        public void Clear(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("clear() empties every slot, tombstones too."));
            for (int i = 0; i < _ids.Length; i++)
            {
                if (_ids[i] != 0) Add(steps, OpStep.Remove(_ids[i], null));
                _ids[i] = 0;
                _keys[i] = 0;
                _tombstone[i] = false;
            }

            Add(steps, OpStep.Settle());
        }

        static void Add(List<OpStep> steps, OpStep step)
        {
            if (steps != null) steps.Add(step);
        }
    }
}
