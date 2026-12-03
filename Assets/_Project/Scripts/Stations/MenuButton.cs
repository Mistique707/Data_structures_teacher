using Pivot.Utils;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Pivot.Stations
{
    /// <summary>
    /// A button on a board or a menu page, pressed by selecting it with whichever ray the
    /// rig has: the mouse ray on desktop, a controller ray in a headset. It is a plain XR
    /// interactable with a collider, so nothing here knows which one pressed it, and the
    /// same press works on every rig without a UI event system in between.
    ///
    /// Its face is a UI graphic on a world-space canvas (or, for older boards, a mesh).
    /// It lightens while a ray is on it, dips when pressed, and can show a selected state,
    /// which is how tabs and two-way switches read which option is on.
    ///
    /// What it does is wired in the scene as a persistent event, so a board reads as a
    /// list of operations in the Inspector rather than a switch in code.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class MenuButton : MonoBehaviour
    {
        [SerializeField] UnityEvent _pressed = new UnityEvent();
        [SerializeField] MeshRenderer _face;
        [SerializeField] Graphic _graphic;
        [SerializeField] TMP_Text _label;
        [SerializeField] ThemeSO _theme;

        [Tooltip("The face's colour while selected, for a tab or a switch. Unused by a plain button.")]
        [SerializeField] Color _selectedColour = new Color(0.20f, 0.62f, 0.86f);

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        XRSimpleInteractable _interactable;
        MaterialPropertyBlock _block;
        Vector3 _rest;
        Color _idle;
        bool _hasIdle;
        bool _selected;
        bool _hovered;

        public string Label
        {
            get { return _label != null ? _label.text : null; }
        }

        /// <summary>Changes what the button says, for a button that shows a setting.</summary>
        public void SetLabel(string label)
        {
            if (_label != null && _label.text != label) _label.text = label;
        }

        /// <summary>How many times it has been pressed, by anything.</summary>
        public int Presses { get; private set; }

        /// <summary>True while it shows as the chosen tab or option.</summary>
        public bool Selected
        {
            get { return _selected; }
        }

        void Awake()
        {
            _interactable = GetComponent<XRSimpleInteractable>();
            _rest = transform.localScale;
            KeepIdle();
        }

        /// <summary>
        /// Remembers the face's own colour the first time it is needed. A tab on a page that
        /// starts hidden is selected before it wakes, so reading the colour on waking would
        /// take the selected colour for its resting one, and it would stay lit once deselected.
        /// </summary>
        void KeepIdle()
        {
            if (_hasIdle) return;
            _idle = _graphic != null ? _graphic.color : Color.grey;
            _hasIdle = true;
        }

        void OnEnable()
        {
            _interactable.selectEntered.AddListener(OnSelected);
            _interactable.hoverEntered.AddListener(OnHoverEntered);
            _interactable.hoverExited.AddListener(OnHoverExited);
            _hovered = false;
            Untint();
        }

        void OnDisable()
        {
            _interactable.selectEntered.RemoveListener(OnSelected);
            _interactable.hoverEntered.RemoveListener(OnHoverEntered);
            _interactable.hoverExited.RemoveListener(OnHoverExited);
        }

        void OnSelected(SelectEnterEventArgs args)
        {
            Press();
        }

        void OnHoverEntered(HoverEnterEventArgs args)
        {
            _hovered = true;
            ShowHover();
            AudioService.Fire(Sfx.UIHover);
        }

        void ShowHover()
        {
            Tint(Color.Lerp(Resting(), _theme != null ? _theme.Held : Color.white, 0.35f));
        }

        void OnHoverExited(HoverExitEventArgs args)
        {
            _hovered = false;
            Untint();
        }

        /// <summary>Shows it as the chosen tab or option, or not.</summary>
        public void SetSelected(bool selected)
        {
            if (_selected == selected) return;
            _selected = selected;
            if (_hovered) ShowHover();
            else Untint();
        }

        public void Press()
        {
            Presses++;
            // In and back out: the theme's pop curve ends at the punched size, so it is not used here.
            Transform self = transform;
            Vector3 rest = _rest;
            TweenRunner.Instance.ScaleTo(self, rest * 0.92f, 0.06f, null,
                () => TweenRunner.Instance.ScaleTo(self, rest, 0.12f, null));
            AudioService.Fire(Sfx.UIPress);
            _pressed.Invoke();
        }

        Color Resting()
        {
            KeepIdle();
            if (_graphic != null) return _selected ? _selectedColour : _idle;
            return _face != null && _face.sharedMaterial != null ? _face.sharedMaterial.GetColor(BaseColor) : Color.grey;
        }

        void Tint(Color colour)
        {
            KeepIdle();
            if (_graphic != null)
            {
                _graphic.color = colour;
                return;
            }

            if (_face == null) return;
            if (_block == null) _block = new MaterialPropertyBlock();
            _face.GetPropertyBlock(_block);
            _block.SetColor(BaseColor, colour);
            _face.SetPropertyBlock(_block);
        }

        /// <summary>Back to resting. A mesh face goes back to the shared material, so buttons at rest batch together.</summary>
        void Untint()
        {
            if (_graphic != null)
            {
                _graphic.color = Resting();
                return;
            }

            if (_face != null) _face.SetPropertyBlock(null);
        }

#if UNITY_EDITOR
        public UnityEvent EditorPressed
        {
            get { return _pressed; }
        }

        public void EditorBind(MeshRenderer face, TMP_Text label, ThemeSO theme)
        {
            _face = face;
            _label = label;
            _theme = theme;
        }

        public void EditorBind(Graphic graphic, TMP_Text label, ThemeSO theme, Color selectedColour)
        {
            _face = null;
            _graphic = graphic;
            _label = label;
            _theme = theme;
            _selectedColour = selectedColour;
        }
#endif
    }
}
