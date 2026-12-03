using System.Collections.Generic;
using Pivot.Core;
using Pivot.Structures;
using UnityEngine;

namespace Pivot.Stations
{
    /// <summary>
    /// A hash table with no chains: every key lives in the one array. The home marker
    /// shows where a key starts; each taken slot it meets lights up as it probes along;
    /// a deleted key leaves a grey "deleted" tombstone that searches must step past.
    ///
    /// By hand, the learner puts a new key where probing would: home slot first, then the
    /// next along, wrapping at the end.
    /// </summary>
    public sealed class ProbingStation : Station
    {
        [Header("Table")]
        [Tooltip("One per slot, slot 0 first, authored in the scene as a row.")]
        [SerializeField] CellView[] _cells = new CellView[0];

        [SerializeField] MarkerView _home;
        [SerializeField] Color _tombstoneColour = new Color(0.36f, 0.38f, 0.48f);
        [SerializeField] int[] _start = { 9, 15 };

        ProbingModel _model;
        readonly Dictionary<int, int> _slotOf = new Dictionary<int, int>(16);
        int _newId;
        int _newKey;
        int _newSlot;
        string _searching;
        int _searchKey;
        bool _quiet;

        public ProbingModel Model
        {
            get { return _model; }
        }

        public CellView Cell(int slot)
        {
            return _cells[slot];
        }

        public MarkerView Home
        {
            get { return _home; }
        }

        public Vector3 Slot(int slot)
        {
            return _cells[slot].transform.localPosition;
        }

        protected override void Awake()
        {
            base.Awake();
            _model = new ProbingModel(_cells.Length, _start);
            for (int i = 0; i < _cells.Length; i++) _cells[i].Show(i, _cells[i].transform.localPosition, Plain);
            if (_home != null) _home.Hide();
        }

        Color Plain
        {
            get { return _theme != null ? _theme.EmptySlot : Color.grey; }
        }

        // ------------------------------------------------------------- buttons

        public void Insert22() { Insert(22); }
        public void Insert42() { Insert(42); }
        public void Insert32() { Insert(32); }
        public void Insert19() { Insert(19); }
        public void Search32() { Search(32); }
        public void Search52() { Search(52); }

