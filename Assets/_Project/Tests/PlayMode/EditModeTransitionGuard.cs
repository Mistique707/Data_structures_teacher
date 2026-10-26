using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Pivot.PlayTests
{
    /// <summary>
    /// Switches off, for the length of one test, the Editor's guard that throws away input
    /// queued while it was switching from Edit Mode to Play Mode.
    ///
    /// The guard keeps two timestamps from the real Editor clock, taken when Edit Mode was
    /// left and when Play Mode was entered, and drops every state event whose time falls
    /// between them. InputTestFixture runs its own clock instead: it starts near zero for
    /// every test and gains a sixtieth of a second each frame, so in batch mode, where
    /// frames are short, a long test's clock sweeps through tens of seconds and can land in
    /// that window. While it is there, every key press and release a test queues is silently
    /// discarded. The device never sees it, so the action never moves, and the test fails
    /// at whatever it was waiting for. Measured: an O press at input time 44.6 s, eight
    /// attempts, none processed. Which test it hits depends on how long the Editor took to
    /// start, so it read as a flake.
    ///
    /// The window means nothing on the test clock, so the guard is disabled for the test and
    /// the Editor's values are put back afterwards. The fields are internal to the Input
    /// System, hence reflection; if a package update renames them this throws at setup,
    /// rather than letting the old failure come back unnoticed.
    /// </summary>
    static class EditModeTransitionGuard
    {
        static readonly FieldInfo SystemObjectField =
            typeof(InputSystem).GetField("s_SystemObject", BindingFlags.NonPublic | BindingFlags.Static);

        static double _exit;
        static double _enter;
        static object _systemObject;

        public static void Suspend()
        {
            if (SystemObjectField == null)
                throw new InvalidOperationException("InputSystem.s_SystemObject not found; the edit-mode guard cannot be suspended.");

            _systemObject = SystemObjectField.GetValue(null);
            if (_systemObject == null) return;

            FieldInfo exit = Field("exitEditModeTime");
            FieldInfo enter = Field("enterPlayModeTime");
            _exit = (double)exit.GetValue(_systemObject);
            _enter = (double)enter.GetValue(_systemObject);

            Debug.Log("[input-window] edit-to-play window " + _exit.ToString("0.000") + " .. " +
                      _enter.ToString("0.000") + " s; suspended for this test.");

            exit.SetValue(_systemObject, 0.0);
        }

        public static void Restore()
        {
            if (_systemObject == null) return;

            Debug.Log("[input-window] test ended at input time " + InputState.currentTime.ToString("0.000") + " s.");
            Field("exitEditModeTime").SetValue(_systemObject, _exit);
            Field("enterPlayModeTime").SetValue(_systemObject, _enter);
            _systemObject = null;
        }

        static FieldInfo Field(string name)
        {
            FieldInfo field = _systemObject.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance);
            if (field == null)
                throw new InvalidOperationException("InputSystemObject." + name + " not found; the edit-mode guard cannot be suspended.");
            return field;
        }
    }
}
