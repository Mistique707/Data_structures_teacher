using System.Text;
using Pivot.Interaction;
using Pivot.Stations;
using Pivot.Utils;
using TMPro;
using UnityEngine;

namespace Pivot.UI
{
    /// <summary>
    /// Where a session starts: a menu with pages. Home has a card for each structure and the
    /// mode switch; Controls lists every control, for keyboard and mouse or for a headset's
    /// controllers; Settings holds the mode, the animation speed and the sound; About says
    /// what Pivot is. It is a place in the lab rather than a separate scene, so a headset
    /// gets it exactly as a monitor does, with the lab already standing behind it.
    ///
    /// The key captions are written from the actions asset when the lab starts, so a rebind
    /// shows up here without anyone editing the page.
    /// </summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        [SerializeField] StationGuide _guide;

        [Tooltip("The guide's stop in front of this screen. Every session starts there.")]
        [SerializeField] int _stop;

        [Header("Pages")]
        [Tooltip("Home, Controls, Settings, About.")]
        [SerializeField] GameObject[] _pages = new GameObject[0];

        [SerializeField] MenuButton[] _pageTabs = new MenuButton[0];

        [Header("Controls page")]
        [Tooltip("Keyboard and mouse, then controllers.")]
        [SerializeField] GameObject[] _controlPages = new GameObject[0];

        [SerializeField] MenuButton[] _controlTabs = new MenuButton[0];
        [SerializeField] TMP_Text[] _keyCaps = new TMP_Text[0];
        [SerializeField] TMP_Text[] _keyLabels = new TMP_Text[0];
        [SerializeField] TMP_Text[] _leftCaps = new TMP_Text[0];
        [SerializeField] TMP_Text[] _leftLabels = new TMP_Text[0];
        [SerializeField] TMP_Text[] _rightCaps = new TMP_Text[0];
        [SerializeField] TMP_Text[] _rightLabels = new TMP_Text[0];

        [Header("Settings")]
        [Tooltip("Watch then By hand, in pairs: one pair on Home, one on Settings.")]
        [SerializeField] MenuButton[] _modeButtons = new MenuButton[0];

        [SerializeField] MenuButton[] _speedButtons = new MenuButton[0];

        [Tooltip("On, then off.")]
        [SerializeField] MenuButton[] _soundButtons = new MenuButton[0];

        static readonly float[] Speeds = { 0.25f, 0.5f, 1f, 2f };

        int _page;
        float _shownSpeed = -1f;

        public int Page
        {
            get { return _page; }
        }

        /// <summary>Every keyboard row as "label: key" lines, for reading back what the page says.</summary>
        public string ControlsText
        {
            get
            {
                StringBuilder text = new StringBuilder(512);
                for (int i = 0; i < _keyLabels.Length; i++)
                {
                    if (_keyLabels[i] == null || string.IsNullOrEmpty(_keyLabels[i].text)) continue;
                    text.Append(_keyLabels[i].text).Append(": ").Append(_keyCaps[i].text).Append('\n');
                }

                return text.ToString();
            }
        }

        void OnEnable()
        {
            Station.ByHandChanged += ShowMode;
        }

        void OnDisable()
        {
            Station.ByHandChanged -= ShowMode;
        }

        void Start()
        {
            if (_guide != null) _guide.Place(_stop);
            WriteControls();
            ShowPage(0);
            ShowControls(0);
            ShowMode();
            ShowSound();
        }

        void Update()
        {
            if (!Mathf.Approximately(_shownSpeed, TweenRunner.SpeedMultiplier)) ShowSpeed();
        }

        // ---------------------------------------------------------------- pages

        public void ShowPage(int page)
        {
            _page = Mathf.Clamp(page, 0, Mathf.Max(0, _pages.Length - 1));
            for (int i = 0; i < _pages.Length; i++)
            {
                if (_pages[i] != null && _pages[i].activeSelf != (i == _page)) _pages[i].SetActive(i == _page);
            }

            for (int i = 0; i < _pageTabs.Length; i++)
            {
                if (_pageTabs[i] != null) _pageTabs[i].SetSelected(i == _page);
            }
        }

        public void ShowControls(int tab)
        {
            for (int i = 0; i < _controlPages.Length; i++)
            {
                if (_controlPages[i] != null && _controlPages[i].activeSelf != (i == tab)) _controlPages[i].SetActive(i == tab);
            }

            for (int i = 0; i < _controlTabs.Length; i++)
            {
                if (_controlTabs[i] != null) _controlTabs[i].SetSelected(i == tab);
            }
        }

        // ------------------------------------------------------------- settings

        /// <summary>0 watches, 1 does it by hand.</summary>
        public void SetMode(int byHand)
        {
            Station.SetByHand(byHand == 1);
            ShowMode();
        }

        /// <summary>The title's old one-button switch, kept for anything that toggles.</summary>
        public void ToggleMode()
        {
            Station.SetByHand(!Station.ByHand);
        }

        public void SetSpeed(int index)
        {
            TweenRunner.SpeedMultiplier = Speeds[Mathf.Clamp(index, 0, Speeds.Length - 1)];
            ShowSpeed();
        }

        /// <summary>0 for sound on, 1 for off.</summary>
        public void SetSound(int off)
        {
            AudioListener.volume = off == 1 ? 0f : 1f;
            ShowSound();
        }

