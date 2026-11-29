using System.Text;
using TMPro;
using UnityEngine;

namespace Pivot.Stations
{
    /// <summary>
    /// The board beside a station: its name, the operation in progress, a running log of
    /// what that operation did a step at a time, and a one-line readout of the structure's
    /// state. World-space, so a headset reads it as well as a monitor does.
    /// </summary>
    public sealed class StationBoard : MonoBehaviour
    {
        [SerializeField] TMP_Text _title;
        [SerializeField] TMP_Text _headline;
        [SerializeField] TMP_Text _log;
        [SerializeField] TMP_Text _readout;

        [Tooltip("Lines of the log kept on the board; older ones scroll off the top.")]
        [SerializeField, Range(3, 14)] int _lines = 8;

        string[] _ring;
        int _start;
        int _count;
        readonly StringBuilder _text = new StringBuilder(512);

        public string Title
        {
            get { return _title != null ? _title.text : null; }
        }

        public string Headline
        {
            get { return _headline != null ? _headline.text : null; }
        }

        public string Log
        {
            get { return _log != null ? _log.text : null; }
        }

        public string Readout
        {
            get { return _readout != null ? _readout.text : null; }
        }

        void Awake()
        {
            _ring = new string[_lines];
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
                if (i > 0) _text.Append('\n');
                _text.Append(_ring[(_start + i) % _ring.Length]);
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
#endif
    }
}
