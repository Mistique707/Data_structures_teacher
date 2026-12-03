using System.Collections.Generic;
using Pivot.Core;
using Pivot.Structures;
using Pivot.Utils;
using UnityEngine;

namespace Pivot.Stations
{
    /// <summary>
    /// The hash map: a row of buckets with each bucket's chain of entries hanging under it.
    /// A key's bucket is worked out on the board as arithmetic, a marker drops onto that
    /// bucket, and the chain is walked from there. Two keys that land in the same bucket
    /// share its chain, which is a collision made visible. When the load factor passes 0.75
    /// the row doubles and every entry is lifted off and hashed into its new home, one at a
    /// time.
    /// </summary>
    public sealed class HashMapStation : Station
    {
        [Header("Hash map")]
        [Tooltip("Enough buckets for the table at its largest, authored in the scene.")]
        [SerializeField] CellView[] _cells = new CellView[0];
        [SerializeField] MarkerView _bucketMarker;
        [SerializeField] int _buckets = 4;
        [SerializeField] float _spacing = 0.46f;
        [SerializeField] float _rowGap = 0.3f;

        const float CellHalf = 0.15f;
        const float EntryHalf = 0.09f;

        HashMapModel _model;
        int _shown;

        // Every reference is keyed by where it starts: an entry's id for its next, or
        // -(bucket + 1) for a bucket's first entry.
        readonly Dictionary<int, ArrowView> _out = new Dictionary<int, ArrowView>(16);
        readonly Dictionary<int, int> _drawnBucket = new Dictionary<int, int>(16);
        readonly List<int> _chain = new List<int>(16);
        readonly List<int> _scratch = new List<int>(16);
        readonly int[] _placed = new int[16];

        public HashMapModel Model
        {
            get { return _model; }
        }

        /// <summary>How many buckets the row is drawing.</summary>
        public int ShownBuckets
        {
            get { return _shown; }
        }

        /// <summary>The arrow out of an entry (its next) or, for -(bucket + 1), out of a bucket.</summary>
        public ArrowView ArrowFrom(int key)
        {
            ArrowView arrow;
            return _out.TryGetValue(key, out arrow) ? arrow : null;
        }

        public static int BucketKey(int bucket)
        {
            return -(bucket + 1);
        }

        protected override void Awake()
        {
            base.Awake();
            _model = new HashMapModel(_buckets);
            for (int i = 0; i < _cells.Length; i++) _cells[i].Hide();
            ShowBuckets(_model.BucketCount, true);
        }

        Color ArrowColour
        {
            get { return _theme != null ? _theme.ComparisonPath : Color.yellow; }
        }

        // ------------------------------------------------------------- buttons

        public void PutCat3() { Put("cat", 3); }
        public void PutDog5() { Put("dog", 5); }
        public void PutAct1() { Put("act", 1); }
        public void PutOwl2() { Put("owl", 2); }
        public void PutFox4() { Put("fox", 4); }
        public void PutEmu6() { Put("emu", 6); }
        public void PutCat9() { Put("cat", 9); }

        public void GetAct()
        {
            Run("get(\"act\")", () =>
            {
                int value;
                _model.Get("act", Steps, out value);
            });
        }

        public void GetBee()
        {
            Run("get(\"bee\")", () =>
            {
                int value;
                _model.Get("bee", Steps, out value);
            });
        }

        public void RemoveDog()
        {
            Run("remove(\"dog\")", () => _model.Remove("dog", Steps));
        }

        public void ContainsOwl()
        {
            Run("containsKey(\"owl\")", () => _model.ContainsKey("owl", Steps));
        }

        public void Size()
        {
            Run("size()", () => _model.Size(Steps));
        }

        public void Clear()
        {
            Run("clear()", () =>
            {
                _quiet = true;
                _model.Clear(Steps);
            });
        }