        void ShowMode()
        {
            for (int i = 0; i < _modeButtons.Length; i++)
            {
                if (_modeButtons[i] != null) _modeButtons[i].SetSelected((i % 2 == 1) == Station.ByHand);
            }
        }

        void ShowSpeed()
        {
            _shownSpeed = TweenRunner.SpeedMultiplier;
            for (int i = 0; i < _speedButtons.Length && i < Speeds.Length; i++)
            {
                if (_speedButtons[i] != null) _speedButtons[i].SetSelected(Mathf.Approximately(Speeds[i], _shownSpeed));
            }
        }

        void ShowSound()
        {
            bool on = AudioListener.volume > 0.001f;
            if (_soundButtons.Length > 0 && _soundButtons[0] != null) _soundButtons[0].SetSelected(on);
            if (_soundButtons.Length > 1 && _soundButtons[1] != null) _soundButtons[1].SetSelected(!on);
        }

        /// <summary>Leaves the app. In the Editor, stops Play instead.</summary>
        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ------------------------------------------------------------- controls

        void WriteControls()
        {
            PivotActions actions = PivotActions.Instance;

            int row = 0;
            Write(_keyCaps, _keyLabels, row++, actions != null ? PivotActions.Describe(actions.Grab) : "-", "Press a board button");
            for (int i = 0; i < HelpOverlay.Rows.Length; i++)
            {
                HelpOverlay.Row entry = HelpOverlay.Rows[i];
                string key = actions != null ? PivotActions.Describe(actions.ByName(entry.Action)) : "-";
                Write(_keyCaps, _keyLabels, row++, key, entry.Label);
            }

            for (; row < _keyCaps.Length; row++) Write(_keyCaps, _keyLabels, row, string.Empty, string.Empty);

            // The headset: what the XR toolkit's rig does, then Pivot's own buttons from the asset.
            int left = 0;
            Write(_leftCaps, _leftLabels, left++, "Stick", "Move around the lab");
            Write(_leftCaps, _leftLabels, left++, "Grip", "Grab, drag, or press a button");
            Write(_leftCaps, _leftLabels, left++, Cap(actions != null ? actions.ToggleMode : null, true), "Watch, or do it by hand");
            Write(_leftCaps, _leftLabels, left++, Cap(actions != null ? actions.Guide : null, true), "Pin the hand menu open");
            Write(_leftCaps, _leftLabels, left++, Cap(actions != null ? actions.Title : null, true), "Back to the title");
            Write(_leftCaps, _leftLabels, left, "Palm", "Turn it towards you to see the hand menu");

            int right = 0;
            Write(_rightCaps, _rightLabels, right++, "Stick", "Turn; push forward and let go to teleport");
            Write(_rightCaps, _rightLabels, right++, "Grip", "Grab, drag, or press a button");
            Write(_rightCaps, _rightLabels, right++, Cap(actions != null ? actions.Step : null, false), "Next step, or do this move for me");
            Write(_rightCaps, _rightLabels, right++, Cap(actions != null ? actions.NextStation : null, false), "Next station");
            Write(_rightCaps, _rightLabels, right++, "Point", "Aim the ray at a button or an item");
            Write(_rightCaps, _rightLabels, right, "Drag", "Hold the grip on an item, point where it goes, let go");
        }

        static void Write(TMP_Text[] caps, TMP_Text[] labels, int row, string cap, string label)
        {
            if (row < caps.Length && caps[row] != null) caps[row].text = cap;
            if (row < labels.Length && labels[row] != null) labels[row].text = label;
        }

        /// <summary>The controller button an action is bound to on one hand, as its letter or name.</summary>
        static string Cap(UnityEngine.InputSystem.InputAction action, bool left)
        {
            if (action == null) return "-";
            for (int i = 0; i < action.bindings.Count; i++)
            {
                string path = action.bindings[i].effectivePath;
                if (string.IsNullOrEmpty(path) || !path.Contains(left ? "{LeftHand}" : "{RightHand}")) continue;
                string name = PivotActions.ControllerButton(path);
                int paren = name.IndexOf(" (");
                return paren > 0 ? name.Substring(0, paren) : name;
            }

            return "-";
        }

#if UNITY_EDITOR
        public void EditorBind(StationGuide guide, int stop, GameObject[] pages, MenuButton[] pageTabs,
            GameObject[] controlPages, MenuButton[] controlTabs, TMP_Text[] keyCaps, TMP_Text[] keyLabels,
            TMP_Text[] leftCaps, TMP_Text[] leftLabels, TMP_Text[] rightCaps, TMP_Text[] rightLabels,
            MenuButton[] modeButtons, MenuButton[] speedButtons, MenuButton[] soundButtons)
        {
            _guide = guide;
            _stop = stop;
            _pages = pages;
            _pageTabs = pageTabs;
            _controlPages = controlPages;
            _controlTabs = controlTabs;
            _keyCaps = keyCaps;
            _keyLabels = keyLabels;
            _leftCaps = leftCaps;
            _leftLabels = leftLabels;
            _rightCaps = rightCaps;
            _rightLabels = rightLabels;
            _modeButtons = modeButtons;
            _speedButtons = speedButtons;
            _soundButtons = soundButtons;
        }
#endif
    }
}
