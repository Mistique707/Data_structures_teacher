namespace Pivot.Stations
{
    public enum HandKind
    {
        /// <summary>Grab the element the algorithm deals with next. It does not move.</summary>
        Pick,

        /// <summary>Drag the element to a target: a slot, another element's place, or the bin.</summary>
        Move
    }

    /// <summary>
    /// One step of an operation, done by hand instead of shown. The station still runs the
    /// real model, so it knows the right answer; this says what that answer looks like as
    /// something a hand does, and how to tell a beginner about it: what to do, in one short
    /// line with the key items picked out, and why, in plain words.
    ///
    /// Targets are numbers each station defines for its own drop places (a slot index, a
    /// bucket), plus <see cref="Station.OutTarget"/> for the bin.
    /// </summary>
    public readonly struct HandTask
    {
        public readonly HandKind Kind;
        public readonly int Element;
        public readonly int Target;

        /// <summary>For a swap: the other element, which may be dragged instead, to <see cref="OtherTarget"/>.</summary>
        public readonly int Other;

        public readonly int OtherTarget;

        /// <summary>Elements lit while the task waits, to show what it is about. 0 for none.</summary>
        public readonly int Focus;

        public readonly int FocusToo;

        /// <summary>What to do, in one short line.</summary>
        public readonly string Action;

        /// <summary>Why, in plain words: the rule the step follows.</summary>
        public readonly string Why;

        HandTask(HandKind kind, int element, int target, int other, int otherTarget, int focus, int focusToo, string action,
            string why)
        {
            Kind = kind;
            Element = element;
            Target = target;
            Other = other;
            OtherTarget = otherTarget;
            Focus = focus;
            FocusToo = focusToo;
            Action = action;
            Why = why;
        }

        /// <summary>The action and the reason as one line, for anything that shows a single line.</summary>
        public string Prompt
        {
            get { return string.IsNullOrEmpty(Why) ? Action : Action + " " + Why; }
        }

        public static HandTask Pick(int element, string action, string why, int focus = 0)
        {
            return new HandTask(HandKind.Pick, element, Station.NoTarget, 0, Station.NoTarget, focus, 0, action, why);
        }

        public static HandTask Move(int element, int target, string action, string why, int focus = 0, int focusToo = 0)
        {
            return new HandTask(HandKind.Move, element, target, 0, Station.NoTarget, focus, focusToo, action, why);
        }

        /// <summary>Two elements trade places: either may be dragged onto the other's.</summary>
        public static HandTask Swap(int a, int placeOfB, int b, int placeOfA, string action, string why)
        {
            return new HandTask(HandKind.Move, a, placeOfB, b, placeOfA, 0, 0, action, why);
        }

        /// <summary>Whether this element is one the task lets the hand move.</summary>
        public bool Moves(int id)
        {
            return Kind == HandKind.Move && id != 0 && (id == Element || id == Other);
        }

        /// <summary>Whether dropping this element on this target does the task.</summary>
        public bool Accepts(int id, int target)
        {
            if (target == Station.NoTarget) return false;
            return (id == Element && target == Target) || (Other != 0 && id == Other && target == OtherTarget);
        }
    }
}
