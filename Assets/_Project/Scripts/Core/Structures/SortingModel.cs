using System.Collections.Generic;

namespace Pivot.Core
{
    /// <summary>
    /// An array of items to sort and search. Each item keeps its id wherever it moves, so
    /// the view can follow one value through a whole sort.
    ///
    /// Every sort narrates its comparisons and its moves. A compare that moves something is
    /// narrated as the swap it causes, and an item that reaches its final slot is a Found
    /// step.
    ///
    /// Quick sort and merge sort divide the array and sort each part on its own, so they also
    /// narrate where each part sits in the splitting: their Place steps carry a depth, 0 for
    /// the whole array, 1 for a half, and so on down. The view draws each depth as a row, so
    /// the parts can be seen coming apart and, for merge sort, being merged back up.
    /// </summary>
    public sealed class SortingModel
    {
        readonly int[] _ids;
        readonly int[] _values;
        readonly int[] _start;
        readonly int[] _merged;
        int _nextId = 1;
        int _scrambles;

        public SortingModel(IReadOnlyList<int> values)
        {
            _ids = new int[values.Count];
            _values = new int[values.Count];
            _start = new int[values.Count];
            _merged = new int[values.Count];
            for (int i = 0; i < values.Count; i++) _start[i] = values[i];
            Reset();
        }

        public int Count
        {
            get { return _ids.Length; }
        }

        public int IdAt(int slot)
        {
            return _ids[slot];
        }

        public int ValueAt(int slot)
        {
            return _values[slot];
        }

        /// <summary>The value of the item with this id, or 0 if there is none.</summary>
        public int ValueOf(int id)
        {
            for (int i = 0; i < _ids.Length; i++)
            {
                if (_ids[i] == id) return _values[i];
            }

            return 0;
        }

        public bool IsSorted()
        {
            for (int i = 1; i < _values.Length; i++)
            {
                if (_values[i - 1] > _values[i]) return false;
            }

            return true;
        }

        /// <summary>Back to the starting order, without narrating it.</summary>
        public void Reset()
        {
            _nextId = 1;
            _scrambles = 0;
            for (int i = 0; i < _start.Length; i++)
            {
                _ids[i] = _nextId++;
                _values[i] = _start[i];
            }
        }

        // ------------------------------------------------------------------ orders

        /// <summary>
        /// Deals the items into a new order. The orders come from a fixed sequence rather
        /// than chance, so the same presses always give the same arrays.
        /// </summary>
        public void Scramble(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("Shuffle the array into a new order."));
            int n = _ids.Length;
            int seed = 7 + 31 * _scrambles++;
            for (int i = n - 1; i > 0; i--)
            {
                seed = (seed * 1103515245 + 12345) & 0x7fffffff;
                Exchange(i, seed % (i + 1));
            }

            for (int i = 0; i < n; i++) Add(steps, OpStep.Place(_ids[i], i, null));
            Add(steps, OpStep.Settle());
        }

        /// <summary>
        /// Repeatedly walks the array swapping neighbours that are out of order, so the
        /// largest unsorted item bubbles to the end each pass. Stops early after a pass with
        /// no swaps.
        /// </summary>
        public void BubbleSort(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("Bubble sort: compare neighbours, swap them if they are out of order. " +
                                   "Each pass carries the largest one left to the end."));
            int n = _ids.Length;
            for (int pass = 0; pass < n - 1; pass++)
            {
                bool swapped = false;
                for (int j = 0; j < n - 1 - pass; j++)
                {
                    if (_values[j] > _values[j + 1])
                    {
                        Add(steps, OpStep.Swap(_ids[j], _ids[j + 1], _values[j] + " > " + _values[j + 1] + ": swap them."));
                        Exchange(j, j + 1);
                        swapped = true;
                    }
                    else
                    {
                        Add(steps, OpStep.Compare(_ids[j], _ids[j + 1],
                            _values[j] + " <= " + _values[j + 1] + ": already in order."));
                    }
                }

                int last = n - 1 - pass;
                Add(steps, OpStep.Found(_ids[last], _values[last] + " has bubbled up to slot " + last + ", its final place."));
                if (!swapped)
                {
                    Add(steps, OpStep.Note("No swaps in that pass, so everything is in order. Stop early."));
                    break;
                }
            }

