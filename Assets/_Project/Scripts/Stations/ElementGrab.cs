using Pivot.Structures;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Pivot.Stations
{
    /// <summary>
    /// Lets a station element be taken in hand, by a controller or by the mouse, when the
    /// lab is in "by hand" mode. It only reports the grab and the release to the station
    /// that owns the element: the grab interactable is authored not to move it, because a
    /// station element slides across its station's own plane, under the pointer, rather
    /// than floating at arm's length in front of the face.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public sealed class ElementGrab : MonoBehaviour
    {
        [SerializeField] XRGrabInteractable _grab;
        [SerializeField] NodeView _view;

        Station _owner;
        IXRSelectInteractor _holder;

        /// <summary>Where the hand holding this is, or the element itself when nothing holds it.</summary>
        public Vector3 HandPoint
        {
            get { return _holder != null ? _holder.GetAttachTransform(_grab).position : transform.position; }
        }

        public bool Held
        {
            get { return _holder != null; }
        }

        void Awake()
        {
            if (_grab == null) _grab = GetComponent<XRGrabInteractable>();
            if (_view == null) _view = GetComponent<NodeView>();
        }

        void OnEnable()
        {
            _grab.selectEntered.AddListener(Entered);
            _grab.selectExited.AddListener(Exited);
        }

        void OnDisable()
        {
            _grab.selectEntered.RemoveListener(Entered);
            _grab.selectExited.RemoveListener(Exited);
            _holder = null;
        }

        /// <summary>Hands the element to a station, and says whether a hand may take it.</summary>
        public void Bind(Station owner, bool grabbable)
        {
            _owner = owner;
            if (_grab.enabled != grabbable) _grab.enabled = grabbable;
        }

        void Entered(SelectEnterEventArgs args)
        {
            _holder = args.interactorObject;
            if (_owner != null) _owner.Grabbed(_view, this);
        }

        void Exited(SelectExitEventArgs args)
        {
            _holder = null;
            if (_owner != null) _owner.Released(_view);
        }

#if UNITY_EDITOR
        public void EditorBind(XRGrabInteractable grab, NodeView view)
        {
            _grab = grab;
            _view = view;
        }
#endif
    }
}
