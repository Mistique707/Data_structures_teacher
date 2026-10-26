using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pivot.Utils;
using UnityEditor;
using UnityEngine;

namespace Pivot.Tests
{
    /// <summary>
    /// Pins the settings whose uninitialised default is also a legal value.
    ///
    /// Mouse look once shipped dead because a static sensitivity defaulted to zero and
    /// zero is a perfectly legal sensitivity. Nothing threw, nothing logged, every other
    /// control kept working, and the only symptom was that the view would not turn. The
    /// same shape hides anywhere a speed, a scale, a duration, a volume or a count can be
    /// zero: the field is valid, the feature is off, and no test notices.
    ///
    /// So every such value gets pinned here, at the layer that actually ships it — the
    /// committed asset and the committed scene, not the C# initialiser, because the
    /// serialized value is what Unity loads and the initialiser is only what it started
    /// from. TreeView's pool prewarm was committed as 0 against a declared 24 for exactly
    /// that reason.
    /// </summary>
    public class DefaultsGuardTests
    {
        const string ScenePath = "Assets/_Project/Scenes/01_TreeLab.unity";
        const string ConfigPath = "Assets/_Project/Settings/StartupConfig.asset";
        const string SettingsSource = "Assets/_Project/Scripts/Utils/Settings.cs";

        // ------------------------------------------------- the shipped startup config

        [Test]
        public void StartupConfigHasNoSettingThatSilentlyDisablesAFeature()
        {
            StartupConfig config = AssetDatabase.LoadAssetAtPath<StartupConfig>(ConfigPath);
            Assert.IsNotNull(config, "No StartupConfig at " + ConfigPath);

            // Each of these is read straight into Settings at boot. A zero in any of them
            // is a legal value that turns something off with no other symptom.
            Assert.Greater(config.MouseSensitivity, 0f,
                "MouseSensitivity is zero in the shipped config, so mouse look is dead.");
            Assert.Greater(config.AnimationSpeed, 0f,
                "AnimationSpeed is zero in the shipped config, so every tween freezes.");
            Assert.Greater(config.MasterVolume, 0f,
                "MasterVolume is zero in the shipped config, so the lab is silent.");
            Assert.GreaterOrEqual(config.QuestTargetFrameRate, 72,
                "QuestTargetFrameRate below 72 misses the headset's refresh.");

            Assert.IsNotNull(config.SeedValues);
            Assert.Greater(config.SeedValues.Length, 0,
                "SeedValues is empty, so the lab opens with no tree.");
            Assert.IsNotNull(config.BinValues);
            Assert.Greater(config.BinValues.Length, 0,
                "BinValues is empty, so there is nothing to pick up and insert.");
        }

        [Test]
        public void TheOrderLessonOnlyAsksForValuesTheBinHas()
        {
            StartupConfig config = AssetDatabase.LoadAssetAtPath<StartupConfig>(ConfigPath);
            List<int> bin = new List<int>(config.BinValues);

            Assert.GreaterOrEqual(config.OrderLessonValues.Length, 3,
                "The order lesson needs at least three values for a list and a bushy tree to differ.");
            for (int i = 0; i < config.OrderLessonValues.Length; i++)
            {
                Assert.IsTrue(bin.Contains(config.OrderLessonValues[i]),
                    "The order lesson asks for " + config.OrderLessonValues[i] + ", which has no orb in the " +
                    "bin, so it could never be inserted. It shipped as 20-60, all seed values.");
            }
        }

        // ------------------------------------------------- the shipped scene

        [Test]
        public void TreeViewPoolsArePrewarmedInTheCommittedScene()
        {
            Dictionary<string, string> fields = FieldsOfFirst("TreeView", ScenePath);

            AssertPositive(fields, "_prewarmNodes",
                "The node pool prewarms nothing, so the first nodes of every insert " +
                "are instantiated mid-interaction. Zero is legal, which is why it went " +
                "unnoticed: the C# default says 24 and the scene said 0.");
            AssertPositive(fields, "_prewarmEdges",
                "The edge pool prewarms nothing, with the same cost as the nodes.");

            AssertPositive(fields, "_layoutScale", "A zero layout scale stacks every node at the origin.");
            AssertPositive(fields, "_nodeDiameter", "A zero node diameter collapses the layout spacing.");
        }

        [Test]
        public void TreeLabKeepsTheTreeAndItsSlotsAboveTheBench()
        {
            Dictionary<string, string> fields = FieldsOfFirst("TreeLab", ScenePath);

            AssertPositive(fields, "_levelsAboveBench",
                "With no levels above the bench the tree lifts on every change, so the " +
                "authored seed tree would jump the moment Play starts.");
            AssertPositive(fields, "_leafSlotSpread",
                "A zero spread stacks both empty slots of a leaf on top of each other.");
        }