        /// <summary>
        /// The show: three keys, two of which collide, then a fourth that pushes the load
        /// factor over the limit so the table grows and rehashes, then a lookup and a remove.
        /// </summary>
        public void Demo()
        {
            Sequence(() =>
            {
                Clear();
                PutCat3();
                PutAct1();
                PutDog5();
                PutOwl2();
                GetAct();
                RemoveDog();
            });
        }

        void Put(string key, int value)
        {
            Run("put(\"" + key + "\", " + value + ")", () =>
            {
                _model.Put(key, value, Steps);

                // A put that adds an entry: by hand, the learner hashes it into its bucket.
                for (int i = 0; i < Steps.Count; i++)
                {
                    if (Steps[i].Kind != OpKind.Create) continue;
                    _newId = Steps[i].A;
                    _newKey = key;
                    _newValue = value;
                }
            });
        }

        // ------------------------------------------------------------- by hand

        int _newId;
        string _newKey;
        int _newValue;
        bool _quiet;

        protected override void Starting()
        {
            _newId = 0;
            _quiet = false;
        }

        protected override bool AsTask(OpStep step, out HandTask task)
        {
            task = default(HandTask);
            switch (step.Kind)
            {
                case OpKind.Marker:
                {
                    if (step.Pointer != Pointer.Bucket || _newId == 0 || ElementOf(_newId) != null) return false;
                    int hash = HashMapModel.HashOf(_newKey);
                    task = HandTask.Move(_newId, step.B,
                        "Drag " + Key(_newKey + " = " + _newValue) + " into bucket " + Key(hash + " mod " + _shown) + ".",
                        "Each entry goes in bucket (hash mod number of buckets). hash(\"" + _newKey + "\") is " + hash +
                        " and there are " + _shown + " buckets: work out the remainder.");
                    return true;
                }

                case OpKind.Place:
                {
                    string key = _model.KeyOf(step.A);
                    int hash = HashMapModel.HashOf(key);
                    task = HandTask.Move(step.A, step.B,
                        "Drag " + Key(key) + " into its new bucket: " + Key(hash + " mod " + _shown) + ".",
                        "The table just doubled, so every entry is hashed again to find its bucket in the bigger table.");
                    return true;
                }

                case OpKind.Remove:
                    if (_quiet) return false;
                    task = HandTask.Move(step.A, OutTarget, "Drag " + Key(_model.KeyOf(step.A)) + " into the " + Key("bin") + ".",
                        "Its chain now skips over it, so it can be removed.");
                    return true;
            }

            return false;
        }

        protected override void Prepare(OpStep step, HandTask task)
        {
            if (step.Kind == OpKind.Marker && task.Element == _newId && ElementOf(_newId) == null)
            {
                SpawnEntry(_newId, _newKey, _newValue, TrayPoint);
                return;
            }

            base.Prepare(step, task);
        }

        protected override int Target(Vector3 local)
        {
            if (local.y > 0.45f || local.y < -1.8f) return NoTarget;
            for (int b = 0; b < _shown; b++)
            {
                if (Mathf.Abs(BucketAt(b, _shown).x - local.x) < _spacing * 0.5f) return b;
            }

            return NoTarget;
        }

        // ---------------------------------------------------------------- view

        public Vector3 BucketAt(int bucket, int count)
        {
            return new Vector3((bucket - (count - 1) * 0.5f) * _spacing, 0f, 0f);
        }

        Vector3 EntryAt(int bucket, int depth, int count)
        {
            return BucketAt(bucket, count) + Vector3.down * (_rowGap * (depth + 1));
        }

