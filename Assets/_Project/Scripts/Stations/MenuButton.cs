using Pivot.Utils;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Pivot.Stations
{
    /// <summary>
    /// A button on a station's board, pressed by selecting it with whichever ray the rig
    /// has: the mouse ray on desktop, a controller ray in a headset. It is a plain XR
    /// interactable, so nothing here knows which one pressed it.
    ///
    /// What it does is wired in the scene as a persistent event, so the board reads as a
    /// list of operations in the Inspector rather than a switch in code.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class MenuButton : MonoBehaviour
    {
        [SerializeField] UnityEvent _pressed = new UnityEvent();
        [SerializeField] MeshRenderer _face;
        [SerializeField] TMP_Text _label;
        [SerializeField] ThemeSO _theme;
        [SerializeField] Color _colour = new Color(0.18f, 0.22f, 0.30f);

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        XRSimpleInteractable _interactable;
        MaterialPropertyBlock _block;
        Vector3 _rest;

        public string Label
        {
            get { return _label != null ? _label.text : null; }
        }

        /// <summary>How many times it has been pressed, by anything.</summary>
        public int Presses { get; private set; }

        void Awake()
        {
            _interactable = GetComponent<XRSimpleInteractable>();
            _rest = transform.localScale;
        }

        void OnEnable()
        {
            _interactable.selectEntered.AddListener(OnSelected);
            _interactable.hoverEntered.AddListener(OnHoverEntered);
            _interactable.hoverExited.AddListener(OnHoverExited);
            Tint(_colour);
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
            Tint(Color.Lerp(_colour, _theme != null ? _theme.Held : Color.white, 0.45f));
        }

        void OnHoverExited(HoverExitEventArgs args)
        {
            Tint(_colour);
        }

        public void Press()
        {
            Presses++;
            TweenRunner.Instance.Punch(transform, _rest, -0.12f, 0.25f, _theme != null ? _theme.Pop : null);
            AudioService.Fire(Sfx.UIPress);
            _pressed.Invoke();
        }

        void Tint(Color colour)
        {
            if (_face == null) return;
            if (_block == null) _block = new MaterialPropertyBlock();

            _face.GetPropertyBlock(_block);
            _block.SetColor(BaseColor, colour);
            _face.SetPropertyBlock(_block);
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
#endif
    }
}
