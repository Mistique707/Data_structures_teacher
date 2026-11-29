using UnityEngine;

namespace Pivot.Stations
{
    /// <summary>
    /// One reference drawn as an arrow: a tube from one thing to another with a cone at the
    /// pointed-to end. Re-pointing a reference swings the arrow's tip across to its new
    /// target rather than jumping, which is the whole of how a linked structure changes,
    /// made visible.
    ///
    /// Colour goes through a property block into the edge shader's instanced colours, so all
    /// arrows share one material.
    /// </summary>
    public sealed class ArrowView : MonoBehaviour
    {
        [SerializeField] Transform _shaft;
        [SerializeField] Transform _head;
        [SerializeField] MeshRenderer _shaftRenderer;
        [SerializeField] MeshRenderer _headRenderer;

        [SerializeField] float _radius = 0.016f;
        [SerializeField] float _headLength = 0.07f;
        [SerializeField] float _headRadius = 0.035f;

        static readonly int ColourA = Shader.PropertyToID("_InstanceColourA");
        static readonly int ColourB = Shader.PropertyToID("_InstanceColourB");

        MaterialPropertyBlock _block;
        Transform _from;
        Transform _to;
        Vector3 _offset;
        float _fromGap;
        float _toGap;

        Vector3 _swingStart;
        float _swing = 1f;
        float _swingSpeed = 1f;

        public Transform From
        {
            get { return _from; }
        }

        public Transform To
        {
            get { return _to; }
        }

        /// <summary>True while the tip is still travelling to a new target.</summary>
        public bool Swinging
        {
            get { return _swing < 1f; }
        }

        public void Acquire(Transform from, Transform to, Vector3 offset, float fromGap, float toGap, Color colour)
        {
            _from = from;
            _to = to;
            _offset = offset;
            _fromGap = fromGap;
            _toGap = toGap;
            _swing = 1f;
            SetColour(colour);
            gameObject.SetActive(true);
            Tick(0f);
        }

        public void Release()
        {
            _from = null;
            _to = null;
            gameObject.SetActive(false);
        }

        /// <summary>Points the arrow somewhere else, swinging the tip across over the given time.</summary>
        public void Retarget(Transform to, float toGap, float seconds)
        {
            _swingStart = Tip();
            _to = to;
            _toGap = toGap;
            _swing = 0f;
            _swingSpeed = 1f / Mathf.Max(seconds, 0.01f);
        }

        public void SetColour(Color colour)
        {
            if (_block == null) _block = new MaterialPropertyBlock();
            Color opaque = new Color(colour.r, colour.g, colour.b, 1f);

            for (int i = 0; i < 2; i++)
            {
                MeshRenderer renderer = i == 0 ? _shaftRenderer : _headRenderer;
                if (renderer == null) continue;
                renderer.GetPropertyBlock(_block);
                _block.SetColor(ColourA, opaque);
                _block.SetColor(ColourB, opaque);
                renderer.SetPropertyBlock(_block);
            }
        }

        /// <summary>Re-spans the arrow between its two ends. Called every frame by the station.</summary>
        public void Tick(float deltaTime)
        {
            if (_from == null || _to == null) return;

            if (_swing < 1f) _swing = Mathf.Min(1f, _swing + deltaTime * _swingSpeed);

            Vector3 start = _from.position + _offset;
            Vector3 target = _to.position + _offset;
            Vector3 end = _swing < 1f ? Vector3.Lerp(_swingStart, target, Ease(_swing)) : target;

            Span(start, end);
        }

        Vector3 Tip()
        {
            return _to != null ? _to.position + _offset : transform.position;
        }

        static float Ease(float t)
        {
            return 1f - (1f - t) * (1f - t);
        }

        void Span(Vector3 a, Vector3 b)
        {
            Vector3 delta = b - a;
            float distance = delta.magnitude;
            if (distance < 1e-4f) return;

            Vector3 direction = delta / distance;
            Vector3 start = a + direction * _fromGap;
            Vector3 tip = b - direction * _toGap;
            float length = Vector3.Dot(tip - start, direction);

            if (length < _headLength * 1.2f)
            {
                // Too close to draw a shaft: just the head, so the reference is still seen.
                start = tip - direction * _headLength * 1.2f;
                length = _headLength * 1.2f;
            }

            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, direction);
            Vector3 baseOfHead = tip - direction * _headLength;

            // The tube mesh has radius 1 and runs -1..1 in object Y, hence the half length.
            _shaft.SetPositionAndRotation((start + baseOfHead) * 0.5f, rotation);
            _shaft.localScale = new Vector3(_radius, Mathf.Max((baseOfHead - start).magnitude * 0.5f, 0.0001f), _radius);

            // The cone mesh has radius 0.5, its base at y = 0 and its tip at y = 1.
            _head.SetPositionAndRotation(baseOfHead, rotation);
            _head.localScale = new Vector3(_headRadius * 2f, _headLength, _headRadius * 2f);
        }

#if UNITY_EDITOR
        public void EditorBind(Transform shaft, Transform head, MeshRenderer shaftRenderer, MeshRenderer headRenderer)
        {
            _shaft = shaft;
            _head = head;
            _shaftRenderer = shaftRenderer;
            _headRenderer = headRenderer;
        }
#endif
    }
}
