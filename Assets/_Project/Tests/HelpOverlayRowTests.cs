using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pivot.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Pivot.Tests
{
    /// <summary>
    /// Pins every row of the F1 overlay to code that actually reads that action.
    ///
    /// The overlay once listed Step, Look (hold) and Look (toggle): all bound in the
    /// asset, none read by anything, so it named three keys that did nothing. The test
    /// that was meant to stop that only knew about one name. This one knows none: it
    /// takes each row the overlay declares and searches the runtime scripts for a read
    /// of that action, so a row added ahead of its feature fails here by name.
    ///
    /// "Reads" means the action's state is asked for — pressed, released, a value —
    /// not that the property is merely mentioned. PivotActions itself is excluded,
    /// because resolving an action by name is not consuming it.
    /// </summary>
    public class HelpOverlayRowTests
    {
        const string ScriptsRoot = "Assets/_Project/Scripts";
        const string ActionsAssetPath = "Assets/_Project/Settings/PivotInput.inputactions";

        static readonly string[] Reads =
        {
            "IsPressed", "WasPressedThisFrame", "WasReleasedThisFrame", "WasPerformedThisFrame",
            "ReadValue", "triggered"
        };

        [Test]
        public void EveryRowNamesAnActionTheGameReads()
        {
            Dictionary<string, string> sources = RuntimeSources();
            Assert.Greater(sources.Count, 5, "Found almost no runtime scripts; the search is reading nothing.");

            List<string> unread = new List<string>();
            for (int i = 0; i < HelpOverlay.Rows.Length; i++)
            {
                HelpOverlay.Row row = HelpOverlay.Rows[i];
                if (FindReader(sources, row.Action) == null) unread.Add(row.Label + " (" + row.Action + ")");
            }

            Assert.IsEmpty(unread,
                "The help overlay lists controls that nothing in the game reads: " +
                string.Join(", ", unread) + ". Remove the row, or build what it describes.");
        }

        [Test]
        public void EveryRowNamesAnActionInTheAsset()
        {
            InputActionAsset asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsAssetPath);
            Assert.IsNotNull(asset, "No actions asset at " + ActionsAssetPath);

            for (int i = 0; i < HelpOverlay.Rows.Length; i++)
            {
                Assert.IsNotNull(asset.FindAction(HelpOverlay.Rows[i].Action, false),
                    "The overlay row '" + HelpOverlay.Rows[i].Label + "' names an action, '" +
                    HelpOverlay.Rows[i].Action + "', that the asset does not have.");
            }
        }

        /// <summary>
        /// The control that the search discriminates: actions that are bound but unread
        /// must come back unread, or the test above passes by matching everything.
        /// </summary>
        [Test]
        public void TheSearchFindsNoReaderForAnActionNothingReads()
        {
            Dictionary<string, string> sources = RuntimeSources();

            Assert.IsNotNull(FindReader(sources, "Grab"), "The search missed Grab, which the interactor reads.");
            Assert.IsNull(FindReader(sources, "HoldLook"),
                "The search claims something reads HoldLook. If that is now true, list it in the " +
                "overlay and pick a different unread action for this control.");
        }

        static string FindReader(Dictionary<string, string> sources, string action)
        {
            Regex read = new Regex(@"\.\s*" + Regex.Escape(action) + @"\s*\.\s*(" +
                                   string.Join("|", Reads) + @")\b");

            foreach (KeyValuePair<string, string> source in sources)
            {
                if (read.IsMatch(source.Value)) return source.Key;
            }

            return null;
        }

        static Dictionary<string, string> RuntimeSources()
        {
            string root = Path.Combine(Directory.GetParent(Application.dataPath).FullName, ScriptsRoot);
            Dictionary<string, string> sources = new Dictionary<string, string>();

            foreach (string path in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                if (Path.GetFileName(path) == "PivotActions.cs") continue;
                sources[path] = File.ReadAllText(path);
            }

            return sources;
        }
    }
}
