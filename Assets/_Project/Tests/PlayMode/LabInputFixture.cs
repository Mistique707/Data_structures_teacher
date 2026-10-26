using System;
using System.Collections;
using NUnit.Framework;
using Pivot.Interaction;
using Pivot.Structures;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Pivot.PlayTests
{
    /// <summary>
    /// What every test that drives the lab through a synthetic mouse and keyboard needs:
    /// the devices, the scene, waits measured in seconds, and button edges that are
    /// confirmed to have landed before anything is asserted about them.
    ///
    /// Inherits InputTestFixture, which replaces the live input system with a
    /// controllable one for the duration of each test and restores it afterwards.
    /// </summary>
    public abstract class LabInputFixture : InputTestFixture
    {
        protected const string SceneName = "01_TreeLab";

        protected Mouse _mouse;
        protected Keyboard _keyboard;

        public override void Setup()
        {
            base.Setup();
            EditModeTransitionGuard.Suspend();

            // The fixture starts with no devices at all. These have to exist before the
            // scene loads, so PivotActions binds to them when it enables its map.
            _mouse = InputSystem.AddDevice<Mouse>();
            _keyboard = InputSystem.AddDevice<Keyboard>();
        }

        public override void TearDown()
        {
            EditModeTransitionGuard.Restore();
            base.TearDown();
        }

        protected static IEnumerator LoadLab()
        {
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            for (int i = 0; i < 5; i++) yield return null;
        }

        protected static DesktopLocomotion Locomotion()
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
        protected static IEnumerator Until(Func<bool> condition, float budgetSeconds, Func<string> failure)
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
        protected static IEnumerator Seconds(float seconds)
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
        protected IEnumerator Edge(ButtonControl button, bool press, Func<bool> landed, string what)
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
        protected IEnumerator PressAction(ButtonControl button, InputAction action, string name)
        {
            yield return Edge(button, true, () => action.IsPressed(), "The " + name + " press");
        }

        /// <summary>Releases a button and waits until its action reports it let go.</summary>
        protected IEnumerator ReleaseAction(ButtonControl button, InputAction action, string name)
        {
            yield return Edge(button, false, () => !action.IsPressed(), "The " + name + " release");
        }

        /// <summary>A confirmed press followed by a confirmed release.</summary>
        protected IEnumerator Tap(ButtonControl button, InputAction action, string name)
        {
            yield return PressAction(button, action, name);
            yield return ReleaseAction(button, action, name);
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
        protected static void AimAt(DesktopLocomotion rig, NodeView node)
        {
            AimAt(rig, node.transform);
        }

        protected static void AimAt(DesktopLocomotion rig, Transform target)
        {
            CharacterController controller = rig.GetComponent<CharacterController>();
            controller.enabled = false;

            Transform head = RigManager.Instance.ActiveCamera.transform;
            rig.transform.position =
                target.position - new Vector3(0f, head.localPosition.y, 0.9f);
            rig.transform.rotation = Quaternion.identity;
            head.localRotation = Quaternion.identity;
        }

        /// <summary>
        /// Turns the view to look straight at a point, as the mouse would: yaw on the body,
        /// pitch on the head. Anything held rides the centre ray, so this is also how a
        /// carried value is lined up with something.
        /// </summary>
        protected static void LookAt(DesktopLocomotion rig, Vector3 target)
        {
            Transform head = RigManager.Instance.ActiveCamera.transform;
            Vector3 to = target - head.position;
            float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;

            rig.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            head.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        /// <summary>Stands in front of a node of the tree and picks it up with the real button.</summary>
        protected IEnumerator HoldTreeNode(TreeView view, string name)
        {
            AimAt(Locomotion(), FindNode(name));
            yield return Seconds(0.1f);
            yield return PressAction(_mouse.leftButton, PivotActions.Instance.Grab, "grab click");
            yield return Until(() => view.HeldNodeId() != 0, 1f, () => "Pressing on " + name + " did not pick it up.");
        }

        /// <summary>Lets go of whatever node of the tree is held, with the real button.</summary>
        protected IEnumerator LetGoOfTreeNode(TreeView view)
        {
            yield return ReleaseAction(_mouse.leftButton, PivotActions.Instance.Grab, "grab click");
            yield return Until(() => view.HeldNodeId() == 0, 1f, () => "Letting go did not drop the node.");
        }

        /// <summary>The authored node with this name, or a failure naming what is there.</summary>
        protected static NodeView FindNode(string name)
        {
            NodeView[] all = Object.FindObjectsByType<NodeView>(FindObjectsInactive.Exclude);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == name) return all[i];
            }

            Assert.Fail("No node called '" + name + "' in the running scene (" + all.Length + " present).");
            return null;
        }
    }
}
