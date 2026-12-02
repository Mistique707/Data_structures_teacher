using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using Pivot.Interaction;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Pivot.PlayTests
{
    /// <summary>
    /// Fails if any action in PivotInput.inputactions is never driven by a test.
    ///
    /// This exists because the suite was fully green while mouse look was dead. Every
    /// structural test passed, the rig walked, the grab worked, and the yaw never moved,
    /// because no test had ever moved the mouse. A green suite that has never touched a
    /// control is not evidence that the control works, only evidence that nobody looked.
    ///
    /// Three things are asserted, and they fail differently on purpose:
    ///
    ///   - every action in the asset has a driver in the table below. Add an action and
    ///     forget the driver and this goes red naming the action, rather than quietly
    ///     leaving a control untested for ever.
    ///   - driving it makes the action observably change. Rebind it to a control nothing
    ///     touches, or misspell a path, and the value never moves.
    ///   - no driver names an action the asset no longer has, which would otherwise rot
    ///     into a test that drives nothing at all.
    ///
    /// What this deliberately does not assert is that the action does anything useful —
    /// that is each feature test's job. This guards the layer underneath them.
    /// </summary>
    public class InputCoverageTests : InputTestFixture
    {
        const string SceneName = "01_TreeLab";
        const string MapName = "Desktop";

        Mouse _mouse;
        Keyboard _keyboard;
        InputActionAsset _probe;

        public override void Setup()
        {
            base.Setup();
            EditModeTransitionGuard.Suspend();

            _mouse = InputSystem.AddDevice<Mouse>();
            _keyboard = InputSystem.AddDevice<Keyboard>();
        }

        public override void TearDown()
        {
            if (_probe != null)
            {
                _probe.Disable();
                Object.DestroyImmediate(_probe);
                _probe = null;
            }

            EditModeTransitionGuard.Restore();
            base.TearDown();
        }

        // ------------------------------------------------------------------ the guard

        [UnityTest]
        public IEnumerator EveryActionInTheAssetIsDrivenByATest()
        {
            yield return LoadLab();

            InputActionAsset shipped = PivotActions.Instance.Asset;
            Assert.IsNotNull(shipped, "The rig has no actions asset, so there is nothing to cover.");

            // Drive a private copy of the shipped asset rather than the asset itself.
            //
            // An InputActionAsset is a ScriptableObject, so one instance is shared by
            // every test in the run, and it caches the controls its bindings resolved to.
            // InputTestFixture tears the whole input system down and rebuilds it between
            // tests, which leaves that cache pointing at devices that no longer exist —
            // and it does not recover: measured here, a Disable()/Enable() cycle on the
            // shared map left every action resolving to 0 controls both before and after.
            // A fresh instance has never been enabled, so it resolves cleanly against the
            // devices this fixture created.
            //
            // The copy is a faithful subject: it carries the same binding paths as the
            // file on disk, which is what this guard is about. That the running scene is
            // wired to the real asset is ControlsPlayTests' business.
            _probe = Object.Instantiate(shipped);
            _probe.name = shipped.name + " (coverage probe)";

            InputActionMap map = _probe.FindActionMap(MapName, false);
            Assert.IsNotNull(map, "PivotInput.inputactions has no '" + MapName + "' map.");

            map.Enable();
            yield return Seconds(0.1f);

            Dictionary<string, Func<InputAction, IEnumerator>> drivers = Drivers();

            // 1. Every action in the asset has a driver.
            List<string> undriven = new List<string>();
            for (int i = 0; i < map.actions.Count; i++)
            {
                if (!drivers.ContainsKey(map.actions[i].name)) undriven.Add(map.actions[i].name);
            }

            Assert.IsEmpty(undriven, Report(
                "These actions exist in PivotInput.inputactions but no PlayMode test drives them",
                undriven,
                "Add a driver to InputCoverageTests.Drivers() and a feature test that proves " +
                "the action does something. An action nothing drives is an action that can " +
                "die silently, which is exactly how mouse look shipped dead."));

            // 2. No driver names an action that is gone.
            List<string> stale = new List<string>();
            foreach (KeyValuePair<string, Func<InputAction, IEnumerator>> entry in drivers)
            {
                if (map.FindAction(entry.Key, false) == null) stale.Add(entry.Key);
            }

            Assert.IsEmpty(stale, Report(
                "These drivers name actions that are not in the '" + MapName + "' map any more",
                stale,
                "Delete the driver, or restore the binding it was written for."));

            // 3. Every action resolves to at least one live control. An action can be
            //    enabled, bound and connected to nothing — that is what a stale
            //    resolution looks like, and it reads exactly like a dead control.
            List<string> unresolved = new List<string>();
            for (int i = 0; i < map.actions.Count; i++)
            {
                InputAction action = map.actions[i];
                if (action.controls.Count == 0)
                {
                    unresolved.Add(action.name + "  (" + Bindings(action) + ")");
                }
            }

            Assert.IsEmpty(unresolved, Report(
                "These actions are enabled but resolve to no control at all",
                unresolved,
                "The binding path names a device or control that is not present. " +
                "Devices in this fixture: " + DeviceList() + "."));

            // 4. Driving each one actually moves it.
            List<string> silent = new List<string>();
            for (int i = 0; i < map.actions.Count; i++)
            {
                InputAction action = map.actions[i];

                bool observed = false;
                IEnumerator driver = drivers[action.name](action);
                while (driver.MoveNext())
                {
                    if (driver.Current is bool && (bool)driver.Current) observed = true;
                    yield return driver.Current is bool ? null : driver.Current;
                }

                if (!observed)
                {
                    silent.Add(action.name + "  (" + Bindings(action) + ")  enabled=" +
                               action.enabled + " resolvedControls=" + action.controls.Count +
                               " value=" + (action.activeControl != null ? "live" : "none") +
                               " mapEnabled=" + map.enabled);
                }

                // Let one control's side effects finish before the next driver runs.
                yield return Seconds(0.1f);
            }

            Assert.IsEmpty(silent, Report(
                "These actions never changed value when their own binding was driven",
                silent,
                "The binding in the asset and the control the driver touches have come " +
                "apart. This is the shape mouse look failed in: bound, reachable, and " +
                "never actually reached."));
        }

        // ----------------------------------------------------------------- the drivers

        /// <summary>
        /// One entry per action, each touching the control the asset actually binds and
        /// each yielding true once it has seen the action move. Kept deliberately dumb:
        /// a driver proves the wire is live, nothing more.
        /// </summary>
        Dictionary<string, Func<InputAction, IEnumerator>> Drivers()
        {
            return new Dictionary<string, Func<InputAction, IEnumerator>>(StringComparer.Ordinal)
            {
                { "Move", a => HoldKey(_keyboard.wKey, a, Vector2Moved) },
                { "Look", a => Feed(_mouse.delta, new Vector2(8f, 0f), a, Vector2Moved) },
                { "Elevate", a => HoldKey(_keyboard.leftCtrlKey, a, AxisMoved) },
                { "Sprint", a => HoldKey(_keyboard.leftShiftKey, a, Held) },
                { "HoldLook", a => HoldButton(_mouse.rightButton, a, Held) },
                { "ToggleLook", a => HoldKey(_keyboard.tabKey, a, Held) },
                { "Grab", a => HoldButton(_mouse.leftButton, a, Held) },
                { "Push", a => Feed(_mouse.scroll, new Vector2(0f, 120f), a, AxisMoved) },
                { "RotateHeld", a => HoldKey(_keyboard.eKey, a, AxisMoved) },
                { "FrameTree", a => HoldKey(_keyboard.fKey, a, Held) },
                { "Step", a => HoldKey(_keyboard.enterKey, a, Held) },
                { "ToggleMode", a => HoldKey(_keyboard.mKey, a, Held) },
                { "Title", a => HoldKey(_keyboard.hKey, a, Held) },
                { "Guide", a => HoldKey(_keyboard.gKey, a, Held) },
                { "Menu", a => HoldKey(_keyboard.escapeKey, a, Held) },
                { "Help", a => HoldKey(_keyboard.f1Key, a, Held) },
                { "Traverse", a => HoldKey(_keyboard.tKey, a, Held) },
                { "Undo", a => HoldKey(_keyboard.zKey, a, Held) },
                { "Redo", a => HoldKey(_keyboard.yKey, a, Held) },
                { "Reset", a => HoldKey(_keyboard.rKey, a, Held) },
                { "OrderLesson", a => HoldKey(_keyboard.oKey, a, Held) },
                { "NextStation", a => HoldKey(_keyboard.nKey, a, Held) },
            };
        }

        static bool Held(InputAction a) { return a.IsPressed(); }

        static bool AxisMoved(InputAction a) { return Mathf.Abs(a.ReadValue<float>()) > 0.01f; }

        static bool Vector2Moved(InputAction a) { return a.ReadValue<Vector2>().sqrMagnitude > 0.01f; }

        /// <summary>
        /// Holds a button down until the action reflects it, yields true, then lets go.
        ///
        /// The press is re-queued while it has not landed. Inside a [UnityTest],
        /// InputTestFixture.Set forces queueEventOnly, so Press only queues an event and
        /// never runs InputSystem.Update itself; the event is stamped from
        /// InputTestRuntime's clock, which advances a flat 1/60 s per input update rather
        /// than with Time.time, and an edge queued too soon after the previous one carries
        /// a timestamp the device has already passed and is dropped as outdated.
        /// </summary>
        IEnumerator HoldButton(ButtonControl button, InputAction action, Func<InputAction, bool> moved)
        {
            bool seen = false;

            for (int attempt = 0; attempt < 8 && !seen; attempt++)
            {
                Press(button);

                float deadline = Time.time + 0.25f;
                while (Time.time < deadline && !seen)
                {
                    if (moved(action)) seen = true;
                    else yield return null;
                }
            }

            if (seen) yield return true;

            for (int attempt = 0; attempt < 8; attempt++)
            {
                Release(button);

                float deadline = Time.time + 0.25f;
                while (Time.time < deadline)
                {
                    if (!action.IsPressed()) yield break;
                    yield return null;
                }
            }
        }

        IEnumerator HoldKey(KeyControl key, InputAction action, Func<InputAction, bool> moved)
        {
            return HoldButton(key, action, moved);
        }

        /// <summary>Feeds a delta-style control every frame, the way hardware does.</summary>
        IEnumerator Feed(Vector2Control control, Vector2 perFrame, InputAction action,
                         Func<InputAction, bool> moved)
        {
            bool seen = false;
            float deadline = Time.time + 1f;

            while (Time.time < deadline && !seen)
            {
                Set(control, perFrame);
                yield return null;
                if (moved(action)) seen = true;
            }

            Set(control, Vector2.zero);
            yield return null;

            if (seen) yield return true;
        }

        // ---------------------------------------------------------------------- helpers

        IEnumerator LoadLab()
        {
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            yield return Seconds(0.2f);
        }

        /// <summary>
        /// Waits a number of seconds of game time. Frames are not a unit: batchmode runs
        /// them as fast as the machine allows, so a frame count is a different amount of
        /// time on every run.
        /// </summary>
        static IEnumerator Seconds(float seconds)
        {
            float deadline = Time.time + seconds;
            while (Time.time < deadline) yield return null;
        }

        static string DeviceList()
        {
            StringBuilder builder = new StringBuilder();
            foreach (InputDevice device in InputSystem.devices)
            {
                if (builder.Length > 0) builder.Append(", ");
                builder.Append(device.name);
            }

            return builder.Length > 0 ? builder.ToString() : "none";
        }

        static string Bindings(InputAction action)
        {
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < action.bindings.Count; i++)
            {
                if (action.bindings[i].isComposite) continue;

                if (builder.Length > 0) builder.Append(", ");
                builder.Append(action.bindings[i].path);
            }

            return builder.Length > 0 ? builder.ToString() : "no bindings at all";
        }

        static string Report(string headline, IReadOnlyList<string> items, string advice)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(headline).Append(':').AppendLine();
            for (int i = 0; i < items.Count; i++) builder.Append("  - ").AppendLine(items[i]);
            builder.AppendLine().Append(advice);
            return builder.ToString();
        }
    }
}
