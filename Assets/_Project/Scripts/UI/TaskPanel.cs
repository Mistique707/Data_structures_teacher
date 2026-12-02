using Pivot.Interaction;
using Pivot.Stations;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Pivot.UI
{
    /// <summary>
    /// What to do right now, wherever you are in the lab: the station you are nearest, the
    /// step waiting for your hand or the operation playing and how far through it is, and
    /// buttons to step, switch mode, go on to the next station or back to the title.
    ///
    /// The same panel is drawn twice. In a headset it sits on the left wrist and shows when
    /// the left palm turns towards the face, as menus in many headset games do; the Guide
    /// button (Y) pins it open. On a desktop it is a card in the corner of the screen, and
    /// the Guide key (G) hides and shows it.
    ///
    /// Strings are rebuilt only when what they say has changed, never every frame.
    /// </summary>
    public sealed class TaskPanel : MonoBehaviour
    {
        public enum Showing
        {
            /// <summary>A screen card: shown until the Guide action hides it.</summary>
            Card,

            /// <summary>A wrist menu: shown while the palm faces the eyes, or while pinned.</summary>
            Palm
        }

        [SerializeField] Showing _showing = Showing.Card;
        [SerializeField] StationGuide _guide;
        [SerializeField] CanvasGroup _group;

        [Header("Parts")]
        [SerializeField] TMP_Text _place;
        [SerializeField] TMP_Text _status;
        [SerializeField] Graphic _stripe;
        [SerializeField] TMP_Text _mode;
        [SerializeField] Graphic _modeChip;
        [SerializeField] RectTransform _progress;
        [SerializeField] GameObject _progressTrack;
        [SerializeField] TMP_Text _pin;

        [Tooltip("A line of the shortcut keys, written from the actions asset.")]
        [SerializeField] TMP_Text _keys;

        [Header("Palm")]
        [Tooltip("The direction the left palm faces, in this transform's parent's space.")]
        [SerializeField] Vector3 _palmNormal = Vector3.right;

        [Tooltip("How directly the palm must face the eyes before the menu shows, as a cosine.")]
        [SerializeField, Range(0f, 1f)] float _facing = 0.45f;

        [SerializeField] float _fade = 8f;

        [Header("Colours")]
        [SerializeField] Color _neutral = new Color(0.86f, 0.89f, 0.94f);
        [SerializeField] Color _turn = new Color(1.00f, 0.80f, 0.36f);
        [SerializeField] Color _miss = new Color(1.00f, 0.48f, 0.50f);
        [SerializeField] Color _watchColour = new Color(0.30f, 0.36f, 0.48f);
        [SerializeField] Color _byHandColour = new Color(0.93f, 0.62f, 0.22f);

        bool _hidden;
        bool _pinned;
        int _shownState = int.MinValue;
        float _shownProgress = -1f;

        /// <summary>True while the panel is on screen (or on the wrist), not faded out.</summary>
        public bool Visible
        {
            get { return _group == null || _group.alpha > 0.5f; }
        }

        public bool Pinned
        {
            get { return _pinned; }
        }

        public string Status
        {
            get { return _status != null ? _status.text : null; }
        }

        public string Place
        {
            get { return _place != null ? _place.text : null; }
        }

        void Start()
        {
            if (_keys != null) _keys.text = Keys();
        }

        /// <summary>The shortcuts for this rig, from the asset, so a rebind shows here too.</summary>
        string Keys()
        {
            PivotActions actions = PivotActions.Instance;
            if (actions == null) return string.Empty;
            string group = _showing == Showing.Palm ? PivotActions.XRGroup : PivotActions.DesktopGroup;
            return Short(actions.Step, group) + " step    " + Short(actions.ToggleMode, group) + " mode    " +
                   Short(actions.NextStation, group) + " next    " + Short(actions.Title, group) + " title    " +
                   Short(actions.Guide, group) + (_showing == Showing.Palm ? " pin" : " hide");
        }

        static string Short(InputAction action, string group)
        {
            string text = PivotActions.Describe(action, group);
            int paren = text.IndexOf(" (");
            return paren > 0 ? text.Substring(0, paren) : text;
        }

        void LateUpdate()
        {
            PivotActions actions = PivotActions.Instance;
            if (actions != null && actions.Guide != null && actions.Guide.WasPressedThisFrame()) ToggleGuide();

            if (_group != null)
            {
                float target = Wanted() ? 1f : 0f;
                _group.alpha = Mathf.MoveTowards(_group.alpha, target, Time.unscaledDeltaTime * _fade);
                bool usable = _group.alpha > 0.5f;
                if (_group.blocksRaycasts != usable) _group.blocksRaycasts = usable;
                SetButtons(usable);
                if (_group.alpha <= 0.001f) return;
            }

            Refresh();
        }

        bool Wanted()
        {
            // The title page says the same thing, bigger: the card stays out of its way there.
            if (_showing == Showing.Card) return !_hidden && (_guide == null || _guide.Nearest() != _guide.Count - 1);
            if (_pinned) return true;

            Transform viewer = Viewer();
            if (viewer == null || transform.parent == null) return false;
            Vector3 palm = transform.parent.TransformDirection(_palmNormal).normalized;
            Vector3 toEyes = (viewer.position - transform.position).normalized;
            return Vector3.Dot(palm, toEyes) > _facing;
        }

        // The wrist menu's buttons are only pressable while it shows, so a ray cannot hit an invisible one.
        bool _buttonsOn = true;

        void SetButtons(bool on)
        {
            if (_buttonsOn == on) return;
            _buttonsOn = on;
            foreach (Collider collider in GetComponentsInChildren<Collider>(true)) collider.enabled = on;
        }

        void Refresh()
        {
            StationGuide guide = _guide;
            int stop = guide != null ? guide.Nearest() : -1;
            Station station = guide != null ? guide.StationAt(stop) : null;

            int state = stop * 7919;
            if (station != null)
            {
                state += station.BeatsPlayed * 31 + (station.AwaitingHand ? 17 + station.Misses * 3 : 0) +
                         (station.Busy ? 5 : 0);
            }

            state += Station.ByHand ? 1 : 0;
            state += _pinned ? 1000003 : 0;

            float progress = station != null ? station.Progress : 0f;
            if (_progressTrack != null)
            {
                bool running = station != null && station.Busy;
                if (_progressTrack.activeSelf != running) _progressTrack.SetActive(running);
            }

            if (_progress != null && !Mathf.Approximately(progress, _shownProgress))
            {
                _shownProgress = progress;
                _progress.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
            }

            if (state == _shownState) return;
            _shownState = state;

            if (_place != null) _place.text = guide != null ? guide.NameAt(stop) : string.Empty;
            if (_mode != null) _mode.text = Station.ByHand ? "BY HAND" : "WATCH";
            if (_modeChip != null) _modeChip.color = Station.ByHand ? _byHandColour : _watchColour;
            if (_pin != null) _pin.text = _pinned ? "unpin" : "pin";

            // Three lines, as on the boards: a coloured label, what to do or what is happening, and why.
            string text;
            Color colour = _neutral;
            if (station == null)
            {
                text = guide != null && stop == guide.Count - 1
                    ? Lines("Welcome", Teal, "Choose a structure on the menu.", "Or set Watch or By hand first.")
                    : Lines("Binary search tree", Teal, "Take a value from the bin and drop it into the tree.",
                        "Smaller values go left, bigger values go right.");
            }
            else if (station.AwaitingHand)
            {
                bool missed = station.Misses > 0;
                text = Lines(missed ? "Try again" : "Your turn", missed ? Red : Amber, station.Task.Action, station.Task.Why);
                colour = missed ? _miss : _turn;
            }
            else if (station.Busy)
            {
                string line = station.Board != null ? station.Board.LastLine : string.Empty;
                text = Lines("Now", Teal, station.Operation, line);
            }
            else
            {
                text = Lines("Ready", Teal, "Press an operation on the board.",
                    Station.ByHand ? "You will make each move yourself." : "It plays step by step; Step pauses it.");
            }

            if (_status != null)
            {
                _status.text = text;
                _status.color = Color.white;
            }

            if (_stripe != null) _stripe.color = colour;
        }

        const string Amber = "#FFC857";
        const string Teal = "#7FD6E6";
        const string Red = "#FF7A80";

        static string Lines(string label, string colour, string main, string why)
        {
            return "<size=78%><color=" + colour + "><b>" + label.ToUpperInvariant() + "</b></color></size>\n<b>" + main + "</b>" +
                   (string.IsNullOrEmpty(why) ? string.Empty : "\n<size=80%><color=#B4BFD3>" + why + "</color></size>");
        }

        static Transform Viewer()
        {
            RigManager rig = RigManager.Instance;
            return rig != null ? rig.Viewer : null;
        }

        // ------------------------------------------------------------- buttons

        /// <summary>Steps the nearest station: the next beat, or the waiting move done for you.</summary>
        public void StepHere()
        {
            Station station = _guide != null ? _guide.StationAt(_guide.Nearest()) : null;
            if (station != null) station.Step();
        }

        public void ToggleMode()
        {
            Station.SetByHand(!Station.ByHand);
        }

        public void NextStation()
        {
            if (_guide != null) _guide.Next();
        }

        public void Home()
        {
            if (_guide != null) _guide.Home();
        }

        /// <summary>The Guide action: pins the wrist menu open, or hides and shows the card.</summary>
        public void ToggleGuide()
        {
            if (_showing == Showing.Palm) _pinned = !_pinned;
            else _hidden = !_hidden;
        }

#if UNITY_EDITOR
        public void EditorBind(Showing showing, StationGuide guide, CanvasGroup group, TMP_Text place, TMP_Text status,
            Graphic stripe, TMP_Text mode, Graphic modeChip, RectTransform progress, GameObject progressTrack, TMP_Text pin,
            TMP_Text keys)
        {
            _keys = keys;
            _showing = showing;
            _guide = guide;
            _group = group;
            _place = place;
            _status = status;
            _stripe = stripe;
            _mode = mode;
            _modeChip = modeChip;
            _progress = progress;
            _progressTrack = progressTrack;
            _pin = pin;
        }
#endif
    }
}
