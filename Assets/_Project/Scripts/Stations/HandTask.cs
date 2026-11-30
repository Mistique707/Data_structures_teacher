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
    /// something a hand does, and what to tell the learner beforehand.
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

        /// <summary>An element lit while the task waits, to show what it is about. 0 for none.</summary>
        public readonly int Focus;

        public readonly string Prompt;

        HandTask(HandKind kind, int element, int target, int other, int otherTarget, int focus, string prompt)
        {
            Kind = kind;
            Element = element;
            Target = target;
            Other = other;
            OtherTarget = otherTarget;
            Focus = focus;
            Prompt = prompt;
        }

        public static HandTask Pick(int element, string prompt, int focus = 0)
        {
            return new HandTask(HandKind.Pick, element, Station.NoTarget, 0, Station.NoTarget, focus, prompt);
        }

        public static HandTask Move(int element, int target, string prompt, int focus = 0)
        {
            return new HandTask(HandKind.Move, element, target, 0, Station.NoTarget, focus, prompt);
        }

        /// <summary>Two elements trade places: either may be dragged onto the other's.</summary>
        public static HandTask Swap(int a, int placeOfB, int b, int placeOfA, string prompt)
        {
            return new HandTask(HandKind.Move, a, placeOfB, b, placeOfA, 0, prompt);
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