        void ShowBuckets(int count, bool instant)
        {
            count = Mathf.Min(count, _cells.Length);
            Color colour = _theme != null ? _theme.EmptySlot : Color.grey;

            for (int i = 0; i < _cells.Length; i++)
            {
                if (i >= count)
                {
                    _cells[i].Hide();
                    continue;
                }

                bool fresh = !_cells[i].gameObject.activeSelf;
                Vector3 at = BucketAt(i, count);
                if (fresh || instant)
                {
                    _cells[i].Show(i, at, colour);
                    if (fresh && !instant && _theme != null)
                    {
                        Transform cell = _cells[i].transform;
                        Tweens.Punch(cell, Vector3.one, _theme.SpawnPunch, _theme.PopDuration, _theme.Pop,
                            () => Tweens.ScaleTo(cell, Vector3.one, 0.12f, null));
                    }
                }
                else
                {
                    Tweens.Move(_cells[i].transform, at, _theme != null ? _theme.ReflowDuration : 0.4f,
                        _theme != null ? _theme.Reflow : null, null, true);
                }
            }

            _shown = count;
        }

        static TweenRunner Tweens
        {
            get { return TweenRunner.Instance; }
        }

        void SpawnEntry(int id, string key, int value, Vector3 at)
        {
            Spawn(id, value, at).SetText(key + " = " + value);
        }

        int DrawnDepth(int bucket)
        {
            int depth = 0;
            foreach (KeyValuePair<int, int> pair in _drawnBucket)
            {
                if (pair.Value == bucket && Elements.ContainsKey(pair.Key)) depth++;
            }

            return depth;
        }

        protected override void Build()
        {
            for (int b = 0; b < _model.BucketCount; b++)
            {
                _model.CollectChain(b, _chain);
                for (int i = 0; i < _chain.Count; i++)
                {
                    int id = _chain[i];
                    SpawnEntry(id, _model.KeyOf(id), _model.ValueOf(id), EntryAt(b, i, _shown));
                }
            }
        }

        protected override void Apply(OpStep step)
        {
            switch (step.Kind)
            {
                case OpKind.Marker:
                    PointBucket(step.B, false);
                    break;

                case OpKind.Create:
                {
                    // Lowered in from above its bucket, to the end of that bucket's chain.
                    int depth = DrawnDepth(step.B);
                    SpawnEntry(step.A, step.Key, step.Value, BucketAt(step.B, _shown) + Vector3.up * 0.55f);
                    MoveTo(step.A, EntryAt(step.B, depth, _shown), false);
                    _drawnBucket[step.A] = step.B;
                    break;
                }

                case OpKind.Update:
                {
                    NodeView view;
                    if (!Elements.TryGetValue(step.A, out view)) break;
                    view.SetText(_model.KeyOf(step.A) + " = " + step.Value);
                    Pulse(view);

                    break;
                }

                case OpKind.Link:
                    Match(step.Pointer == Pointer.Bucket ? BucketKey(step.A) : step.A, step.B, true);
                    break;

                case OpKind.Remove:
                    Forget(step.A);
                    break;

                case OpKind.Resize:
                    Rehash(step.B);
                    break;

                case OpKind.Place:
                    Place(step.A, step.B);
                    break;
            }
        }

        /// <summary>
        /// The row grows (or shrinks back), and every entry is lifted off its chain into a
        /// line above the row to wait for its new bucket.
        /// </summary>
        void Rehash(int buckets)
        {
            foreach (int key in new List<int>(_out.Keys)) Drop(key);
            ShowBuckets(buckets, false);
            for (int i = 0; i < _placed.Length; i++) _placed[i] = 0;

            _scratch.Clear();
            foreach (KeyValuePair<int, NodeView> pair in Elements) _scratch.Add(pair.Key);
            for (int i = 0; i < _scratch.Count; i++)
            {
                MoveTo(_scratch[i], new Vector3((i - (_scratch.Count - 1) * 0.5f) * _spacing, 0.85f, 0f), false);
                _drawnBucket.Remove(_scratch[i]);
            }

            if (_bucketMarker != null) _bucketMarker.Hide();
        }

