using System.Collections.Generic;
using System.Text;
using Pivot.Core;
using Pivot.Structures;
using Pivot.Utils;
using TMPro;
using UnityEngine;

namespace Pivot.UI
{
    /// <summary>
    /// The output rail of an in-order walk: the values written out under the tree, one as
    /// each node lights up, in the order the walk reaches them. On a binary search tree they
    /// come out sorted whatever shape the tree is in, and this is where that is seen.
    ///
    /// World-space, just under the deepest level, so it reads in a headset as well as on a
    /// monitor and stays in view however high a deep tree has been lifted. It is cleared by
    /// the next change to the tree.
    /// </summary>
    public sealed class TraversalRail : MonoBehaviour
    {
        [SerializeField] TreeLab _lab;
        [SerializeField] TMP_Text _text;
        [SerializeField] ThemeSO _theme;

        [Tooltip("How far under the deepest node the rail runs, in metres.")]
        [SerializeField] float _belowTree = 0.3f;

        [Tooltip("Seconds a finished walk stays on the rail.")]
        [SerializeField, Range(1f, 30f)] float _linger = 10f;

        readonly StringBuilder _line = new StringBuilder(128);
        readonly List<int> _ids = new List<int>(32);

        bool _walking;
        bool _ascending;
        int _last;
        float _lingerLeft;

        public string Text
        {
            get { return _text != null ? _text.text : null; }
        }

        void OnEnable()
        {
            if (_lab == null || _lab.View == null) return;
            _lab.View.StepShown += OnStep;
            _lab.View.StepsFinished += OnFinished;
            _lab.Changed += Clear;
        }

        void OnDisable()
        {
            if (_lab == null || _lab.View == null) return;
            _lab.View.StepShown -= OnStep;
            _lab.View.StepsFinished -= OnFinished;
            _lab.Changed -= Clear;
        }

        void Update()
        {
            if (_lingerLeft <= 0f) return;
            _lingerLeft -= Time.deltaTime;
            if (_lingerLeft <= 0f) Clear();
        }

        void OnStep(TreeStep step)
        {
            if (step.Kind != StepKind.Visit)
            {
                if (_walking) Clear();
                return;
            }

            if (_lab.View.CurrentBeat == 0 || !_walking)
            {
                _walking = true;
                _ascending = true;
                _lingerLeft = 0f;
                _line.Length = 0;
                Place();
            }

            BstNode node = _lab.Tree.GetById(step.NodeId);
            if (node != null)
            {
                if (_line.Length > 0 && node.Value <= _last) _ascending = false;
                _last = node.Value;
            }

            if (_line.Length > 0) _line.Append("   ");
            _line.Append(step.Caption);
            if (_text != null) _text.text = _line.ToString();
        }

        void OnFinished()
        {
            if (!_walking) return;
            _walking = false;

            Color mark = _theme != null ? (_ascending ? _theme.ValidDrop : _theme.InvalidDrop) : Color.white;
            _line.Append("    <color=#").Append(ColorUtility.ToHtmlStringRGB(mark)).Append('>')
                 .Append(_ascending ? "sorted" : "not sorted").Append("</color>");
            if (_text != null) _text.text = _line.ToString();

            _lingerLeft = _linger;
        }

        void Clear()
        {
            _walking = false;
            _lingerLeft = 0f;
            _line.Length = 0;
            if (_text != null) _text.text = string.Empty;
        }

        /// <summary>Centred under the tree, just below its deepest node, wherever it has been lifted to.</summary>
        void Place()
        {
            _lab.Tree.CollectIds(_ids);

            float lowest = float.MaxValue;
            for (int i = 0; i < _ids.Count; i++)
            {
                NodeView view;
                if (_lab.View.TryGetNode(_ids[i], out view) && view.BasePosition.y < lowest) lowest = view.BasePosition.y;
            }

            if (lowest == float.MaxValue) return;
            transform.position = _lab.View.NodeRoot.TransformPoint(new Vector3(0f, lowest - _belowTree, 0f));
        }

#if UNITY_EDITOR
        public void EditorBind(TreeLab lab, TMP_Text text, ThemeSO theme)
        {
            _lab = lab;
            _text = text;
            _theme = theme;
        }
#endif
    }
}