        public void Delete42()
        {
            Run("delete(42)", () =>
            {
                _searching = "Probing checks slot after slot from 42's home until it finds 42.";
                _searchKey = 42;
                _model.Delete(42, Steps);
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

        public void ResetTable()
        {
            Run("Start again", () =>
            {
                _model.Reset();
                Steps.Add(OpStep.Note("Back to the starting keys, " + string.Join(" and ", _start) + "."));
                Steps.Add(OpStep.Settle());
            });
        }

        /// <summary>The show: three keys with one home, a delete that leaves a tombstone, a search past it, and a wrap.</summary>
        public void Demo()
        {
            Sequence(() =>
            {
                ResetTable();
                Insert22();
                Insert42();
                Insert32();
                Delete42();
                Search32();
                Insert19();
            });
        }

        void Insert(int key)
        {
            Run("insert(" + key + ")", () =>
            {
                _model.Insert(key, Steps);
                for (int i = 0; i < Steps.Count; i++)
                {
                    if (Steps[i].Kind != OpKind.Create) continue;
                    _newId = Steps[i].A;
                    _newSlot = Steps[i].B;
                    _newKey = key;
                }
            });
        }

        void Search(int key)
        {
            Run("search(" + key + ")", () =>
            {
                _searching = "Probing checks slot after slot until it finds " + key + ", or reaches an empty slot.";
                _searchKey = key;
                _model.Search(key, Steps);
            });
        }

        // ------------------------------------------------------------- by hand

        protected override void Starting()
        {
            _newId = 0;
            _searching = null;
            _quiet = false;
        }

        protected override bool AsTask(OpStep step, out HandTask task)
        {
            task = default(HandTask);
            switch (step.Kind)
            {
                case OpKind.Marker:
                    if (step.B < 0 || _newId == 0 || ElementOf(_newId) != null) return false;
                    task = HandTask.Move(_newId, _newSlot,
                        "Drag " + Key(_newKey) + " into the " + Key("first free slot") + ", starting at its home, slot " +
                        Key(_model.Home(_newKey)) + ".",
                        "Home is " + _newKey + " mod " + _model.Size + ". If a slot is taken, try the next one, wrapping round " +
                        "at the end. Grey deleted slots count as free.");
                    return true;

                case OpKind.Visit:
                case OpKind.Found:
                    if (_searching == null) return false;
                    task = HandTask.Pick(step.A, "Grab the " + Key("next key") + " the search checks, starting at slot " +
                                                 Key(_model.Home(_searchKey)) + ".", _searching);
                    return true;

                case OpKind.Remove:
                    if (_quiet) return false;
                    task = HandTask.Move(step.A, OutTarget, "Found it. Drag " + Key(_searchKey) + " into the " + Key("bin") + ".",
                        "A grey tombstone stays behind, so later searches know to keep going past it.");
                    return true;
            }

            return false;
        }

        protected override void Prepare(OpStep step, HandTask task)
        {
            if (step.Kind == OpKind.Marker && task.Element == _newId && ElementOf(_newId) == null)
            {
                Spawn(_newId, _newKey, TrayPoint);
                return;
            }

            base.Prepare(step, task);
        }

        protected override int Target(Vector3 local)
        {
            for (int i = 0; i < _cells.Length; i++)
            {
                Vector3 at = Slot(i);
                if (Mathf.Abs(at.x - local.x) < 0.18f && Mathf.Abs(at.y - local.y) < 0.3f) return i;
            }

            return NoTarget;
        }

        // ---------------------------------------------------------------- view

        protected override void Build()
        {
            for (int slot = 0; slot < _model.Size; slot++)
            {
                int id = _model.IdAt(slot);
                if (id == 0) continue;
                Spawn(id, _model.KeyAt(slot), Slot(slot));
                _slotOf[id] = slot;
            }
        }

        protected override void Apply(OpStep step)
        {
            switch (step.Kind)
            {
                case OpKind.Marker:
                    if (_home == null) break;
                    if (step.B < 0) _home.Hide();
                    else
                    {
                        _home.SetText("home " + step.B);
                        _home.Point(Slot(step.B) + Vector3.up * 0.34f, !_home.gameObject.activeSelf);
                    }

                    break;

                case OpKind.Create:
                    Spawn(step.A, step.Value, Slot(step.B) + Vector3.up * 0.5f);
                    MoveTo(step.A, Slot(step.B), false);
                    _slotOf[step.A] = step.B;
                    _cells[step.B].SetColour(Plain);
                    _cells[step.B].SetValue(string.Empty);
                    break;

                case OpKind.Remove:
                    _slotOf.Remove(step.A);
                    Despawn(step.A, Vector3.up * 0.5f);
                    break;
            }
        }

        protected override void Settle(bool instant)
        {
            _slotOf.Clear();
            for (int slot = 0; slot < _model.Size; slot++)
            {
                int id = _model.IdAt(slot);
                bool tomb = _model.IsTombstone(slot);
                _cells[slot].SetColour(tomb ? _tombstoneColour : Plain);
                _cells[slot].SetValue(tomb ? "deleted" : string.Empty);
                if (id == 0) continue;

                if (ElementOf(id) == null) Spawn(id, _model.KeyAt(slot), Slot(slot));
                MoveTo(id, Slot(slot), instant);
                _slotOf[id] = slot;
            }

            foreach (int id in new List<int>(Elements.Keys))
            {
                if (!_slotOf.ContainsKey(id)) Despawn(id, Vector3.up * 0.5f);
            }
        }

        protected override string Readout()
        {
            return _model.Count + " keys in " + _model.Size + " slots, " + _model.Tombstones +
                   (_model.Tombstones == 1 ? " tombstone" : " tombstones") + ". Load factor " +
                   (_model.Count / (float)_model.Size).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ".";
        }

#if UNITY_EDITOR
        public void EditorBind(CellView[] cells, MarkerView home)
        {
            _cells = cells;
            _home = home;
        }
#endif
    }
}