        /// <summary>One entry hashed into its new bucket during a rehash.</summary>
        void Place(int id, int bucket)
        {
            NodeView view;
            if (!Elements.TryGetValue(id, out view) || bucket >= _placed.Length) return;

            int depth = _placed[bucket]++;
            MoveTo(id, EntryAt(bucket, depth, _shown), false);
            PointBucket(bucket, false);

            // Hung on the end of the chain as rebuilt so far.
            int source = BucketKey(bucket);
            foreach (KeyValuePair<int, int> pair in _drawnBucket)
            {
                if (pair.Value == bucket && !_out.ContainsKey(pair.Key)) source = pair.Key;
            }

            _drawnBucket[id] = bucket;
            Match(source, id, true);
        }

        void Forget(int id)
        {
            Drop(id);
            _drawnBucket.Remove(id);
            Despawn(id, Vector3.down * 0.4f);
        }

        Transform SourceOf(int key)
        {
            if (key < 0)
            {
                int bucket = -key - 1;
                return bucket < _cells.Length ? _cells[bucket].transform : null;
            }

            NodeView view;
            return Elements.TryGetValue(key, out view) ? view.transform : null;
        }

        /// <summary>Makes the reference starting at <paramref name="key"/> point at entry <paramref name="to"/>, or nowhere.</summary>
        void Match(int key, int to, bool swing)
        {
            NodeView target = null;
            if (to == 0 || !Elements.TryGetValue(to, out target))
            {
                Drop(key);
                return;
            }

            ArrowView arrow;
            _out.TryGetValue(key, out arrow);
            Transform tip = target.transform;
            if (arrow == null)
            {
                Transform from = SourceOf(key);
                if (from == null) return;
                _out[key] = RentArrow(from, tip, Vector3.zero, key < 0 ? CellHalf : EntryHalf, EntryHalf, ArrowColour);
            }
            else if (arrow.To != tip)
            {
                arrow.Retarget(tip, EntryHalf, swing ? Beat * 0.8f : 0.01f);
            }
        }

        void Drop(int key)
        {
            ArrowView arrow;
            if (!_out.TryGetValue(key, out arrow)) return;
            _out.Remove(key);
            ReturnArrow(arrow);
        }

        void PointBucket(int bucket, bool instant)
        {
            if (_bucketMarker == null) return;
            _bucketMarker.SetText("bucket " + bucket);
            _bucketMarker.Aim(Vector3.down);
            _bucketMarker.Point(BucketAt(bucket, _shown) + Vector3.up * 0.42f, instant);
        }

        protected override void Settle(bool instant)
        {
            if (_shown != _model.BucketCount) ShowBuckets(_model.BucketCount, instant);

            foreach (int id in new List<int>(Elements.Keys))
            {
                if (!_model.Contains(id)) Forget(id);
            }

            _drawnBucket.Clear();
            for (int b = 0; b < _model.BucketCount; b++)
            {
                _model.CollectChain(b, _chain);
                int source = BucketKey(b);
                for (int i = 0; i < _chain.Count; i++)
                {
                    int id = _chain[i];
                    if (!Elements.ContainsKey(id)) SpawnEntry(id, _model.KeyOf(id), _model.ValueOf(id), EntryAt(b, i, _shown));
                    else Elements[id].SetText(_model.KeyOf(id) + " = " + _model.ValueOf(id));

                    MoveTo(id, EntryAt(b, i, _shown), instant);
                    _drawnBucket[id] = b;
                    Match(source, id, !instant);
                    source = id;
                }

                Match(source, 0, false);
            }

            // References out of buckets no longer drawn, or out of entries now gone.
            foreach (int key in new List<int>(_out.Keys))
            {
                if (key < 0 ? -key - 1 >= _model.BucketCount : !_model.Contains(key)) Drop(key);
            }

            if (_bucketMarker != null && instant) _bucketMarker.Hide();
        }

        protected override string Readout()
        {
            return _model.Count + " entries in " + _model.BucketCount + " buckets    load factor " +
                   _model.LoadFactor.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        }

#if UNITY_EDITOR
        public void EditorBind(CellView[] cells, MarkerView bucketMarker)
        {
            _cells = cells;
            _bucketMarker = bucketMarker;
        }
#endif
    }
}
