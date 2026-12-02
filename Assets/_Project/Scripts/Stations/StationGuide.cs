using Pivot.Interaction;
using Pivot.Utils;
using UnityEngine;

namespace Pivot.Stations
{
    /// <summary>
    /// Takes the viewer from one station to the next along the lab: the Next Station action
    /// on desktop, or the button of the same name on every station's board, which is how a
    /// headset gets there. "Next" counts from whichever station is nearest, so walking
    /// somewhere by hand and then pressing it still goes on to the right one.
    /// </summary>
    public sealed class StationGuide : MonoBehaviour
    {
        [Tooltip("Where to stand at each station, in the order Next visits them.")]
        [SerializeField] Transform[] _stands = new Transform[0];

        [Tooltip("What to look at from each stand.")]
        [SerializeField] Transform[] _focus = new Transform[0];

        public int Count
        {
            get { return _stands.Length; }
        }

        void Update()
        {
            PivotActions actions = PivotActions.Instance;
            if (actions == null) return;
            if (actions.NextStation != null && actions.NextStation.WasPressedThisFrame()) Next();
            if (actions.ToggleMode != null && actions.ToggleMode.WasPressedThisFrame()) Station.SetByHand(!Station.ByHand);
            if (actions.Title != null && actions.Title.WasPressedThisFrame()) Home();
        }

        public void Next()
        {
            if (_stands.Length > 0) Go((Nearest() + 1) % _stands.Length);
        }

        /// <summary>Back to the last stop, which is the title.</summary>
        public void Home()
        {
            if (_stands.Length > 0) Go(_stands.Length - 1);
        }

        /// <summary>The station at a stop, or null for a stop that has none (the tree, the title).</summary>
        public Station StationAt(int index)
        {
            if (index < 0 || index >= _stands.Length || _stands[index] == null) return null;
            Transform stop = _stands[index].parent;
            return stop != null ? stop.GetComponent<Station>() : null;
        }

        /// <summary>The name shown for a stop.</summary>
        public string NameAt(int index)
        {
            Station station = StationAt(index);
            if (station != null) return station.Title;
            if (index == _stands.Length - 1) return "Title";
            return index == 0 ? "Binary search tree" : "";
        }

        public void Go(int index)
        {
            if (Place(index)) AudioService.Fire(Sfx.Whoosh);
        }

        /// <summary>Puts the viewer at a stop without a sound, as at the start of a session.</summary>
        public bool Place(int index)
        {
            RigManager rig = RigManager.Instance;
            if (rig == null || index < 0 || index >= _stands.Length || _stands[index] == null) return false;

            Transform focus = index < _focus.Length && _focus[index] != null ? _focus[index] : _stands[index];
            rig.Travel(_stands[index].position, focus.position);
            return true;
        }

        /// <summary>The station whose stand is closest to the viewer, across the floor.</summary>
        public int Nearest()
        {
            RigManager rig = RigManager.Instance;
            Transform viewer = rig != null ? rig.Viewer : null;
            if (viewer == null) return 0;

            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < _stands.Length; i++)
            {
                if (_stands[i] == null) continue;
                Vector3 delta = _stands[i].position - viewer.position;
                delta.y = 0f;
                if (delta.sqrMagnitude < bestDistance)
                {
                    bestDistance = delta.sqrMagnitude;
                    best = i;
                }
            }

            return best;
        }

#if UNITY_EDITOR
        public void EditorBind(Transform[] stands, Transform[] focus)
        {
            _stands = stands;
            _focus = focus;
        }
#endif
    }
}
