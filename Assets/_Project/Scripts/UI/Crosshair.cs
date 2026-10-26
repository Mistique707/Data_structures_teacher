using Pivot.Interaction;
using Pivot.Utils;
using UnityEngine;
using UnityEngine.UI;

namespace Pivot.UI
{
    /// <summary>
    /// Where the mouse ray is pointing, and whether it can grab what it is on.
    ///
    /// Three states, read straight off the interactor, and each changes shape as well as
    /// colour so it reads without colour vision:
    ///
    ///   - idle: a dot. Nothing grabbable under it.
    ///   - over something grabbable: four ticks open around the dot, a target.
    ///   - holding: the ticks turn forty-five degrees and close in, a pinch.
    ///
    /// It lives under the desktop rig, so the VR rig simply has none; a controller ray
    /// is its own indicator. Nothing here asks which rig is running. The graphics are
    /// only touched when the state changes, so a steady frame costs a comparison.
    /// </summary>
    public sealed class Crosshair : MonoBehaviour
    {
        public enum State
        {
            Hidden,
            Idle,
            Hover,
            Holding
        }

        [SerializeField] MouseRayInteractor _interactor;
        [SerializeField] DesktopLocomotion _cursorOwner;
        [SerializeField] ThemeSO _theme;

        [Header("Parts")]
        [SerializeField] Graphic _dot;
        [SerializeField] RectTransform _arms;
        [SerializeField] Graphic[] _ticks = new Graphic[4];

        [Header("Shape, in reference pixels")]
        [SerializeField] float _hoverGap = 13f;
        [SerializeField] float _holdGap = 6f;
        [SerializeField] Vector2 _tickSize = new Vector2(3f, 9f);

        State _state = (State)(-1);

        public State Current
        {
            get { return _state; }
        }

        void LateUpdate()
        {
            Apply(Read());
        }

        State Read()
        {
            if (_interactor == null || !_interactor.isActiveAndEnabled) return State.Hidden;

            // With the cursor free the ray follows the pointer, not the screen centre, so
            // a mark in the middle would be pointing at the wrong thing.
            if (_cursorOwner != null && !_cursorOwner.Captured) return State.Hidden;

            if (_interactor.hasSelection) return State.Holding;
            if (_interactor.hasHover) return State.Hover;
            return State.Idle;
        }

        void Apply(State state)
        {
            if (state == _state) return;
            _state = state;

            bool visible = state != State.Hidden;
            bool ticks = state == State.Hover || state == State.Holding;

            if (_dot != null) _dot.enabled = visible && state != State.Holding;

            Color colour = Color.white;
            if (_theme != null)
            {
                colour = state == State.Hover ? _theme.Held
                       : state == State.Holding ? _theme.ValidDrop
                       : _theme.Reticle;
            }
            if (_dot != null) _dot.color = colour;

            float gap = state == State.Holding ? _holdGap : _hoverGap;
            if (_arms != null) _arms.localRotation = Quaternion.Euler(0f, 0f, state == State.Holding ? 45f : 0f);

            for (int i = 0; i < _ticks.Length; i++)
            {
                Graphic tick = _ticks[i];
                if (tick == null) continue;

                tick.enabled = ticks;
                tick.color = colour;

                // Up, right, down, left: each tick points at the centre from its side.
                float angle = i * 90f;
                RectTransform rect = tick.rectTransform;
                rect.localRotation = Quaternion.Euler(0f, 0f, -angle);
                rect.anchoredPosition = Quaternion.Euler(0f, 0f, -angle) *
                                        new Vector3(0f, gap + _tickSize.y * 0.5f, 0f);
                rect.sizeDelta = _tickSize;
            }
        }

#if UNITY_EDITOR
        public void EditorBind(MouseRayInteractor interactor, DesktopLocomotion cursorOwner, ThemeSO theme,
            Graphic dot, RectTransform arms, Graphic[] ticks)
        {
            _interactor = interactor;
            _cursorOwner = cursorOwner;
            _theme = theme;
            _dot = dot;
            _arms = arms;
            _ticks = ticks;
        }
#endif
    }
}
