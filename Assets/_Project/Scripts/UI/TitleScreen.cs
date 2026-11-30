using System.Text;
using Pivot.Interaction;
using Pivot.Stations;
using TMPro;
using UnityEngine;

namespace Pivot.UI
{
    /// <summary>
    /// Where a session starts: the name, a button for each structure, and how to work the
    /// controls. It is a place in the lab rather than a separate scene, so a headset gets it
    /// exactly as a monitor does, and the lab is already standing there behind it.
    ///
    /// The control list is written from the actions asset and the help overlay's rows when
    /// the lab starts, so a rebind shows up here without anyone editing the board.
    /// </summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        [SerializeField] StationGuide _guide;

        [Tooltip("The guide's stop in front of this screen. Every session starts there.")]
        [SerializeField] int _stop;

        [SerializeField] TMP_Text _controls;

        [Tooltip("Switches every station between watching an operation and doing it by hand.")]
        [SerializeField] MenuButton _modeButton;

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
            if (_controls != null) _controls.text = Controls();
            ShowMode();
        }

        /// <summary>The title's mode button: the same switch as the one on every board.</summary>
        public void ToggleMode()
        {
            Station.SetByHand(!Station.ByHand);
        }

        void ShowMode()
        {
            if (_modeButton != null) _modeButton.SetLabel(Station.ModeLabel);
        }

        static string Controls()
        {
            PivotActions actions = PivotActions.Instance;
            StringBuilder text = new StringBuilder(512);

            text.Append("<b>Keyboard and mouse</b>\n");
            text.Append("Press a board button<pos=58%>Left Button\n");
            for (int i = 0; i < HelpOverlay.Rows.Length; i++)
            {
                HelpOverlay.Row row = HelpOverlay.Rows[i];
                string key = actions != null ? PivotActions.Describe(actions.ByName(row.Action)) : "-";
                text.Append(row.Label).Append("<pos=58%>").Append(key).Append('\n');
            }

            text.Append("\n<b>Headset</b>\nPoint a controller at a button and squeeze the grip; the same grip grabs a node. Left stick moves; right stick turns, or push it forward to teleport.");
            text.Append("\n\n<b>Mode</b>\nWatch: an operation plays by itself. By hand: the board says what to do, and you grab, drag and drop each step yourself.");
            return text.ToString();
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

#if UNITY_EDITOR
        public void EditorBind(StationGuide guide, int stop, TMP_Text controls, MenuButton modeButton)
        {
            _guide = guide;
            _stop = stop;
            _controls = controls;
            _modeButton = modeButton;
        }
#endif
    }
}
