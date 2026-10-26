using TMPro;
using UnityEngine;

namespace Pivot.Structures
{
    /// <summary>
    /// One empty slot: a ring where a child could hang, and the range of values it takes.
    ///
    /// A ring rather than a bubble on purpose. A small sphere under a leaf reads as
    /// another node; a ring reads as a hole, which is what an empty slot is.
    /// </summary>
    public sealed class SlotView : MonoBehaviour
    {
        [SerializeField] Transform _ring;
        [SerializeField] MeshRenderer _renderer;
        [SerializeField] TextMeshPro _label;

        static readonly int InstanceColour = Shader.PropertyToID("_InstanceColour");
        static readonly int InstanceHighlight = Shader.PropertyToID("_InstanceHighlight");

        MaterialPropertyBlock _block;
        Vector3 _ringRest = Vector3.one;
        bool _restCaptured;

        public string Label
        {
            get { return _label != null ? _label.text : null; }
        }

        public Transform Ring
        {
            get { return _ring != null ? _ring : transform; }
        }

        public Vector3 RingRest
        {
            get
            {
                Capture();
                return _ringRest;
            }
        }

        void Capture()
        {
            if (_restCaptured || _ring == null) return;
            _ringRest = _ring.localScale;
            _restCaptured = true;
        }

        public void Show(Vector3 worldPosition, string label, Color colour)
        {
            Capture();

            transform.position = worldPosition;
            if (_label != null) _label.text = label;
            SetColour(colour, 0f);
            SetSize(1f);
        }

        public void SetColour(Color colour, float glow)
        {
            if (_renderer == null) return;
            if (_block == null) _block = new MaterialPropertyBlock();

            _renderer.GetPropertyBlock(_block);
            _block.SetColor(InstanceColour, new Color(colour.r, colour.g, colour.b, 1f));
            _block.SetColor(InstanceHighlight, new Color(colour.r, colour.g, colour.b, glow));
            _renderer.SetPropertyBlock(_block);
        }

        /// <summary>Ring size as a multiple of its authored size.</summary>
        public void SetSize(float scale)
        {
            if (_ring != null) _ring.localScale = _ringRest * scale;
        }

        /// <summary>Turns the label to the viewer. The ring is round, so it never needs to.</summary>
        public void FaceLabel(Vector3 viewerPosition)
        {
            if (_label == null) return;

            Transform label = _label.transform;
            Vector3 away = label.position - viewerPosition;
            if (away.sqrMagnitude < 1e-6f) return;
            label.rotation = Quaternion.LookRotation(away, Vector3.up);
        }

#if UNITY_EDITOR
        public void EditorBind(Transform ring, MeshRenderer renderer, TextMeshPro label)
        {
            _ring = ring;
            _renderer = renderer;
            _label = label;
        }
#endif
    }
}
