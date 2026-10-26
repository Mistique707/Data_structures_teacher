using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Pivot.Interaction;
using Pivot.Structures;
using Pivot.Utils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Pivot.PlayTests
{
    /// <summary>
    /// Actually presses Play.
    ///
    /// The Edit Mode scene tests prove the scene is wired; they cannot prove it runs. A
    /// null reference in an Awake, an action map that never enabled, a rig that picked
    /// the wrong branch — none of that shows up until something executes. These load the
    /// scene the way the player does and watch for it going wrong.
    /// </summary>
    public class TreeLabPlayTests
    {
        const string SceneName = "01_TreeLab";

        readonly List<string> _errors = new List<string>();

        [SetUp]
        public void Listen()
        {
            _errors.Clear();
            Application.logMessageReceived += Record;
        }

        [TearDown]
        public void StopListening()
        {
            Application.logMessageReceived -= Record;
        }

        void Record(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _errors.Add(type + ": " + message);
            }
        }

        IEnumerator LoadLab()
        {
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);

            // A few frames so Awake, OnEnable and the first Updates have all run.
            for (int i = 0; i < 5; i++) yield return null;
        }

        void AssertNoErrors()
        {
            if (_errors.Count == 0) return;
            Assert.Fail("The scene logged " + _errors.Count + " error(s) on load:\n  " +
                        string.Join("\n  ", _errors));
        }

        [UnityTest]
        public IEnumerator TheLabLoadsAndRunsWithoutErrors()
        {
            yield return LoadLab();
            AssertNoErrors();
        }

        [UnityTest]
        public IEnumerator TheDesktopRigWinsWhenThereIsNoHeadset()
        {
            yield return LoadLab();

            RigManager manager = RigManager.Instance;
            Assert.IsNotNull(manager, "No RigManager came up.");

            // Nothing here has a headset, and no XR loader starts in a test run, so the
            // auto path must land on desktop. If this ever fails on a machine with a
            // headset attached, that is the auto detection working, not a regression.
            Assert.AreEqual(ActiveRig.Desktop, manager.Mode);
            Assert.IsNotNull(manager.ActiveCamera, "The rig came up without a camera.");
            Assert.IsTrue(manager.ActiveCamera.isActiveAndEnabled);

            AssertNoErrors();
        }

        [UnityTest]
        public IEnumerator ExactlyOneCameraAndListenerAreLive()
        {
            yield return LoadLab();

            int cameras = 0;
            foreach (Camera camera in Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude))
            {
                if (camera.isActiveAndEnabled) cameras++;
            }

            int listeners = 0;
            foreach (AudioListener listener in
                     Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude))
            {
                if (listener.isActiveAndEnabled) listeners++;
            }

            Assert.AreEqual(1, cameras, "Expected one live camera, found " + cameras + ".");
            Assert.AreEqual(1, listeners, "Expected one live audio listener, found " + listeners + ".");
        }

        [UnityTest]
        public IEnumerator EveryInputActionIsBoundAndEnabled()
        {
            yield return LoadLab();

            PivotActions actions = PivotActions.Instance;
            Assert.IsNotNull(actions, "PivotActions never came up.");
            Assert.IsNotNull(actions.Asset, "No actions asset assigned.");

            // Each of these is a control the player is told about in the help overlay.
            // A null one means the asset and the code have drifted apart.
            Assert.IsNotNull(actions.Move, "Move is unbound.");
            Assert.IsNotNull(actions.Look, "Look is unbound.");
            Assert.IsNotNull(actions.Grab, "Grab is unbound.");
            Assert.IsNotNull(actions.FrameTree, "FrameTree is unbound.");
            Assert.IsNotNull(actions.Menu, "Menu is unbound.");
            Assert.IsNotNull(actions.Help, "Help is unbound.");

            Assert.IsTrue(actions.Move.enabled, "The action map never enabled.");
            Assert.IsTrue(actions.Grab.enabled);

            // The help overlay prints these, so an empty one is a blank row on screen.
            Assert.AreNotEqual("-", PivotActions.Describe(actions.Move));
            Assert.AreNotEqual("-", PivotActions.Describe(actions.Grab));
            Assert.AreNotEqual("-", PivotActions.Describe(actions.FrameTree));

            AssertNoErrors();
        }

        [UnityTest]
        public IEnumerator NodesArePickUpAbleAndTheInteractorIsLive()
        {
            yield return LoadLab();

            MouseRayInteractor interactor =
                Object.FindAnyObjectByType<MouseRayInteractor>();
            Assert.IsNotNull(interactor, "No MouseRayInteractor in the running scene.");
            Assert.IsTrue(interactor.isActiveAndEnabled, "The interactor is not enabled.");

            NodeView[] nodes = Object.FindAnyObjectByType<TreeView>().NodeRoot
                .GetComponentsInChildren<NodeView>(false);
            Assert.AreEqual(7, nodes.Length, "Expected the seven seed nodes.");

            for (int i = 0; i < nodes.Length; i++)
            {
                XRGrabInteractable grab = nodes[i].GetComponent<XRGrabInteractable>();
                Assert.IsNotNull(grab, "'" + nodes[i].name + "' is not grabbable.");
                Assert.IsTrue(grab.isActiveAndEnabled);
            }

            AssertNoErrors();
        }

        /// <summary>
        /// Walks the rig with a synthetic input value rather than a real key, which is
        /// enough to prove the movement path is connected end to end: read, accelerate,
        /// clamp, write to the transform.
        /// </summary>
        [UnityTest]
        public IEnumerator TheRigActuallyMovesWhenMoveIsDriven()
        {
            yield return LoadLab();

            DesktopLocomotion locomotion = Object.FindAnyObjectByType<DesktopLocomotion>();
            Assert.IsNotNull(locomotion, "No desktop locomotion in the running scene.");

            Vector3 before = locomotion.transform.position;

            // Measured over elapsed time, not a frame count. Batch mode runs frames as
            // fast as it can, so twenty frames can be two milliseconds of simulation and
            // says nothing about whether movement works.
            const float seconds = 0.6f;
            float startTime = Time.time;
            int frames = 0;
            float peakSpeed = 0f;

            locomotion.DriveForTest(new Vector2(0f, 1f), 0f);
            while (Time.time - startTime < seconds)
            {
                frames++;
                CharacterController live = locomotion.GetComponent<CharacterController>();
                if (live != null) peakSpeed = Mathf.Max(peakSpeed, live.velocity.magnitude);
                yield return null;
            }

            float elapsed = Time.time - startTime;
            locomotion.DriveForTest(Vector2.zero, 0f);

            float travelled = Vector3.Distance(before, locomotion.transform.position);

            // A 2.6 m/s walk with a 0.09 s ramp covers well over a metre in 0.6 s. Half a
            // metre is a floor loose enough to survive a slow machine and still fail hard
            // if the input path is disconnected.
            CharacterController controller = locomotion.GetComponent<CharacterController>();
            string diagnosis = controller == null
                ? " (no CharacterController)"
                : " (elapsed=" + elapsed + "s over " + frames + " frames, peak speed=" +
                  peakSpeed + " m/s, grounded=" + controller.isGrounded +
                  ", flags=" + controller.collisionFlags +
                  ", pos=" + locomotion.transform.position + ")";

            Assert.Greater(travelled, 0.5f,
                "Holding forward for " + seconds + " s moved the rig " + travelled + " m." + diagnosis);

            AssertNoErrors();
        }

        // ---------------------------------------------------------------- live model

        static readonly int[] Seed = { 50, 30, 70, 20, 40, 60, 80 };

        static TreeLab Lab()
        {
            TreeLab lab = Object.FindAnyObjectByType<TreeLab>();
            Assert.IsNotNull(lab, "No TreeLab in the running scene, so nothing owns a model.");
            return lab;
        }

        static string LabelOf(NodeView view)
        {
            TMPro.TextMeshPro label = view.GetComponentInChildren<TMPro.TextMeshPro>(true);
            return label != null ? label.text : null;
        }

        /// <summary>
        /// The seed tree is authored as real spheres, and the model builds the same tree
        /// with the same ids. The first reconcile has to recognise every sphere rather
        /// than replace it, and must not move one: pressing Play looks exactly like the
        /// scene in the Editor.
        /// </summary>
        [UnityTest]
        public IEnumerator TheLiveModelAdoptsTheAuthoredTreeWithoutMovingIt()
        {
            yield return LoadLab();
            TreeLab lab = Lab();

            Assert.AreEqual(7, lab.Count, "The live model should hold the seven seed values.");
            Assert.AreEqual(7, lab.View.NodeCount, "The view should be showing exactly the seven seed nodes.");

            Vector3[] atLoad = new Vector3[Seed.Length];
            for (int i = 0; i < Seed.Length; i++)
            {
                int id = i + 1;
                NodeView view;
                Assert.IsTrue(lab.View.TryGetNode(id, out view), "The view has no node for id " + id + ".");

                // Adopted, not spawned: pooled nodes are clones, authored ones carry their name.
                Assert.AreEqual("Node " + Seed[i], view.name,
                    "Id " + id + " is drawn by '" + view.name + "', not the authored sphere.");
                Assert.AreEqual(Seed[i], lab.Tree.GetById(id).Value);

                Assert.That(Vector3.Distance(view.transform.localPosition, view.BasePosition), Is.LessThan(1e-4f),
                    "'" + view.name + "' is not where the live layout puts it: it would jump on Play.");
                atLoad[i] = view.transform.localPosition;
            }

            yield return new WaitForSeconds(0.6f);

            for (int i = 0; i < Seed.Length; i++)
            {
                NodeView view;
                lab.View.TryGetNode(i + 1, out view);
                Assert.That(Vector3.Distance(view.transform.localPosition, atLoad[i]), Is.LessThan(1e-4f),
                    "'" + view.name + "' moved after load with nothing having changed.");
            }

            AssertNoErrors();
        }

        /// <summary>
        /// The view is reconciling against a live model, not displaying a picture: change
        /// the model and the scene follows, by id, with the new node hanging where a binary
        /// search tree puts it.
        /// </summary>
        [UnityTest]
        public IEnumerator InsertingIntoTheLiveModelGrowsTheTreeOnScreen()
        {
            yield return LoadLab();
            TreeLab lab = Lab();

            int id;
            Assert.IsTrue(lab.TryInsert(45, out id), "Inserting 45 into the seed tree was refused.");
            Assert.AreEqual(8, id, "Ids are handed out in order, so 45 should be node 8.");
            Assert.AreEqual(8, lab.Count);

            yield return new WaitForSeconds(1f);

            NodeView inserted;
            Assert.IsTrue(lab.View.TryGetNode(id, out inserted), "The view never drew node 8.");
            Assert.IsTrue(inserted.isActiveAndEnabled);
            Assert.AreEqual("45", LabelOf(inserted), "Node 8 is labelled '" + LabelOf(inserted) + "'.");

            NodeView forty;
            lab.View.TryGetNode(5, out forty);
            Assert.AreEqual(5, lab.Tree.GetById(id).Parent.Id, "45 should hang under 40.");

            Vector3 local = inserted.transform.localPosition;
            Assert.That(Vector3.Distance(local, inserted.BasePosition), Is.LessThan(0.01f),
                "Node 8 never arrived at its place in the layout.");
            Assert.Greater(local.x, forty.transform.localPosition.x, "45 should sit to the right of 40.");
            Assert.Less(local.y, forty.transform.localPosition.y, "45 should sit a level below 40.");

            bool edge = false;
            foreach (EdgeView candidate in Object.FindObjectsByType<EdgeView>(FindObjectsInactive.Exclude))
            {
                if (candidate.ParentId == 5 && candidate.ChildId == id) edge = true;
            }

            Assert.IsTrue(edge, "No edge was drawn from 40 down to 45.");

            // Deep enough now that the tree has to lift to keep its slots clear of the bench.
            NodeView root;
            lab.View.TryGetNode(1, out root);
            Assert.Greater(root.BasePosition.y, 0.01f, "A height-3 tree should have been lifted a level.");

            AssertNoErrors();
        }

        [UnityTest]
        public IEnumerator FramingTheTreeLooksAtIt()
        {
            yield return LoadLab();

            DesktopLocomotion locomotion = Object.FindAnyObjectByType<DesktopLocomotion>();
            Camera camera = RigManager.Instance.ActiveCamera;
            Assert.IsNotNull(locomotion);
            Assert.IsNotNull(camera);

            NodeView[] nodes = Object.FindAnyObjectByType<TreeView>().NodeRoot
                .GetComponentsInChildren<NodeView>(false);
            Bounds bounds = new Bounds(nodes[0].transform.position, Vector3.zero);
            for (int i = 1; i < nodes.Length; i++) bounds.Encapsulate(nodes[i].transform.position);

            locomotion.Frame(bounds, camera.fieldOfView);
            yield return null;

            // Every node should now be in front of the camera and inside the frustum.
            for (int i = 0; i < nodes.Length; i++)
            {
                Vector3 viewport = camera.WorldToViewportPoint(nodes[i].transform.position);
                Assert.Greater(viewport.z, 0f, "'" + nodes[i].name + "' is behind the camera.");
                Assert.That(viewport.x, Is.InRange(-0.05f, 1.05f), "'" + nodes[i].name + "' is off screen.");
                Assert.That(viewport.y, Is.InRange(-0.05f, 1.05f), "'" + nodes[i].name + "' is off screen.");
            }

            AssertNoErrors();
        }
    }
}
