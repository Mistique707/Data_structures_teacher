using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Pivot.EditorTools
{
    /// <summary>
    /// Opens the first scene in Build Settings when the Editor starts on a blank scene.
    ///
    /// Unity has no project setting for "the scene to open". It reopens whatever was open
    /// last, from Library/LastSceneManagerSetup.txt, which is machine-local and correctly
    /// not in the repository — so a fresh clone, or a Library that was rebuilt, starts on
    /// an untitled scene and the lab has to be dragged in by hand. A batch-mode run, such
    /// as the command-line test runner, also rewrites that file to an empty setup when it
    /// quits, which is the likeliest reason the Editor kept opening blank here.
    ///
    /// This only ever replaces a scene with nothing in it to lose: untitled, unmodified,
    /// and alone. An untitled scene that has not been modified is by definition the
    /// default new scene, because adding anything to it would have marked it dirty. It
    /// runs once per Editor session, so choosing File > New Scene later is respected
    /// across script reloads, and never in batch mode, where the command line decides.
    /// </summary>
    [InitializeOnLoad]
    public static class OpenLabSceneOnLoad
    {
        const string SessionKey = "Pivot.OpenLabSceneOnLoad.Ran";

        static OpenLabSceneOnLoad()
        {
            if (Application.isBatchMode || SessionState.GetBool(SessionKey, false)) return;

            // The scene the Editor restores is not loaded yet while this constructor runs,
            // so the check waits for the Editor's first quiet update. Not delayCall: one
            // scheduled during a cold start was measured never to fire.
            EditorApplication.update += WaitForTheEditor;
        }

        static void WaitForTheEditor()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (!SceneManager.GetActiveScene().isLoaded) return;

            EditorApplication.update -= WaitForTheEditor;
            SessionState.SetBool(SessionKey, true);
            OpenIfBlank();
        }

        static void OpenIfBlank()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            string first = scenes.Length > 0 ? scenes[0].path : null;
            Scene active = SceneManager.GetActiveScene();

            if (!ShouldOpen(Application.isBatchMode, EditorApplication.isPlayingOrWillChangePlaymode,
                    SceneManager.sceneCount, active.path, active.isDirty, first))
            {
                return;
            }

            EditorSceneManager.OpenScene(first, OpenSceneMode.Single);
        }

        /// <summary>The whole decision, separate from the Editor calls so it can be tested.</summary>
        public static bool ShouldOpen(bool batchMode, bool playing, int openScenes,
            string activePath, bool activeDirty, string firstBuildScene)
        {
            if (batchMode || playing) return false;
            if (string.IsNullOrEmpty(firstBuildScene)) return false;
            if (!System.IO.File.Exists(firstBuildScene)) return false;

            // Anything titled, modified, or alongside other scenes was put there on purpose.
            return openScenes == 1 && string.IsNullOrEmpty(activePath) && !activeDirty;
        }
    }
}
