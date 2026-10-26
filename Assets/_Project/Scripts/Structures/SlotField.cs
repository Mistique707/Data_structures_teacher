using System.Collections.Generic;
using Pivot.Core;
using Pivot.Utils;
using UnityEngine;

namespace Pivot.Structures
{
    /// <summary>
    /// The empty slots of the tree, shown while a value is being carried.
    ///
    /// Every slot is labelled with the interval it accepts, so the lesson is on screen
    /// rather than in a sentence: the labels run left to right without a gap or an
    /// overlap, and exactly one of them contains the carried value. That one is drawn
    /// larger and breathing, so it reads without relying on colour.
    ///
    /// Aiming is measured on the tree's own plane along the line from the viewer through
    /// the carried value, which is what lining it up by eye means on a monitor and in a
    /// headset alike.
    /// </summary>
    public sealed class SlotField : MonoBehaviour
    {
        [SerializeField] TreeLab _lab;
        [SerializeField] SlotView _prefab;
        [SerializeField] ThemeSO _theme;

        [Tooltip("Slots are pooled under this; it is never moved by anything here.")]
        [SerializeField] Transform _root;

        [SerializeField] int _prewarm = 16;

        [Tooltip("How close, in metres on the tree's plane, a value has to be lined up with " +
                 "a slot to count as aimed at it.")]
        [SerializeField] float _aimRadius = 0.13f;

        [Header("Look")]
        [SerializeField, Range(1f, 2.5f)] float _legalSize = 1.6f;
        [SerializeField, Range(1f, 2f)] float _aimedSize = 1.25f;
        [SerializeField, Range(0f, 0.5f)] float _breathe = 0.12f;

        ComponentPool<SlotView> _pool;
        readonly List<EmptySlot> _slots = new List<EmptySlot>(32);
        readonly List<SlotView> _views = new List<SlotView>(32);

        int _value;
        int _legal = -1;
        int _aimed = -1;
        bool _showing;
        Transform _viewer;

        public bool IsShowing
        {
            get { return _showing; }
        }

        public int Count
        {
            get { return _showing ? _slots.Count : 0; }
        }

        /// <summary>Index of the slot the carried value belongs in, or -1.</summary>
        public int LegalIndex
        {
            get { return _legal; }
        }

        public int AimedIndex
        {
            get { return _aimed; }
        }

        public EmptySlot SlotAt(int index)
        {
            return _slots[index];
        }

        public SlotView ViewAt(int index)
        {
            return _views[index];
        }

        void Awake()
        {
            if (_root == null) _root = transform;
            _pool = new ComponentPool<SlotView>(_prefab, _root, _prewarm);
        }

        void OnEnable()
        {
            if (_lab != null) _lab.Changed += OnTreeChanged;
        }

        void OnDisable()
        {
            if (_lab != null) _lab.Changed -= OnTreeChanged;
        }

        void OnTreeChanged()
        {
            if (_showing) Show(_value, _viewer);
        }

        /// <summary>Lays out every empty slot, labelled, with the one that takes this value singled out.</summary>
        public void Show(int value, Transform viewer)
        {
            ReturnViews();

            _value = value;
            _viewer = viewer;
            _showing = true;
            _aimed = -1;
            _legal = -1;

            _lab.CollectSlots(_slots);

            int legalParent;
            ChildSide legalSide;
            bool homeExists = _lab.TryFindSlot(value, out legalParent, out legalSide);

            Color idle = _theme != null ? _theme.EmptySlot : Color.grey;
            Transform space = _lab.View.NodeRoot;
            for (int i = 0; i < _slots.Count; i++)
            {
                EmptySlot slot = _slots[i];
                SlotView view = _pool.Rent();
                view.Show(space.TransformPoint(slot.LocalPosition), Describe(slot.Low, slot.High), idle);
                _views.Add(view);

                if (homeExists && slot.Is(legalParent, legalSide)) _legal = i;
            }

            if (_legal >= 0 && _theme != null) _views[_legal].SetColour(_theme.ValidDrop, 0.35f);
        }

        public void Hide()
        {
            ReturnViews();
            _showing = false;
            _legal = -1;
            _aimed = -1;
        }

        void ReturnViews()
        {
            for (int i = 0; i < _views.Count; i++) _pool.Return(_views[i]);
            _views.Clear();
        }

        /// <summary>
        /// Lines a point up against the slots, as seen from the viewer. Returns the index of
        /// the slot it is aimed at, or -1 when it is not close enough to any of them.
        /// </summary>
        public int Aim(Vector3 worldPoint)
        {
            if (!_showing) return -1;

            Transform space = _lab.View.NodeRoot;
            Vector3 onPlane = worldPoint;

            if (_viewer != null)
            {
                Plane plane = new Plane(space.forward, space.position);
                Ray sight = new Ray(_viewer.position, worldPoint - _viewer.position);
                float distance;
                if (plane.Raycast(sight, out distance)) onPlane = sight.GetPoint(distance);
            }

            Vector3 local = space.InverseTransformPoint(onPlane);

            int best = -1;
            float bestDistance = _aimRadius * _aimRadius;
            for (int i = 0; i < _slots.Count; i++)
            {
                Vector3 at = _slots[i].LocalPosition;
                float dx = at.x - local.x;
                float dy = at.y - local.y;
                float d = dx * dx + dy * dy;
                if (d > bestDistance) continue;

                bestDistance = d;
                best = i;
            }

            _aimed = best;
            return best;
        }

        void LateUpdate()
        {
            if (!_showing) return;

            float pulse = 1f + Mathf.Sin(Time.time * 5f) * _breathe;
            bool hasViewer = _viewer != null;
            Vector3 viewer = hasViewer ? _viewer.position : Vector3.zero;

            for (int i = 0; i < _views.Count; i++)
            {
                float size = 1f;
                if (i == _legal) size = _legalSize * pulse;
                if (i == _aimed) size = Mathf.Max(size, _aimedSize);

                _views[i].SetSize(size);
                if (hasViewer) _views[i].FaceLabel(viewer);
            }
        }

        /// <summary>
        /// The interval in the fewest characters that still say it exactly. Slots sit a
        /// hand's width apart, so "values between 40 and 50" will not fit under one.
        /// </summary>
        public static string Describe(int low, int high)
        {
            bool openBelow = low == int.MinValue;
            bool openAbove = high == int.MaxValue;

            if (openBelow && openAbove) return "any";
            if (openBelow) return "< " + high;
            if (openAbove) return "> " + low;
            return low + "–" + high;
        }

#if UNITY_EDITOR
        public void EditorBind(TreeLab lab, SlotView prefab, ThemeSO theme, Transform root)
        {
            _lab = lab;
            _prefab = prefab;
            _theme = theme;
            _root = root;
        }
#endif
    }
}
