using System.Text;
using Pivot.Utils;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pivot.Stations
{
    /// <summary>
    /// The board beside a station, in two columns under its name.
    ///
    /// On the left is the <b>now</b> card: a short label with an icon ("Your turn", "Now",
    /// "Not quite"), one plain line saying what is happening or what to do, and a second,
    /// quieter line saying why. It is written for a beginner and kept short. On the right
    /// is the step log, newest line bright, and under it a one-line readout of the
    /// structure's state.
    ///
    /// When it becomes the learner's turn the card turns amber, swaps its eye for a hand
    /// and gives a small pop, so the change is seen from across the room before it is
    /// read. World-space, so a headset reads it as well as a monitor does.
    /// </summary>
    public sealed class StationBoard : MonoBehaviour
    {
        [SerializeField] TMP_Text _title;

        [Tooltip("The now card's main line.")]
        [SerializeField] TMP_Text _headline;

        [SerializeField] TMP_Text _log;
        [SerializeField] TMP_Text _readout;

        [Header("Optional parts")]
        [SerializeField] Graphic _status;
        [SerializeField] TMP_Text _mode;
        [SerializeField] Graphic _modeChip;
        [SerializeField] RectTransform _progress;
        [SerializeField] GameObject _progressTrack;

        [Header("Now card")]
        [SerializeField] TMP_Text _label;
        [SerializeField] TMP_Text _why;
        [SerializeField] Image _icon;
        [SerializeField] Sprite _turnIcon;
        [SerializeField] Sprite _watchIcon;
        [SerializeField] RectTransform _card;

        [SerializeField] Color _watchColour = new Color(0.30f, 0.36f, 0.48f);
        [SerializeField] Color _byHandColour = new Color(0.93f, 0.62f, 0.22f);

        [Tooltip("Lines of the log kept on the board; older ones scroll off the top.")]
        [SerializeField, Range(3, 16)] int _lines = 8;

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

        /// <summary>Everything the now card says: label, main line and why, as one string.</summary>
        public string Headline
        {
            get
            {
                string label = _label != null ? _label.text : null;
                string main = _headline != null ? _headline.text : null;
                string why = _why != null ? _why.text : null;
                return (string.IsNullOrEmpty(label) ? string.Empty : label + ": ") + main +
                       (string.IsNullOrEmpty(why) ? string.Empty : " " + why);
            }
        }

        /// <summary>The now card's label, such as "Your turn".</summary>
        public string Label
        {
            get { return _label != null ? _label.text : null; }
        }

        /// <summary>The now card's main line.</summary>
        public string Main
        {
            get { return _headline != null ? _headline.text : null; }
        }

        /// <summary>The now card's second line: why.</summary>
        public string Why
        {
            get { return _why != null ? _why.text : null; }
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

        /// <summary>One line on the now card, keeping its label; for a board without a label, the whole headline.</summary>
        public void SetHeadline(string headline, Color colour)
        {
            Show(null, headline, null, colour, false);
        }

        /// <summary>
        /// What the now card says. A null label keeps the one shown; an empty why hides that
        /// line. A turn swaps the icon for a hand and pops the card.
        /// </summary>
        public void Show(string label, string text, string why, Color colour, bool turn)
        {
            if (_label != null && label != null)
            {
                _label.text = label;
                _label.color = colour;
            }

            if (_headline != null)
            {
                _headline.text = text;
                _headline.color = _label != null ? Color.white : colour;
            }

            if (_why != null) _why.text = why ?? string.Empty;
            if (_status != null) _status.color = colour;
            if (_icon != null)
            {
                Sprite sprite = turn ? _turnIcon : _watchIcon;
                if (sprite != null) _icon.sprite = sprite;
                _icon.color = colour;
            }

            if (turn) Pop();
        }

        /// <summary>The card's second line alone: what the step just played did.</summary>
        public void SetWhy(string why)
        {
            if (_why != null) _why.text = why ?? string.Empty;
        }

        void Pop()
        {
            if (_card == null || TweenRunner.Instance == null) return;
            RectTransform card = _card;
            TweenRunner.Instance.Cancel(card, TweenChannel.LocalScale);
            card.localScale = Vector3.one;
            TweenRunner.Instance.Punch(card, Vector3.one, 0.05f, 0.3f, null,
                () => TweenRunner.Instance.ScaleTo(card, Vector3.one, 0.1f, null));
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

        public void EditorBindCard(TMP_Text label, TMP_Text why, Image icon, Sprite turnIcon, Sprite watchIcon,
            RectTransform card, int lines)
        {
            _label = label;
            _why = why;
            _icon = icon;
            _turnIcon = turnIcon;
            _watchIcon = watchIcon;
            _card = card;
            _lines = lines;
        }
#endif
    }
}
