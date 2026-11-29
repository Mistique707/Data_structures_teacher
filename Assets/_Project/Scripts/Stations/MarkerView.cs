using Pivot.Utils;
using TMPro;
using UnityEngine;

namespace Pivot.Stations
{
    /// <summary>
    /// A named reference into a structure — top, front, rear, head, tail — drawn as a label
    /// with a pointer. It glides to whatever it now refers to, so the narrated "top = 3" is
    /// something seen to happen.
    /// </summary>
    public sealed class MarkerView : MonoBehaviour
    {
        [SerializeField] TMP_Text _label;
        [SerializeField] Transform _pointer;
        [SerializeField] float _glide = 0.35f;

        public string Text
        {
            get { return _label != null ? _label.text : null; }
        }

        public void SetText(string text)
        {
            if (_label != null) _label.text = text;
        }

        /// <summary>Moves to a point in the parent's space, gliding unless asked not to.</summary>
        public void Point(Vector3 localPosition, bool instant)
        {
            gameObject.SetActive(true);
            if (instant)
            {
                TweenRunner.Instance.Cancel(transform, TweenChannel.LocalPosition);
                transform.localPosition = localPosition;
                return;
            }

            TweenRunner.Instance.Move(transform, localPosition, _glide, null, null, true);
        }

        /// <summary>Turns the label and pointer so the pointer faces along a local direction.</summary>
        public void Aim(Vector3 localDirection)
        {
            if (_pointer != null && localDirection.sqrMagnitude > 1e-6f)
            {
                _pointer.localRotation = Quaternion.FromToRotation(Vector3.up, localDirection.normalized);
            }
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

#if UNITY_EDITOR
        public void EditorBind(TMP_Text label, Transform pointer)
        {
            _label = label;
            _pointer = pointer;
        }
#endif
    }
}