        [Test]
        public void DesktopRigHasNoZeroedMovementOrLookValue()
        {
            Dictionary<string, string> fields = FieldsOfFirst("DesktopLocomotion", ScenePath);

            AssertPositive(fields, "_walkSpeed", "A zero walk speed roots the player in place.");
            AssertPositive(fields, "_sprintMultiplier", "A zero sprint multiplier stops the player dead on Shift.");
            AssertPositive(fields, "_lookSensitivity", "A zero look sensitivity is how mouse look died the first time.");
            AssertPositive(fields, "_standingEyeHeight", "A zero eye height puts the camera on the floor.");
            AssertPositive(fields, "_stanceSettle", "A zero settle time makes crouch and stretch snap.");
        }

        // ------------------------------------------------- the static fallbacks

        [Test]
        public void EverySettingsFallbackIsInitialisedInSource()
        {
            // Read as source rather than as values, because by the time a test runs,
            // something else may already have called Load. What needs pinning is that
            // the declaration itself carries a sane value, for the case where a scene
            // runs before anything has loaded anything.
            string source = File.ReadAllText(Path.Combine(ProjectRoot(), SettingsSource));

            MatchCollection statics = Regex.Matches(
                source, @"^\s*static\s+(float|bool|int)\s+(_[A-Za-z0-9_]+)\s*(=\s*([^;]+?))?\s*;",
                RegexOptions.Multiline);

            Assert.Greater(statics.Count, 0, "Found no static backing fields in Settings.cs.");

            List<string> bare = new List<string>();
            foreach (Match match in statics)
            {
                string name = match.Groups[2].Value;
                string initialiser = match.Groups[4].Success ? match.Groups[4].Value.Trim() : null;

                // _loaded is a flag, not a setting: false is the only correct start.
                if (name == "_loaded") continue;

                if (match.Groups[1].Value == "float" &&
                    (initialiser == null || initialiser.TrimEnd('f') == "0"))
                {
                    bare.Add(name + " (" + (initialiser ?? "no initialiser") + ")");
                }
            }

            Assert.IsEmpty(bare,
                "These Settings fallbacks start at zero, which is a legal value for all " +
                "of them and therefore a silent way to turn a feature off before Load " +
                "has ever run: " + string.Join(", ", bare));
        }

        // ------------------------------------------------- helpers

        static void AssertPositive(IReadOnlyDictionary<string, string> fields, string name, string why)
        {
            string raw;
            Assert.IsTrue(fields.TryGetValue(name, out raw),
                "The committed scene records no '" + name + "' for this component.");

            float value;
            Assert.IsTrue(float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value),
                "'" + name + "' is not a number in the scene file: '" + raw + "'.");

            Assert.Greater(value, 0f, name + " is " + raw + " in the committed scene. " + why);
        }

        /// <summary>
        /// The serialized fields of the first component of the given script in a scene
        /// file, read as text. Reading the file rather than the loaded scene is the point:
        /// nothing gets to run and repair the data between the file and the assertion.
        /// </summary>
        static Dictionary<string, string> FieldsOfFirst(string scriptName, string scenePath)
        {
            string guid = ScriptGuid(scriptName);
            string[] lines = File.ReadAllLines(Path.Combine(ProjectRoot(), scenePath));

            Dictionary<string, string> fields = new Dictionary<string, string>();
            bool inside = false;

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];

                if (line.StartsWith("--- "))
                {
                    if (inside) break;
                    continue;
                }

                if (line.Contains("m_Script:") && line.Contains(guid))
                {
                    inside = true;
                    continue;
                }

                if (!inside) continue;

                Match field = Regex.Match(line, @"^\s{2}(_[A-Za-z0-9_]+):\s*(\S.*?)\s*$");
                if (field.Success) fields[field.Groups[1].Value] = field.Groups[2].Value;
            }

            Assert.IsTrue(inside, "No " + scriptName + " component found in " + scenePath);
            return fields;
        }

        static string ScriptGuid(string scriptName)
        {
            string[] found = AssetDatabase.FindAssets(scriptName + " t:MonoScript");
            for (int i = 0; i < found.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(found[i]);
                if (Path.GetFileNameWithoutExtension(path) == scriptName &&
                    path.StartsWith("Assets/_Project/"))
                {
                    return found[i];
                }
            }

            Assert.Fail("No script asset named " + scriptName + " under Assets/_Project.");
            return null;
        }

        static string ProjectRoot()
        {
            return Directory.GetParent(Application.dataPath).FullName;
        }
    }
}