            Sorted(steps);
        }

        /// <summary>Finds the smallest unsorted item and swaps it to the front of the unsorted part.</summary>
        public void SelectionSort(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("Selection sort: find the smallest of the unsorted part and swap it to the front of it."));
            int n = _ids.Length;
            for (int i = 0; i < n - 1; i++)
            {
                int min = i;
                Add(steps, OpStep.Visit(_ids[i], "Slot " + i + ": smallest so far is " + _values[i] + "."));
                for (int j = i + 1; j < n; j++)
                {
                    bool smaller = _values[j] < _values[min];
                    Add(steps, OpStep.Compare(_ids[j], _ids[min], _values[j] + (smaller
                        ? " < " + _values[min] + ": the new smallest."
                        : " >= " + _values[min] + ": no.")));
                    if (smaller) min = j;
                }

                if (min != i)
                {
                    Add(steps, OpStep.Swap(_ids[i], _ids[min], "Swap " + _values[min] + " into slot " + i + "."));
                    Exchange(i, min);
                }

                Add(steps, OpStep.Found(_ids[i], _values[i] + " is in its final place, slot " + i + "."));
            }

            Add(steps, OpStep.Found(_ids[n - 1], "The last one left, " + _values[n - 1] + ", is the largest."));
            Sorted(steps);
        }

        /// <summary>
        /// Grows a sorted part at the front one item at a time, moving each new item left
        /// past every larger one.
        /// </summary>
        public void InsertionSort(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("Insertion sort: the front of the array is sorted. Take the next item and move it " +
                                   "left past every larger one."));
            int n = _ids.Length;
            for (int i = 1; i < n; i++)
            {
                Add(steps, OpStep.Visit(_ids[i], "Insert " + _values[i] + " into the sorted slots 0 to " + (i - 1) + "."));
                int j = i;
                while (j > 0 && _values[j - 1] > _values[j])
                {
                    Add(steps, OpStep.Swap(_ids[j], _ids[j - 1], _values[j - 1] + " > " + _values[j] + ": move " +
                                                                  _values[j] + " left past it."));
                    Exchange(j, j - 1);
                    j--;
                }

                Add(steps, j > 0
                    ? OpStep.Compare(_ids[j - 1], _ids[j], _values[j - 1] + " <= " + _values[j] + ": it stops in slot " + j + ".")
                    : OpStep.Note(_values[0] + " is the smallest so far: it goes to slot 0."));
            }

            Sorted(steps);
        }

        /// <summary>
        /// Lomuto partition around the last item: everything smaller ends up to its left,
        /// the pivot lands in its final slot, and each side drops a level to be sorted the
        /// same way, on its own.
        /// </summary>
        public void QuickSort(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("Quick sort: pick a pivot, move every smaller item to its left, then split off " +
                                   "each side and sort it the same way."));
            Row(steps);
            Quick(0, _ids.Length - 1, 0, steps);
            Sorted(steps);
        }

        /// <summary>
        /// Splits the array in half, and each half in half again, down to single items; then
        /// merges the parts back up, level by level, taking the smaller front item each time.
        /// </summary>
        public void MergeSort(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("Merge sort: split the array in half, and each half again, until every part is " +
                                   "one item. Then merge the parts back up, smallest first."));
            Row(steps);
            Merge(0, _ids.Length - 1, 0, steps);
            Sorted(steps);
        }

        /// <summary>The whole array, at the top of the splitting.</summary>
        void Row(List<OpStep> steps)
        {
            for (int i = 0; i < _ids.Length; i++) Add(steps, OpStep.Place(_ids[i], i, 0, null));
        }

        // --------------------------------------------------------------- searching

        /// <summary>Checks every slot in turn. Works on any order.</summary>
        public int LinearSearch(int target, List<OpStep> steps)
        {
            Add(steps, OpStep.Note("Linear search for " + target + ": check each slot from the start."));
            for (int i = 0; i < _ids.Length; i++)
            {
                if (_values[i] == target)
                {
                    Add(steps, OpStep.Found(_ids[i], "Slot " + i + " holds " + target + ". Found after " + (i + 1) +
                                                     (i == 0 ? " check." : " checks.")));
                    return i;
                }

                Add(steps, OpStep.Visit(_ids[i], "Slot " + i + " holds " + _values[i] + ", not " + target + "."));
            }

            Add(steps, OpStep.Fail(target + " is not in the array: all " + _ids.Length + " slots checked."));
            return -1;
        }

        /// <summary>
        /// Halves the range that could hold the target, by looking at its middle. Only
        /// correct on a sorted array, so it refuses an unsorted one.
        /// </summary>
        public int BinarySearch(int target, List<OpStep> steps)
        {
            Add(steps, OpStep.Note("Binary search for " + target + ": look in the middle, then throw away the half " +
                                   "it cannot be in."));
            if (!IsSorted())
            {
                Add(steps, OpStep.Fail("Binary search needs a sorted array. Sort it first."));
                return -1;
            }

            int low = 0;
            int high = _ids.Length - 1;
            Add(steps, OpStep.Marker(Pointer.Low, low, "low = 0"));
            Add(steps, OpStep.Marker(Pointer.High, high, "high = " + high));
            int checks = 0;
            while (low <= high)
            {
                int mid = (low + high) / 2;
                checks++;
                Add(steps, OpStep.Marker(Pointer.Mid, mid, "mid = (" + low + " + " + high + ") / 2 = " + mid + "."));
                if (_values[mid] == target)
                {
                    Add(steps, OpStep.Found(_ids[mid], "Slot " + mid + " holds " + target + ". Found after " + checks +
                                                       (checks == 1 ? " check." : " checks.")));
                    return mid;
                }

                if (_values[mid] < target)
                {
                    low = mid + 1;
                    Add(steps, OpStep.Visit(_ids[mid], _values[mid] + " < " + target + ": it can only be to the right."));
                    Add(steps, OpStep.Marker(Pointer.Low, low, "low = " + low));
                }
                else
                {
                    high = mid - 1;
                    Add(steps, OpStep.Visit(_ids[mid], _values[mid] + " > " + target + ": it can only be to the left."));
                    Add(steps, OpStep.Marker(Pointer.High, high, "high = " + high));
                }
            }

            Add(steps, OpStep.Marker(Pointer.Mid, -1, null));
            Add(steps, OpStep.Fail("low > high: nothing left to look at, so " + target + " is not in the array. " +
                                   checks + " checks."));
            return -1;
        }

        // ---------------------------------------------------------------- internals

        void Quick(int low, int high, int depth, List<OpStep> steps)
        {
            if (low > high) return;
            if (low == high)
            {
                Add(steps, OpStep.Found(_ids[low], "Slot " + low + " alone: " + _values[low] + " is in its final place."));
                return;
            }

            int pivot = _values[high];
            Add(steps, OpStep.Visit(_ids[high], "Sort slots " + low + " to " + high + ". The pivot is the last, " + pivot + "."));
            int i = low;
            for (int j = low; j < high; j++)
            {
                if (_values[j] < pivot)
                {
                    if (i != j)
                    {
                        Add(steps, OpStep.Swap(_ids[i], _ids[j], _values[j] + " < " + pivot + ": swap it left, into slot " + i + "."));
                        Exchange(i, j);
                    }
                    else
                    {
                        Add(steps, OpStep.Compare(_ids[j], _ids[high], _values[j] + " < " + pivot + ": it stays on the left."));
                    }

                    i++;
                }
                else
                {
                    Add(steps, OpStep.Compare(_ids[j], _ids[high], _values[j] + " >= " + pivot + ": it stays on the right."));
                }
            }

            if (i != high)
            {
                Add(steps, OpStep.Swap(_ids[i], _ids[high], "The pivot " + pivot + " goes between the two sides, into slot " + i + "."));
                Exchange(i, high);
            }

            Add(steps, OpStep.Found(_ids[i], pivot + " is in its final place, slot " + i + "."));

            // Divide: the pivot stays where it is, and each side drops a level to be sorted on its own.
            Add(steps, OpStep.Note(SidesText(low, i, high)));
            for (int j = low; j <= high; j++)
            {
                if (j != i) Add(steps, OpStep.Place(_ids[j], j, depth + 1, null));
            }

            Quick(low, i - 1, depth + 1, steps);
            Quick(i + 1, high, depth + 1, steps);
        }

        static string SidesText(int low, int pivot, int high)
        {
            if (pivot == low) return "Nothing is smaller than the pivot. The right side, " + Range(pivot + 1, high) + ", drops down a level to be sorted on its own.";
            if (pivot == high) return "Nothing is bigger than the pivot. The left side, " + Range(low, pivot - 1) + ", drops down a level to be sorted on its own.";
            return "Split around the pivot: the left side, " + Range(low, pivot - 1) + ", and the right side, " +
                   Range(pivot + 1, high) + ", each drop down a level to be sorted on their own.";
        }

        static string Range(int low, int high)
        {
            return low == high ? "slot " + low : "slots " + low + " to " + high;
        }

        void Merge(int low, int high, int depth, List<OpStep> steps)
        {
            if (low >= high) return;
            int mid = (low + high) / 2;

            // Divide: both halves drop a level, and a gap opens between them.
            Add(steps, OpStep.Note("Split " + Range(low, high) + " in half: " + Range(low, mid) + " and " + Range(mid + 1, high) +
                                   (high - low == 1 ? ". A single item is already sorted." : ".")));
            for (int i = low; i <= high; i++) Add(steps, OpStep.Place(_ids[i], i, depth + 1, null));

            Merge(low, mid, depth + 1, steps);
            Merge(mid + 1, high, depth + 1, steps);

            // Conquer: the two sorted halves merge back up into the level they came from.
            Add(steps, OpStep.Note("Merge " + Range(low, mid) + " and " + Range(mid + 1, high) + " back up into " +
                                   Range(low, high) + ", taking the smaller front item each time."));
            int a = low;
            int b = mid + 1;
            int k = low;
            while (a <= mid || b <= high)
            {
                int take;
                if (a > mid) take = b++;
                else if (b > high) take = a++;
                else if (_values[a] <= _values[b])
                {
                    Add(steps, OpStep.Compare(_ids[a], _ids[b], _values[a] + " <= " + _values[b] + ": " + _values[a] + " goes next."));
                    take = a++;
                }
                else
                {
                    Add(steps, OpStep.Compare(_ids[a], _ids[b], _values[b] + " < " + _values[a] + ": " + _values[b] + " goes next."));
                    take = b++;
                }

                _merged[k] = take;
                Add(steps, OpStep.Place(_ids[take], k, depth, null));
                k++;
            }

            // The array now holds the merged run. Slots are read from a copy: the run is a reordering.
            int count = high - low + 1;
            int[] ids = new int[count];
            int[] values = new int[count];
            for (int i = 0; i < count; i++)
            {
                ids[i] = _ids[_merged[low + i]];
                values[i] = _values[_merged[low + i]];
            }

            for (int i = 0; i < count; i++)
            {
                _ids[low + i] = ids[i];
                _values[low + i] = values[i];
            }
        }

        void Sorted(List<OpStep> steps)
        {
            Add(steps, OpStep.Note("Sorted."));
            Add(steps, OpStep.Settle());
        }

        void Exchange(int a, int b)
        {
            int id = _ids[a];
            int value = _values[a];
            _ids[a] = _ids[b];
            _values[a] = _values[b];
            _ids[b] = id;
            _values[b] = value;
        }

        static void Add(List<OpStep> steps, OpStep step)
        {
            if (steps != null) steps.Add(step);
        }
    }
}
