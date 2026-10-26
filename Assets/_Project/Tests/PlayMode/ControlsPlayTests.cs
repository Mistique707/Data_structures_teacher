using System;
using System.Collections;
using NUnit.Framework;
using Pivot.Interaction;
using Pivot.Structures;
using Pivot.UI;
using Pivot.Utils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Pivot.PlayTests
{
    /// <summary>
    /// Every bound control, driven through the real actions asset with synthetic
    /// devices, exactly as a hand on a mouse and keyboard would drive it.
    ///
    /// This exists because mouse look shipped dead. The rig moved on WASD, the grab
    /// worked, every structural test was green, and yaw never changed — because a
    /// static sensitivity defaulted to zero when nothing had called Settings.Load.
    /// No test had ever moved the mouse. Now one does, and so does one for each of
    /// the other bindings the help overlay claims exist.
    ///
    /// Inherits InputTestFixture, which replaces the live input system with a
    /// controllable one for the duration of each test and restores it afterwards.
    /// </summary>
    public class ControlsPlayTests : InputTestFixture
    {
        const string SceneName = "01_TreeLab";

        Mouse _mouse;
        Keyboard _keyboard;

        public override void Setup()
        {
            base.Setup();

            // The fixture starts with no devices at all. These have to exist before the
            // scene loads, so PivotActions binds to them when it enables its map.
            _mouse = InputSystem.AddDevice<Mouse>();
            _keyboard = InputSystem.AddDevice<Keyboard>();
        }

        IEnumerator LoadLab()
        {
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            for (int i = 0; i < 5; i++) yield return null;
        }

        static DesktopLocomotion Locomotion()
        {
            DesktopLocomotion locomotion = Object.FindAnyObjectByType<DesktopLocomotion>();
            Assert.IsNotNull(locomotion, "No desktop rig in the running scene.");
            return locomotion;
        }

        /// <summary>
        /// Waits until a condition holds, budgeted in SECONDS of game time, and fails
        /// with the message the caller builds if the budget runs out.
        ///
        /// Frames are not a unit. Batchmode runs them as fast as the machine allows, so
        /// "wait 30 frames" is a different amount of time on every run and on every
        /// machine. The failure message is a delegate so it reports the state at the
        /// moment of failure rather than the state before the wait began.
        /// </summary>
        static IEnumerator Until(Func<bool> condition, float budgetSeconds, Func<string> failure)
        {
            float deadline = Time.time + budgetSeconds;
            while (Time.time < deadline)
            {
                if (condition()) yield break;
                yield return null;
            }

            if (!condition())
            {
                Assert.Fail(failure() + "  (waited " + budgetSeconds.ToString("0.##") + " s)");
            }
        }

        /// <summary>Waits a number of seconds of game time.</summary>
        static IEnumerator Seconds(float seconds)
        {
            float deadline = Time.time + seconds;
            while (Time.time < deadline) yield return null;
        }

        /// <summary>
        /// Drives one button edge and does not return until the input layer has seen it.
        ///
        /// Inside a [UnityTest] this is not optional. InputTestFixture.Set forces
        /// queueEventOnly when IsUnityTest() is true, so Press and Release never run
        /// InputSystem.Update themselves — they only queue, and the player loop delivers
        /// whenever it next pumps input. The event is stamped from InputTestRuntime's
        /// own clock, which advances a flat 1/60 s per input update rather than with
        /// Time.time; in batchmode, where frames run as fast as the machine allows, an
        /// edge queued too soon after the previous one carries a timestamp the device
        /// has already passed and is dropped as outdated.
        ///
        /// That is the test runtime's clock, not a bug in the game: real events arrive
        /// with real monotonic timestamps. So two things are made true here rather than
        /// hoped for:
        ///
        ///   - the edge is stamped no earlier than the last event the device accepted,
        ///     so it cannot be discarded as outdated whatever the test clock did;
        ///   - an attempt only ends once the player loop has pumped input at least
        ///     <c>FramesPerAttempt</c> times since the edge was queued. Frames are the
        ///     right unit for that and the wrong unit for time: every frame runs exactly
        ///     one dynamic input update, but under load one long frame can swallow a
        ///     whole slice of game time, and an attempt measured only in seconds could
        ///     end before input had been processed even once.
        ///
        /// If the edge still never lands, the binding or the device really is wrong, and
        /// the failure says which layer it stopped at.
        /// </summary>
        IEnumerator Edge(ButtonControl button, bool press, Func<bool> landed, string what)
        {
            const int Attempts = 8;
            const int FramesPerAttempt = 3;
            const float SecondsPerAttempt = 0.25f;

            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                double stamp = Math.Max(InputState.currentTime, button.device.lastUpdateTime);
                if (press) Press(button, stamp); else Release(button, stamp);

                int queuedOnFrame = Time.frameCount;
                float deadline = Time.time + SecondsPerAttempt;

                while (Time.time < deadline || Time.frameCount - queuedOnFrame < FramesPerAttempt)
                {
                    if (landed()) yield break;
                    yield return null;
                }

                if (landed()) yield break;
            }

            Assert.Fail(what + " never reached the input layer: " + Attempts + " attempts, each " +
                        "given at least " + FramesPerAttempt + " input updates and " +
                        SecondsPerAttempt.ToString("0.##") + " s. " + DescribeInputState(button));
        }

        /// <summary>Where an edge that never landed stopped: device, action, or clock.</summary>
        static string DescribeInputState(ButtonControl button)
        {
            InputAction elevate = PivotActions.Instance != null ? PivotActions.Instance.Elevate : null;
            return "Device: pressed=" + button.isPressed +
                   " enabled=" + button.device.enabled +
                   " lastUpdate=" + button.device.lastUpdateTime.ToString("0.000") +
                   ". Input clock " + InputState.currentTime.ToString("0.000") +
                   ", " + InputSystem.metrics.totalEventCount + " events processed" +
                   ", background " + InputSystem.settings.backgroundBehavior +
                   ". Game time " + Time.time.ToString("0.000") + " on frame " + Time.frameCount +
                   ". Elevate: enabled=" + (elevate != null && elevate.enabled) +
                   " controls=" + (elevate != null ? elevate.controls.Count : -1) +
                   " value=" + (elevate != null ? elevate.ReadValue<float>() : 0f) + ".";
        }

        /// <summary>Presses a button and waits until its action reports it held.</summary>
        IEnumerator PressAction(ButtonControl button, InputAction action, string name)
        {
            yield return Edge(button, true, () => action.IsPressed(), "The " + name + " press");
        }

        /// <summary>Releases a button and waits until its action reports it let go.</summary>
        IEnumerator ReleaseAction(ButtonControl button, InputAction action, string name)
        {
            yield return Edge(button, false, () => !action.IsPressed(), "The " + name + " release");
        }

        /// <summary>A confirmed press followed by a confirmed release.</summary>
        IEnumerator Tap(ButtonControl button, InputAction action, string name)
        {
            yield return PressAction(button, action, name);
            yield return ReleaseAction(button, action, name);
        }

        /// <summary>Elevate is an axis rather than a button, so it is confirmed by value.</summary>
        IEnumerator ElevateEdge(ButtonControl button, bool press, Func<float, bool> reads, string what)
        {
            InputAction elevate = PivotActions.Instance.Elevate;
            yield return Edge(button, press, () => reads(elevate.ReadValue<float>()), what);
        }

        /// <summary>
        /// Puts the rig squarely in front of a node and leaves the CharacterController
        /// disabled so that it stays there.
        ///
        /// The tree hangs in the air above the bench, so standing "in front of" a node
        /// means standing in the air too. With the controller enabled the rig starts
        /// falling immediately, and whether the ray still finds the node comes down to
        /// how long the test takes to reach the click. These tests only passed because
        /// they counted frames and batchmode frames are short; measured in seconds, the
        /// rig falls far enough to miss. Gravity is not what is under test here.
        ///
        /// The camera is placed at the node's own height rather than at a hardcoded eye
        /// height, so it stays aimed if the rig is ever authored differently.
        /// </summary>
        static void AimAt(DesktopLocomotion rig, NodeView node)
        {
            CharacterController controller = rig.GetComponent<CharacterController>();
            controller.enabled = false;

            Transform head = RigManager.Instance.ActiveCamera.transform;
            rig.transform.position =
                node.transform.position - new Vector3(0f, head.localPosition.y, 0.9f);
            rig.transform.rotation = Quaternion.identity;
            head.localRotation = Quaternion.identity;
        }

        /// <summary>The authored node with this name, or a failure naming what is there.</summary>
        static NodeView FindNode(string name)
        {
            NodeView[] all = Object.FindObjectsByType<NodeView>(FindObjectsInactive.Exclude);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == name) return all[i];
            }

            Assert.Fail("No node called '" + name + "' in the running scene (" + all.Length + " present).");
            return null;
        }

        /// <summary>Feeds mouse motion the way the hardware would: a delta per frame.</summary>
        IEnumerator DragMouse(Vector2 perFrame, int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                Set(_mouse.delta, perFrame);
                yield return null;
            }

            Set(_mouse.delta, Vector2.zero);
            yield return null;
        }

        // ------------------------------------------------------------------- look

        [UnityTest]
        public IEnumerator MovingTheMouseTurnsTheView()
        {
            yield return LoadLab();
            DesktopLocomotion rig = Locomotion();

            Assert.IsTrue(rig.Captured, "Cursor should be captured on Play.");

            float yawBefore = rig.transform.eulerAngles.y;

            yield return DragMouse(new Vector2(40f, 0f), 10);

            float yawAfter = rig.transform.eulerAngles.y;
            float turned = Mathf.Abs(Mathf.DeltaAngle(yawBefore, yawAfter));

            Assert.Greater(turned, 5f,
                "Four hundred counts of mouse movement turned the view " + turned +
                " degrees. Sensitivity is " + Settings.MouseSensitivity +
                "; zero here means Settings never loaded.");
        }

        [UnityTest]
        public IEnumerator MouseLookIsNotFrameRateDependent()
        {
            yield return LoadLab();
            DesktopLocomotion rig = Locomotion();
            Assert.IsTrue(rig.Captured);

            // The same total mouse travel, delivered as many small deltas and as few
            // large ones, has to turn the view by the same amount. If look were scaled
            // by deltaTime the two would diverge with frame rate.
            float start = rig.transform.eulerAngles.y;
            yield return DragMouse(new Vector2(10f, 0f), 20);
            float small = Mathf.DeltaAngle(start, rig.transform.eulerAngles.y);

            start = rig.transform.eulerAngles.y;
            yield return DragMouse(new Vector2(100f, 0f), 2);
            float large = Mathf.DeltaAngle(start, rig.transform.eulerAngles.y);

            Assert.That(large, Is.EqualTo(small).Within(0.5f),
                "200 counts as 20x10 turned " + small + " deg but as 2x100 turned " + large + " deg.");
        }

        [UnityTest]
        public IEnumerator PitchIsClampedSoTheViewCannotFlip()
        {
            yield return LoadLab();
            DesktopLocomotion rig = Locomotion();
            Assert.IsTrue(rig.Captured);

            // Far more vertical travel than any clamp allows.
            yield return DragMouse(new Vector2(0f, 500f), 30);

            Transform head = RigManager.Instance.ActiveCamera.transform;
            float pitch = head.localEulerAngles.x;
            if (pitch > 180f) pitch -= 360f;

            Assert.That(Mathf.Abs(pitch), Is.LessThanOrEqualTo(85.5f),
                "Pitch reached " + pitch + " degrees; it should clamp before flipping.");
        }

        // ----------------------------------------------------------------- cursor

        [UnityTest]
        public IEnumerator EscapeReleasesTheCursorAndAClickTakesItBack()
        {
            yield return LoadLab();
            Locomotion();

            Cursor.lockState = CursorLockMode.Locked;
            yield return null;

            DesktopLocomotion rig = Locomotion();

            yield return Tap(_keyboard.escapeKey, PivotActions.Instance.Menu, "Escape");
            yield return Until(() => !rig.Captured, 1f,
                () => "Escape did not release the cursor.");

            yield return Tap(_mouse.leftButton, PivotActions.Instance.Grab, "recapture click");
            yield return Until(() => rig.Captured, 1f,
                () => "Clicking back into the view did not recapture the cursor.");
        }

        [UnityTest]
        public IEnumerator TheRecaptureClickDoesNotAlsoGrab()
        {
            yield return LoadLab();
            MouseRayInteractor interactor = Object.FindAnyObjectByType<MouseRayInteractor>();
            Assert.IsNotNull(interactor);

            // Cursor released, then a single click. That click is spent on recapture and
            // must not fall through to a grab even with a node dead centre.
            DesktopLocomotion rig = Locomotion();
            yield return Tap(_keyboard.escapeKey, PivotActions.Instance.Menu, "Escape");
            yield return Until(() => !rig.Captured, 1f,
                () => "Escape did not release the cursor.");

            AimAt(rig, FindNode("Node 50"));
            yield return Seconds(0.1f);

            yield return PressAction(_mouse.leftButton, PivotActions.Instance.Grab, "recapture click");
            yield return Until(() => rig.Captured, 1f, () => "The click did not recapture.");
            yield return ReleaseAction(_mouse.leftButton, PivotActions.Instance.Grab, "recapture click");
            yield return Seconds(0.1f);

            Assert.IsFalse(interactor.hasSelection,
                "The click that recaptured the cursor also grabbed something.");

            // And the NEXT click, with the cursor already captured, must grab.
            yield return PressAction(_mouse.leftButton, PivotActions.Instance.Grab, "grab click");
            yield return Until(() => interactor.hasSelection, 1f,
                () => "A second click, cursor captured, did not grab.");
            yield return ReleaseAction(_mouse.leftButton, PivotActions.Instance.Grab, "grab click");
            yield return Until(() => !interactor.hasSelection, 1f,
                () => "Releasing the button did not drop the node.");
        }

        // ----------------------------------------------------------------- stance

        [UnityTest]
        public IEnumerator CrouchDropsTheEyesAndSpringsBackOnRelease()
        {
            yield return LoadLab();
            Transform head = RigManager.Instance.ActiveCamera.transform;

            float standing = head.localPosition.y;

            // Four waits, so four things can fail by name: the press arriving, the
            // eyes dropping, the release arriving, and the eyes returning. The single
            // assertion this replaced had to guess between them.
            yield return ElevateEdge(_keyboard.leftCtrlKey, true, v => v < -0.5f, "The crouch press");

            yield return Until(
                () => head.localPosition.y < standing - 0.3f, 1f,
                () => "Holding crouch dropped the eyes only " +
                      (standing - head.localPosition.y) + " m.");

            yield return ElevateEdge(_keyboard.leftCtrlKey, false, v => v > -0.5f, "The crouch release");

            // From the moment the release lands, the stance gets this long to arrive.
            // The budget is in seconds because the settle is in seconds; how many frames
            // that takes is the machine's business, not the test's.
            yield return Until(
                () => Mathf.Abs(head.localPosition.y - standing) < 0.01f, 1f,
                () => "Eyes did not return to standing after the release landed. They sit " +
                      "at " + head.localPosition.y + "; standing is " + standing + ".");
        }

        [UnityTest]
        public IEnumerator StretchRaisesTheEyesAndCannotBeHeldAsAHover()
        {
            yield return LoadLab();
            Transform head = RigManager.Instance.ActiveCamera.transform;
            float standing = head.localPosition.y;

            yield return ElevateEdge(_keyboard.spaceKey, true, v => v > 0.5f, "The stretch press");

            // Far longer than the settle, so what is measured next is a resting height
            // rather than a moment during the rise.
            yield return Seconds(1.5f);
            float settled = head.localPosition.y;
            Assert.Greater(settled, standing + 0.15f, "Space did not raise the eyes.");

            // Held, it must stay where it stopped. A hover would keep climbing.
            yield return Seconds(1f);
            Assert.That(head.localPosition.y, Is.EqualTo(settled).Within(0.002f),
                "Holding Space kept climbing; that is a hover, not a stretch.");

            yield return ElevateEdge(_keyboard.spaceKey, false, v => v < 0.5f, "The stretch release");

            yield return Until(
                () => Mathf.Abs(head.localPosition.y - standing) < 0.01f, 1f,
                () => "Eyes did not return to standing after releasing Space. They sit at " +
                      head.localPosition.y + "; standing is " + standing + ".");
        }

        // ------------------------------------------------------------- framing

        [UnityTest]
        public IEnumerator PressingFFramesTheWholeTree()
        {
            yield return LoadLab();
            DesktopLocomotion rig = Locomotion();

            // Walk off somewhere the tree is out of view first, so framing has to do
            // real work rather than pass because the start position already sees it.
            CharacterController controller = rig.GetComponent<CharacterController>();
            controller.enabled = false;
            rig.transform.position = new Vector3(3.5f, 0.08f, 3.5f);
            rig.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            controller.enabled = true;
            yield return null;

            yield return Tap(_keyboard.fKey, PivotActions.Instance.FrameTree, "F");
            yield return Seconds(0.1f);

            Camera camera = RigManager.Instance.ActiveCamera;
            NodeView[] nodes = Object.FindObjectsByType<NodeView>(FindObjectsInactive.Exclude);
            Assert.Greater(nodes.Length, 0);

            for (int i = 0; i < nodes.Length; i++)
            {
                Vector3 v = camera.WorldToViewportPoint(nodes[i].transform.position);
                Assert.Greater(v.z, 0f, "'" + nodes[i].name + "' is behind the camera after F.");
                Assert.That(v.x, Is.InRange(-0.05f, 1.05f), "'" + nodes[i].name + "' is off screen after F.");
                Assert.That(v.y, Is.InRange(-0.05f, 1.05f), "'" + nodes[i].name + "' is off screen after F.");
            }
        }

        // ---------------------------------------------------------------- help

        [UnityTest]
        public IEnumerator F1TogglesTheHelpOverlay()
        {
            yield return LoadLab();
            HelpOverlay help = Object.FindAnyObjectByType<HelpOverlay>();
            Assert.IsNotNull(help, "No HelpOverlay in the running scene.");

            bool before = help.IsVisible;

            yield return Tap(_keyboard.f1Key, PivotActions.Instance.Help, "F1");
            yield return Until(() => help.IsVisible != before, 1f,
                () => "F1 did not toggle the help overlay.");

            yield return Tap(_keyboard.f1Key, PivotActions.Instance.Help, "F1");
            yield return Until(() => help.IsVisible == before, 1f,
                () => "A second F1 did not toggle it back.");
        }

        [UnityTest]
        public IEnumerator TheHelpOverlayOnlyListsControlsThatDoSomething()
        {
            yield return LoadLab();
            HelpOverlay help = Object.FindAnyObjectByType<HelpOverlay>();
            string text = help.CurrentText;

            // What it draws is exactly its declared rows, in order. Which of those rows
            // are allowed to exist at all is HelpOverlayRowTests' job: it checks each
            // one against the code that reads the action.
            string[] lines = text.TrimEnd('\n').Split('\n');
            Assert.AreEqual(HelpOverlay.Rows.Length, lines.Length,
                "The overlay drew " + lines.Length + " rows but declares " + HelpOverlay.Rows.Length + ".");

            for (int i = 0; i < lines.Length; i++)
            {
                StringAssert.EndsWith(HelpOverlay.Rows[i].Label, lines[i]);

                // Each key is read from the asset, so a blank one means a binding went missing.
                Assert.IsFalse(lines[i].StartsWith("-"), "A help row has no binding: '" + lines[i].Trim() + "'.");
            }

            // The three that used to be listed while nothing read them.
            StringAssert.DoesNotContain("Step", text, "Step is listed, and nothing reads it.");
            StringAssert.DoesNotContain("Look (hold)", text, "HoldLook is listed, and nothing reads it.");
            StringAssert.DoesNotContain("Look (toggle)", text, "ToggleLook is listed, and nothing reads it.");
        }

        // ----------------------------------------------------------- crosshair

        /// <summary>
        /// The crosshair reads the interactor, not the mouse: it says what a click would do
        /// right now. Driven through the real button and the real Escape, it has to go
        /// idle over nothing, open over a node, close while holding, and vanish when the
        /// cursor is released and the ray no longer comes from the screen centre.
        /// </summary>
        [UnityTest]
        public IEnumerator TheCrosshairShowsWhatAClickWouldGrab()
        {
            yield return LoadLab();
            Crosshair crosshair = Object.FindAnyObjectByType<Crosshair>();
            Assert.IsNotNull(crosshair, "No crosshair under the desktop rig.");

            DesktopLocomotion rig = Locomotion();
            MouseRayInteractor interactor = Object.FindAnyObjectByType<MouseRayInteractor>();

            // Facing away from the bench, nothing grabbable is under the centre.
            CharacterController controller = rig.GetComponent<CharacterController>();
            controller.enabled = false;
            rig.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            yield return Until(() => crosshair.Current == Crosshair.State.Idle, 1f,
                () => "Facing nothing, the crosshair reads " + crosshair.Current + ".");

            AimAt(rig, FindNode("Node 50"));
            yield return Until(() => crosshair.Current == Crosshair.State.Hover, 1f,
                () => "Over a node, the crosshair reads " + crosshair.Current + ".");

            yield return PressAction(_mouse.leftButton, PivotActions.Instance.Grab, "grab click");
            yield return Until(() => interactor.hasSelection, 1f, () => "The click did not grab the node.");
            yield return Until(() => crosshair.Current == Crosshair.State.Holding, 1f,
                () => "Holding a node, the crosshair reads " + crosshair.Current + ".");

            yield return ReleaseAction(_mouse.leftButton, PivotActions.Instance.Grab, "grab click");
            yield return Until(() => crosshair.Current != Crosshair.State.Holding, 1f,
                () => "Let go, the crosshair still reads Holding.");

            yield return Tap(_keyboard.escapeKey, PivotActions.Instance.Menu, "Escape");
            yield return Until(() => crosshair.Current == Crosshair.State.Hidden, 1f,
                () => "With the cursor released, the crosshair reads " + crosshair.Current + ".");
        }

        // -------------------------------------------------------------- scroll

        [UnityTest]
        public IEnumerator ScrollWhileHoldingPushesTheNodeAway()
        {
            yield return LoadLab();
            MouseRayInteractor interactor = Object.FindAnyObjectByType<MouseRayInteractor>();
            DesktopLocomotion rig = Locomotion();

            // Stand squarely in front of the root, then grab it through the real button.
            AimAt(rig, FindNode("Node 50"));
            yield return Seconds(0.1f);
            Assert.IsTrue(rig.Captured, "Cursor should be captured on Play.");

            yield return PressAction(_mouse.leftButton, PivotActions.Instance.Grab, "grab click");
            yield return Until(() => interactor.hasSelection, 1f,
                () => "Left button did not grab the node in front of the camera.");

            float before = interactor.HoldDistance;

            Set(_mouse.scroll, new Vector2(0f, 120f));
            yield return null;
            Set(_mouse.scroll, Vector2.zero);
            yield return null;

            Assert.Greater(interactor.HoldDistance, before,
                "Scrolling up while holding did not push the node further away.");

            yield return ReleaseAction(_mouse.leftButton, PivotActions.Instance.Grab, "grab click");
            yield return Until(() => !interactor.hasSelection, 1f,
                () => "Releasing the button did not drop the node.");
        }
    }
}
