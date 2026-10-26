using Pivot.Structures;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Pivot.Interaction
{
    /// <summary>
    /// A value waiting in the bin. It is a node bubble in every respect except that it
    /// is not in the tree yet, so it carries its value here rather than a model id.
    ///
    /// Where it rests is taken from where it was authored, at runtime only; the scene
    /// file is never written back.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public sealed class BinOrb : MonoBehaviour
    {
        [SerializeField] int _value;
        [SerializeField] NodeView _view;

        XRGrabInteractable _grab;
        Vector3 _homePosition;
        Quaternion _homeRotation;

        public int Value
        {
            get { return _value; }
        }

        public NodeView View
        {
            get
            {
                if (_view == null) _view = GetComponent<NodeView>();
                return _view;
            }
        }

        /// <summary>Fetched on demand: the bin can enable before this orb has woken.</summary>
        public XRGrabInteractable Grab
        {
            get
            {
                if (_grab == null) _grab = GetComponent<XRGrabInteractable>();
                return _grab;
            }
        }

        public Vector3 HomePosition
        {
            get { return _homePosition; }
        }

        public Quaternion HomeRotation
        {
            get { return _homeRotation; }
        }

        void Awake()
        {
            _homePosition = transform.position;
            _homeRotation = transform.rotation;
        }

#if UNITY_EDITOR
        public void EditorBind(int value, NodeView view)
        {
            _value = value;
            _view = view;
        }
#endif
    }
}
