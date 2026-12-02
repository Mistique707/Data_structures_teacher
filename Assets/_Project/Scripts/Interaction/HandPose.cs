using UnityEngine;
using UnityEngine.InputSystem;

namespace Pivot.Interaction
{
    /// <summary>
    /// A hand drawn where a controller is, which closes as the controller is squeezed: the
    /// trigger curls the index finger, the grip curls the other three, and the thumb comes
    /// in with whichever is pressed harder. So pressing a board button or taking hold of a
    /// node is something the learner sees their own hand do.
    ///
    /// Each finger is a chain of joints that bend about their own local X axis. The values
    /// come from the XR toolkit's own input actions, the ones its interactors already
    /// read, so the hand cannot disagree with what the rig thinks is pressed.
    /// </summary>
    public sealed class HandPose : MonoBehaviour
    {
        [SerializeField] InputActionReference _trigger;
        [SerializeField] InputActionReference _grip;

        [Tooltip("The index finger's joints, knuckle first.")]
        [SerializeField] Transform[] _index = new Transform[0];

        [Tooltip("The middle, ring and little fingers' joints, knuckle first for each.")]
        [SerializeField] Transform[] _others = new Transform[0];

        [SerializeField] Transform[] _thumb = new Transform[0];

        [Tooltip("Degrees each joint bends when fully closed, knuckle first.")]
        [SerializeField] float[] _curl = { 62f, 78f };

        [SerializeField] float _thumbCurl = 38f;

        [Tooltip("Bend at rest, so the open hand looks relaxed rather than flat.")]
        [SerializeField, Range(0f, 0.4f)] float _rest = 0.12f;

        [SerializeField] float _speed = 14f;

        float _indexNow;
        float _othersNow;
        Quaternion[] _indexRest;
        Quaternion[] _othersRest;
        Quaternion[] _thumbRest;

        /// <summary>How closed the index finger and the grip fingers are now, 0 open to 1 closed.</summary>
        public Vector2 Closed
        {
            get { return new Vector2(_indexNow, _othersNow); }
        }

        void Awake()
        {
            _indexRest = Capture(_index);
            _othersRest = Capture(_others);
            _thumbRest = Capture(_thumb);
        }

        static Quaternion[] Capture(Transform[] joints)
        {
            Quaternion[] rest = new Quaternion[joints.Length];
            for (int i = 0; i < joints.Length; i++) rest[i] = joints[i] != null ? joints[i].localRotation : Quaternion.identity;
            return rest;
        }

        void LateUpdate()
        {
            float trigger = Read(_trigger);
            float grip = Read(_grip);
            float k = 1f - Mathf.Exp(-_speed * Time.deltaTime);
            _indexNow = Mathf.Lerp(_indexNow, trigger, k);
            _othersNow = Mathf.Lerp(_othersNow, grip, k);

            Bend(_index, _indexRest, Mathf.Lerp(_rest, 1f, _indexNow), 2);
            Bend(_others, _othersRest, Mathf.Lerp(_rest, 1f, _othersNow), 2);

            float thumb = Mathf.Max(_indexNow, _othersNow);
            for (int i = 0; i < _thumb.Length; i++)
            {
                if (_thumb[i] == null) continue;
                _thumb[i].localRotation = _thumbRest[i] * Quaternion.Euler(_thumbCurl * Mathf.Lerp(_rest, 1f, thumb), 0f, 0f);
            }
        }

        /// <summary>Bends chains of <paramref name="perFinger"/> joints, each joint by its own share of the curl.</summary>
        void Bend(Transform[] joints, Quaternion[] rest, float amount, int perFinger)
        {
            for (int i = 0; i < joints.Length; i++)
            {
                if (joints[i] == null) continue;
                int joint = i % perFinger;
                float degrees = (joint < _curl.Length ? _curl[joint] : _curl[_curl.Length - 1]) * amount;
                joints[i].localRotation = rest[i] * Quaternion.Euler(degrees, 0f, 0f);
            }
        }

        static float Read(InputActionReference reference)
        {
            if (reference == null || reference.action == null || !reference.action.enabled) return 0f;
            return Mathf.Clamp01(reference.action.ReadValue<float>());
        }

#if UNITY_EDITOR
        public void EditorBind(InputActionReference trigger, InputActionReference grip, Transform[] index, Transform[] others,
            Transform[] thumb)
        {
            _trigger = trigger;
            _grip = grip;
            _index = index;
            _others = others;
            _thumb = thumb;
        }
#endif
    }
}
