using NUnit.Framework;
using Pivot.EditorTools;
using UnityEditor;

namespace Pivot.Tests
{
    /// <summary>
    /// The Editor opens the lab by itself only when there is nothing to lose: a single
    /// untitled scene with no unsaved changes. Every other case was put there on purpose
    /// and is left alone.
    /// </summary>
    public class OpenLabSceneOnLoadTests
    {
        const string Lab = "Assets/_Project/Scenes/01_TreeLab.unity";

        [Test]
        public void TheFirstSceneInBuildSettingsIsTheLab()
        {
            Assert.Greater(EditorBuildSettings.scenes.Length, 0, "Build Settings has no scenes.");
            Assert.AreEqual(Lab, EditorBuildSettings.scenes[0].path,
                "The scene opened on a blank start is Build Settings scene 0, and it should be the lab.");
        }

        [Test]
        public void OpensOverABlankUntitledScene()
        {
            Assert.IsTrue(OpenLabSceneOnLoad.ShouldOpen(false, false, 1, "", false, Lab));
        }

        [Test]
        public void NeverReplacesAnythingPutThereOnPurpose()
        {
            Assert.IsFalse(OpenLabSceneOnLoad.ShouldOpen(false, false, 1, "", true, Lab),
                "An untitled scene with unsaved changes would be thrown away.");
            Assert.IsFalse(OpenLabSceneOnLoad.ShouldOpen(false, false, 1, "Assets/Other.unity", false, Lab),
                "A saved scene that was open on purpose would be replaced.");
            Assert.IsFalse(OpenLabSceneOnLoad.ShouldOpen(false, false, 2, "", false, Lab),
                "A multi-scene setup would be replaced.");
        }

        [Test]
        public void StaysOutOfTheWayOfBatchModeAndPlayMode()
        {
            Assert.IsFalse(OpenLabSceneOnLoad.ShouldOpen(true, false, 1, "", false, Lab),
                "Batch mode opens what the command line asks for.");
            Assert.IsFalse(OpenLabSceneOnLoad.ShouldOpen(false, true, 1, "", false, Lab),
                "Entering Play Mode is not the time to swap scenes.");
        }

        [Test]
        public void DoesNothingWithoutASceneToOpen()
        {
            Assert.IsFalse(OpenLabSceneOnLoad.ShouldOpen(false, false, 1, "", false, null));
            Assert.IsFalse(OpenLabSceneOnLoad.ShouldOpen(false, false, 1, "", false, "Assets/Missing.unity"));
        }
    }
}
