using Pivot.Interaction;
using UnityEngine;

namespace Pivot.UI
{
    /// <summary>
    /// Fades a piece of screen text out once the viewer walks away from what it is about,
    /// so the tree's instructions are not still on screen at the stack.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class ShowNear : MonoBehaviour
    {
        [SerializeField] Transform _anchor;

        [Tooltip("Shown fully inside this distance across the floor, in metres.")]
        [SerializeField] float _radius = 3.2f;

        [SerializeField] float _fade = 0.8f;

        CanvasGroup _group;

        void Awake()
        {
            _group = GetComponent<CanvasGroup>();
        }

        void Update()
        {
            RigManager rig = RigManager.Instance;
            if (_anchor == null || rig == null || rig.Viewer == null) return;

            Vector3 delta = rig.Viewer.position - _anchor.position;
            delta.y = 0f;
            _group.alpha = Mathf.Clamp01(1f - (delta.magnitude - _radius) / _fade);
        }

#if UNITY_EDITOR
        public void EditorBind(Transform anchor)
        {
            _anchor = anchor;
        }
#endif
    }
}
