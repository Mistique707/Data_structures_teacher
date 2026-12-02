using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pivot.Stations
{
    /// <summary>
    /// The board beside a station: its name, the operation in progress, a running log of
    /// what that operation did a step at a time, and a one-line readout of the structure's
    /// state. World-space, so a headset reads it as well as a monitor does.
    ///
    /// The status card's stripe takes the headline's colour, so its state (neutral, your
    /// turn, right, wrong) reads from across the room before the words do. The newest log
    /// line is bright and the older ones fade back. A chip in the header shows the lab's
    /// mode, and a bar under the status fills as the running operation goes.
    /// </summary>
    public sealed class StationBoard : MonoBehaviour
    {
        [SerializeField] TMP_Text _title;
        [SerializeField] TMP_Text _headline;
        [SerializeField] TMP_Text _log;
        [SerializeField] TMP_Text _readout;

        [Header("Optional parts")]
        [SerializeField] Graphic _status;
        [SerializeField] TMP_Text _mode;
        [SerializeField] Graphic _modeChip;
        [SerializeField] RectTransform _progress;
        [SerializeField] GameObject _progressTrack;
        [SerializeField] Color _watchColour = new Color(0.30f, 0.36f, 0.48f);
        [SerializeField] Color _byHandColour = new Color(0.93f, 0.62f, 0.22f);

        [Tooltip("Lines of the log kept on the board; older ones scroll off the top.")]
        [SerializeField, Range(3, 14)] int _lines = 8;

        const string Older = "<color=#8E99AD>";
        const string Bullet = "• ";

        string[] _ring;
        int _start;
        int _count;
        float _shownProgress = -1f;
        readonly StringBuilder _text = new StringBuilder(512);

        public string Title
        {
            get { return _title != null ? _title.text : null; }
        }

        public string Headline
        {
            get { return _headline != null ? _headline.text : null; }
        }

        public Color HeadlineColour
        {
            get { return _headline != null ? _headline.color : Color.white; }
        }

        public string Log
        {
            get { return _log != null ? _log.text : null; }
        }

        /// <summary>The newest line of the log, or an empty string.</summary>
        public string LastLine
        {
            get { return _count > 0 ? _ring[(_start + _count - 1) % _ring.Length] : string.Empty; }
        }

        public string Readout
        {
            get { return _readout != null ? _readout.text : null; }
        }

        void Awake()
        {
            _ring = new string[_lines];
            SetProgress(0f, false);
        }

        public void SetTitle(string title)
        {
            if (_title != null) _title.text = title;
        }

        public void SetHeadline(string headline, Color colour)
        {
            if (_headline == null) return;
            _headline.text = headline;
            _headline.color = colour;
            if (_status != null) _status.color = colour;
        }

        public void SetMode(bool byHand)
        {
            if (_mode != null) _mode.text = byHand ? "BY HAND" : "WATCH";
            if (_modeChip != null) _modeChip.color = byHand ? _byHandColour : _watchColour;
        }

        /// <summary>How far through the running operation; hidden when nothing runs.</summary>
        public void SetProgress(float fraction, bool shown)
        {
            if (_progressTrack != null && _progressTrack.activeSelf != shown) _progressTrack.SetActive(shown);
            if (_progress == null || !shown || Mathf.Approximately(fraction, _shownProgress)) return;
            _shownProgress = fraction;
            _progress.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
        }

        public void ClearLog()
        {
            _start = 0;
            _count = 0;
            if (_log != null) _log.text = string.Empty;
        }

        public void Append(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            if (_ring == null) _ring = new string[_lines];

            if (_count < _ring.Length)
            {
                _ring[(_start + _count) % _ring.Length] = line;
                _count++;
            }
            else
            {
                _ring[_start] = line;
                _start = (_start + 1) % _ring.Length;
            }

            _text.Length = 0;
            for (int i = 0; i < _count; i++)
            {
                bool newest = i == _count - 1;
                if (i > 0) _text.Append('\n');
                if (!newest) _text.Append(Older);
                _text.Append(Bullet).Append(_ring[(_start + i) % _ring.Length]);
                if (!newest) _text.Append("</color>");
            }

            if (_log != null) _log.text = _text.ToString();
        }

        public void SetReadout(string readout)
        {
            if (_readout != null) _readout.text = readout;
        }

#if UNITY_EDITOR
        public void EditorBind(TMP_Text title, TMP_Text headline, TMP_Text log, TMP_Text readout)
        {
            _title = title;
            _headline = headline;
            _log = log;
            _readout = readout;
        }

        public void EditorBindParts(Graphic status, TMP_Text mode, Graphic modeChip, RectTransform progress,
            GameObject progressTrack)
        {
            _status = status;
            _mode = mode;
            _modeChip = modeChip;
            _progress = progress;
            _progressTrack = progressTrack;
        }
#endif
    }
}
