using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Pivot.Core
{
    /// <summary>
    /// A hash map with separate chaining: an array of buckets, each the head of a short
    /// linked chain of key/value entries.
    ///
    /// The hash is deliberately one a person can do in their head: the sum of the key's
    /// character codes, then that sum modulo the number of buckets. That makes the narration
    /// checkable, and it makes collisions obvious: anagrams such as "cat" and "act" sum to
    /// the same number and always land in the same bucket. When the load factor (entries per
    /// bucket) passes 0.75 the table doubles and every entry is rehashed into its new bucket.
    /// </summary>
    public sealed class HashMapModel
    {
        sealed class Entry
        {
            public int Id;
            public string Key;
            public int Value;
            public int Next;
        }

        public const float MaxLoad = 0.75f;

        readonly Dictionary<int, Entry> _entries = new Dictionary<int, Entry>(32);
        readonly List<int> _scratch = new List<int>(32);
        int[] _buckets;
        int _nextId = 1;
        readonly int _initialBuckets;

        public HashMapModel(int buckets)
        {
            _initialBuckets = buckets < 1 ? 1 : buckets;
            _buckets = new int[_initialBuckets];
        }

        public int BucketCount
        {
            get { return _buckets.Length; }
        }

        public int Count
        {
            get { return _entries.Count; }
        }

        public float LoadFactor
        {
            get { return _entries.Count / (float)_buckets.Length; }
        }

        public int BucketHead(int bucket)
        {
            return _buckets[bucket];
        }

        public int NextOf(int id)
        {
            Entry entry;
            return _entries.TryGetValue(id, out entry) ? entry.Next : 0;
        }

        public string KeyOf(int id)
        {
            Entry entry;
            return _entries.TryGetValue(id, out entry) ? entry.Key : null;
        }

        public int ValueOf(int id)
        {
            Entry entry;
            return _entries.TryGetValue(id, out entry) ? entry.Value : 0;
        }

        public bool Contains(int id)
        {
            return _entries.ContainsKey(id);
        }

        /// <summary>The entries of one bucket, in chain order.</summary>
        public void CollectChain(int bucket, List<int> into)
        {
            into.Clear();
            int cursor = _buckets[bucket];
            while (cursor != 0 && into.Count <= _entries.Count)
            {
                into.Add(cursor);
                cursor = _entries[cursor].Next;
            }
        }

        public static int HashOf(string key)
        {
            int sum = 0;
            for (int i = 0; i < key.Length; i++) sum += key[i];
            return sum;
        }

        public int BucketOf(string key)
        {
            return HashOf(key) % _buckets.Length;
        }

        // ------------------------------------------------------------------ operations

        public void Put(string key, int value, List<OpStep> steps)
        {
            Add(steps, OpStep.Note("put(\"" + key + "\", " + value + ")"));
            int bucket = Locate(key, steps);

            int last = 0;
            int cursor = _buckets[bucket];
            while (cursor != 0)
            {
                Entry entry = _entries[cursor];
                if (entry.Key == key)
                {
                    int old = entry.Value;
                    entry.Value = value;
                    Add(steps, OpStep.Update(entry.Id, value,
                        key + " is already here, so its value changes from " + old + " to " + value + "."));
                    Add(steps, OpStep.Settle());
                    return;
                }

                Add(steps, OpStep.Visit(entry.Id, "This entry is " + entry.Key + ", not " + key + ": follow next."));
                last = cursor;
                cursor = entry.Next;
            }

            Entry added = new Entry { Id = _nextId++, Key = key, Value = value };
            _entries[added.Id] = added;
            Add(steps, OpStep.Create(added.Id, bucket, value, key, key + " = " + value + " is a new entry."));

            if (last == 0)
            {
                _buckets[bucket] = added.Id;
                Add(steps, OpStep.Link(Pointer.Bucket, bucket, added.Id, "bucket " + bucket + " starts at " + key + "."));
            }
            else
            {
                _entries[last].Next = added.Id;
                Add(steps, OpStep.Link(Pointer.Next, last, added.Id,
                    _entries[last].Key + ".next = " + key + ": a collision, so the chain grows."));
            }

            if (LoadFactor > MaxLoad) Grow(steps);
            Add(steps, OpStep.Settle());
        }

        public bool Get(string key, List<OpStep> steps, out int value)
        {
            value = 0;
            Add(steps, OpStep.Note("get(\"" + key + "\")"));

            Entry entry = Find(key, Locate(key, steps), steps);
            if (entry == null)
            {
                Add(steps, OpStep.Fail("The chain ended without finding " + key + ", so the map has no such key."));
                return false;
            }

            value = entry.Value;
            Add(steps, OpStep.Found(entry.Id, "Found " + key + ": its value is " + value + "."));
            return true;
        }

        public bool ContainsKey(string key, List<OpStep> steps)
        {
            Add(steps, OpStep.Note("containsKey(\"" + key + "\")"));

            Entry entry = Find(key, Locate(key, steps), steps);
            if (entry == null)
            {
                Add(steps, OpStep.Note("containsKey(\"" + key + "\") = false"));
                return false;
            }

            Add(steps, OpStep.Found(entry.Id, "containsKey(\"" + key + "\") = true"));
            return true;
        }

        public bool Remove(string key, List<OpStep> steps)
        {
            Add(steps, OpStep.Note("remove(\"" + key + "\")"));
            int bucket = Locate(key, steps);

            int before = 0;
            int cursor = _buckets[bucket];
            while (cursor != 0 && _entries[cursor].Key != key)
            {
                Add(steps, OpStep.Visit(cursor, "This entry is " + _entries[cursor].Key + ", not " + key + ": follow next."));
                before = cursor;
                cursor = _entries[cursor].Next;
            }

            if (cursor == 0)
            {
                Add(steps, OpStep.Fail("The chain ended without finding " + key + ", so there is nothing to remove."));
                return false;
            }

            Entry entry = _entries[cursor];
            Add(steps, OpStep.Found(entry.Id, "Found " + key + "."));

            if (before == 0)
            {
                _buckets[bucket] = entry.Next;
                Add(steps, OpStep.Link(Pointer.Bucket, bucket, entry.Next,
                    "bucket " + bucket + " now starts at " + NameOf(entry.Next) + "."));
            }
            else
            {
                _entries[before].Next = entry.Next;
                Add(steps, OpStep.Link(Pointer.Next, before, entry.Next,
                    _entries[before].Key + ".next = " + NameOf(entry.Next)));
            }

            _entries.Remove(entry.Id);
            Add(steps, OpStep.Remove(entry.Id, key + " is unlinked from the chain and gone."));
            Add(steps, OpStep.Settle());
            return true;
        }

        public void Size(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("size() = " + Count + ", in " + BucketCount + " buckets: load factor " +
                                   LoadFactor.ToString("0.00", CultureInfo.InvariantCulture) + "."));
        }

        public void Clear(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("clear() empties every bucket."));
            for (int bucket = 0; bucket < _buckets.Length; bucket++)
            {
                CollectChain(bucket, _scratch);
                for (int i = 0; i < _scratch.Count; i++)
                {
                    Add(steps, OpStep.Remove(_scratch[i], _entries[_scratch[i]].Key + " is gone."));
                }
            }

            _entries.Clear();
            if (_buckets.Length != _initialBuckets)
            {
                _buckets = new int[_initialBuckets];
                Add(steps, OpStep.Resize(_initialBuckets, "Back to " + _initialBuckets + " buckets."));
            }
            else
            {
                for (int i = 0; i < _buckets.Length; i++) _buckets[i] = 0;
            }

            Add(steps, OpStep.Settle());
        }

        // ---------------------------------------------------------------- internals

        /// <summary>Works out a key's bucket, showing the arithmetic.</summary>
        int Locate(string key, List<OpStep> steps)
        {
            int hash = HashOf(key);
            int bucket = hash % _buckets.Length;

            if (steps != null)
            {
                StringBuilder sum = new StringBuilder();
                for (int i = 0; i < key.Length; i++)
                {
                    if (i > 0) sum.Append(" + ");
                    sum.Append((int)key[i]);
                }

                steps.Add(OpStep.Note("hash(\"" + key + "\") = " + sum + " = " + hash));
                steps.Add(OpStep.Marker(Pointer.Bucket, bucket,
                    hash + " mod " + _buckets.Length + " = " + bucket + ", so " + key + " belongs in bucket " + bucket + "."));
            }

            return bucket;
        }

        Entry Find(string key, int bucket, List<OpStep> steps)
        {
            int cursor = _buckets[bucket];
            while (cursor != 0)
            {
                Entry entry = _entries[cursor];
                if (entry.Key == key) return entry;

                Add(steps, OpStep.Visit(entry.Id, "This entry is " + entry.Key + ", not " + key + ": follow next."));
                cursor = entry.Next;
            }

            return null;
        }

        /// <summary>Doubles the buckets and rehashes every entry into its new home.</summary>
        void Grow(List<OpStep> steps)
        {
            int grown = _buckets.Length * 2;
            Add(steps, OpStep.Note("Load factor " + Count + " / " + _buckets.Length + " = " + LoadFactor.ToString("0.00", CultureInfo.InvariantCulture) +
                                   " is over " + MaxLoad.ToString("0.00", CultureInfo.InvariantCulture) + ", so the table doubles to " + grown +
                                   " buckets and every entry is hashed again."));

            _scratch.Clear();
            for (int bucket = 0; bucket < _buckets.Length; bucket++)
            {
                int cursor = _buckets[bucket];
                while (cursor != 0)
                {
                    _scratch.Add(cursor);
                    cursor = _entries[cursor].Next;
                }
            }

            _buckets = new int[grown];
            Add(steps, OpStep.Resize(grown, grown + " buckets."));

            for (int i = 0; i < _scratch.Count; i++)
            {
                Entry entry = _entries[_scratch[i]];
                entry.Next = 0;

                int bucket = HashOf(entry.Key) % grown;
                if (_buckets[bucket] == 0) _buckets[bucket] = entry.Id;
                else
                {
                    int last = _buckets[bucket];
                    while (_entries[last].Next != 0) last = _entries[last].Next;
                    _entries[last].Next = entry.Id;
                }

                Add(steps, OpStep.Place(entry.Id, bucket,
                    entry.Key + ": " + HashOf(entry.Key) + " mod " + grown + " = " + bucket + "."));
            }
        }

        string NameOf(int id)
        {
            return id == 0 ? "null" : _entries[id].Key;
        }

        static void Add(List<OpStep> steps, OpStep step)
        {
            if (steps != null) steps.Add(step);
        }
    }
}
