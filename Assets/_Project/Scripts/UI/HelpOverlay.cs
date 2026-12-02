using System.Text;
using Pivot.Interaction;
using UnityEngine;

namespace Pivot.UI
{
    /// <summary>
    /// The controls list, toggled with Help (F1).
    ///
    /// Every key shown is read back out of the actions asset with
    /// <see cref="PivotActions.Describe"/> rather than typed here. That is the whole
    /// point: the overlay cannot drift from what the keys actually do, and it follows a
    /// rebind without anyone remembering to update a string.
    /// </summary>
    public sealed class HelpOverlay : MonoBehaviour
    {
        /// <summary>One line of the list: what it does, and the action whose binding it shows.</summary>
        public readonly struct Row
        {
            public readonly string Label;
            public readonly string Action;

            public Row(string label, string action)
            {
                Label = label;
                Action = action;
            }
        }

        /// <summary>
        /// Every row the overlay shows. An action is only listed once something in the
        /// game reads it: a help screen that names a key that does nothing is worse than
        /// a gap. HoldLook and ToggleLook are bound in the asset and are not here
        /// for exactly that reason. HelpOverlayRowTests checks every row against the
        /// runtime code, so a row cannot be added ahead of the feature it describes.
        /// </summary>
        public static readonly Row[] Rows =
        {
            new Row("Move", "Move"),
            new Row("Up / down", "Elevate"),
            new Row("Run", "Sprint"),
            new Row("Grab / release", "Grab"),
            new Row("Push / pull held", "Push"),
            new Row("Rotate held node", "RotateHeld"),
            new Row("Frame the tree", "FrameTree"),
            new Row("Walk in order", "Traverse"),
            new Row("Undo", "Undo"),
            new Row("Redo", "Redo"),
            new Row("Start again", "Reset"),
            new Row("Empty tree: order lesson", "OrderLesson"),
            new Row("Next station", "NextStation"),
            new Row("Watch / by hand", "ToggleMode"),
            new Row("Back to the title", "Title"),
            new Row("Task card", "Guide"),
            new Row("Step through an operation", "Step"),
            new Row("Release cursor", "Menu"),
            new Row("Show the controls", "Help")
        };

        [SerializeField] bool _visibleAtStart;

        readonly StringBuilder _text = new StringBuilder(640);

        GUIStyle _style;
        GUIStyle _titleStyle;
        bool _visible;
        bool _dirty = true;

        public bool IsVisible
        {
            get { return _visible; }
        }

        /// <summary>The rendered rows, so a test can check what the overlay claims.</summary>
        public string CurrentText
        {
            get
            {
                PivotActions actions = PivotActions.Instance;
                if (actions != null && _dirty) Rebuild(actions);
                return _text.ToString();
            }
        }

        void Awake()
        {
            _visible = _visibleAtStart;
        }

        void Update()
        {
            PivotActions actions = PivotActions.Instance;
            if (actions == null || actions.Help == null) return;

            if (actions.Help.WasPressedThisFrame())
            {
                _visible = !_visible;
                _dirty = true;
            }
        }

        void Rebuild(PivotActions actions)
        {
            _text.Length = 0;

            for (int i = 0; i < Rows.Length; i++)
            {
                _text.Append(PivotActions.Describe(actions.ByName(Rows[i].Action)).PadRight(22))
                     .Append(Rows[i].Label).Append('\n');
            }

            _dirty = false;
        }

        void OnGUI()
        {
            PivotActions actions = PivotActions.Instance;
            if (actions == null) return;

            if (!_visible)
            {
                DrawHint(actions);
                return;
            }

            if (_dirty) Rebuild(actions);
            EnsureStyles();

            const float width = 340f;
            float height = 50f + Rows.Length * 18f;
            Rect box = new Rect(Screen.width - width - 14f, 14f, width, height);

            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.72f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = previous;

            GUI.Label(new Rect(box.x + 14f, box.y + 10f, box.width - 28f, 22f), "Controls", _titleStyle);
            GUI.Label(new Rect(box.x + 14f, box.y + 36f, box.width - 28f, box.height - 46f),
                _text.ToString(), _style);
        }

        /// <summary>A single line, so a first-time player can find the list at all.</summary>
        void DrawHint(PivotActions actions)
        {
            EnsureStyles();

            string hint = PivotActions.Describe(actions.Help) + "  controls";
            Vector2 size = _style.CalcSize(new GUIContent(hint));
            Rect box = new Rect(Screen.width - size.x - 26f, 14f, size.x + 16f, size.y + 8f);

            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = previous;

            GUI.Label(new Rect(box.x + 8f, box.y + 4f, box.width, box.height), hint, _style);
        }

        void EnsureStyles()
        {
            if (_style != null) return;

            _style = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = false };
            _style.normal.textColor = Color.white;

            _titleStyle = new GUIStyle(_style) { fontSize = 15, fontStyle = FontStyle.Bold };
        }
    }
}
