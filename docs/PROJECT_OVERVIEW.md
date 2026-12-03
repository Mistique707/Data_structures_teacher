# Pivot: project overview

*A complete description of the project, for presenting it and for briefing anyone (or any
tool) asked to make slides, scripts or summaries about it. Everything here describes what
is in the repository today. Section 13 lists what has **not** been verified; please keep
those limits when presenting.*

**Status (December 2026):**

- Runs on a Windows desktop (keyboard and mouse).
- Runs on a **Meta Quest 3** as a standalone app. The team built it with Unity's Meta
  Quest build profile and tried it on the headset: the lab, the wrist menu and by-hand mode
  worked well.
- That headset run led to a readability pass: plain-words instructions, two-column boards
  and clearer drop zones. The pass is checked on the desktop and in the test suites, but
  has not yet been re-tried on the headset.

---

## 1. In one paragraph

**Pivot is a 3D lab for learning data structures and algorithms by seeing them work and by
doing them yourself.** You walk around an eleven-sided hall, on a desktop with keyboard
and mouse or in a VR headset. One wall is the entrance; each of the other ten has a niche
with one structure in it and a description on the wall above, and the menu stands in the
middle. The structures are a binary search tree, tree traversals, a stack, a queue, a
linked list, a heap, a hash map, a linear-probing hash table, a weighted graph, and an
array for sorting and searching. Press an operation
on a station's board and it plays out one step at a time while the board explains each
step. Switch to **By hand** mode and the lab hands the steps to you instead: you drag the
new item into the right slot, swap the right pair, take out the right item, or pick the
node a search visits next, and the lab checks every move against the real algorithm.

**Tagline:** *Data structures you can pick up, move, and watch work.*

---

## 2. The problem it addresses

- Data structures are usually taught with static diagrams and code. Students see the
  *before* and the *after*, but not the steps in between, which is where the
  understanding lives: which pointer changes first in a linked-list delete, why a heap
  swaps upward, why binary search can throw half the array away.
- Watching an animation is passive. Students often "follow" an animation without being
  able to reproduce it.
- Pivot does both. It narrates every step as it happens, and then makes the learner
  **perform** those steps by hand, with immediate feedback on every wrong move.

---

## 3. Key features at a glance

| Feature | What it means |
|---|---|
| 10 structures, 11 stops | One station per structure, plus the title screen. A guide walks you between them. |
| The hall | An eleven-sided room: the entrance on one wall, a structure in a niche on each of the other ten, with its name, a one-line description and its costs on the wall above, and the menu in the middle. |
| Step-by-step narration | Every operation is broken into beats; the board logs what each beat did and why. |
| Watch mode | Operations play by themselves, with adjustable speed (0.25x to 2x) and a Step button to pause on each beat. |
| By hand mode | The learner performs each step: drag, drop, swap, pick. The lab checks each move against the real algorithm. |
| Feedback and hints | A wrong move snaps back and says why; from the second miss the answer is shown and the item lights up. Step does the move for you when stuck. |
| Scoring | After each operation: "3 of 4 steps by hand, 1 miss". |
| Desktop and VR | The same lab and the same code on both, tried on a Meta Quest 3. No "if VR" branches in gameplay code. |
| Beginner-friendly instructions | In By hand mode a *Your turn* card says what to do in one plain line, with the key items in gold, and why underneath. |
| VR hands | Controllers are drawn as stylised hands that close as you squeeze the grip and trigger. |
| Wrist menu | In VR, turn your left palm towards you for a menu: where you are, what to do now, progress, and quick buttons. |
| Proper UI | Title with Home / Controls / Settings / About pages, styled boards, a desktop task card. |
| Controls reference | Keyboard and mouse, and VR controllers, each listed from the input settings, so a rebind shows up. |
| Tested | 181 EditMode tests and 77 PlayMode tests, many driving the real mouse and keyboard. |

---

## 4. The stations

Each station has a 3D view of the structure, a board with its operations, and a short
scripted **Demo** button (orange) for presenting.

| Station | Operations | What the view shows | What you do by hand |
|---|---|---|---|
| **Binary search tree** | insert, delete, rotate, walk in order, undo / redo, order lesson | A tidy tree of bubble nodes with colour by depth | Always hands-on: grab values from a bin and drop them into the tree; grab nodes to rotate or delete |
| **Tree traversals** | preorder, inorder, postorder, level order | One tree; the visit order fills a row; the call stack (or queue) shows underneath | Grab the nodes in the order the walk visits them |
| **Stack** | push, pop, peek, size, isEmpty, clear, overflow demo | A column of array slots and a `top` marker | Drag a new item from the tray onto the top; drag the top item to the bin |
| **Queue** | enqueue, dequeue, peek, size, isEmpty, clear, wrap demo | A circular array drawn as a ring, with `front` and `rear` markers | Drag new items to the rear slot; drag the front item to the bin |
| **Linked list** | insert at head / tail / after a value, delete head / tail / middle, search, reverse, singly / doubly | Nodes with `next` and `prev` arrows; each re-pointed reference swings across on its own beat | Pick the node each reference should point to now; drag the unlinked node to the bin |
| **Min-heap** | insert, extractMin, peek, build heap, clear | The heap drawn twice: as a tree and as the array it is stored in, same slot numbers | Drop a new item in the next free slot; swap parent and child to restore heap order; move the last item to the root |
| **Hash map (chaining)** | put, get, remove, containsKey, size, clear, grow demo | Buckets with chains; the hash shown as arithmetic; the table doubles past load 0.75 and rehashes | Work out `hash mod buckets` and drop the entry in the right bucket; re-place every entry after a rehash |
| **Linear probing** | insert, search, delete, clear | One array of 10 slots, a `home` marker, grey "deleted" tombstones | Probe along from the home slot and drop the key in the slot it ends up in; pick each slot a search checks |
| **Weighted graph** | BFS, DFS, Dijkstra (A to F), adjacency list, toggle two edges | Seven nodes; sand when reached, blue when visited, orange arrows form the search tree; costs beside nodes; the queue / stack / priority queue in a row | Grab the node each search visits next |
| **Sorting and searching** | bubble, selection, insertion, quick, merge sort; linear and binary search; shuffle | Eight values as a bar chart; settled slots turn green. Quick and merge sort lift the array into rows, one per level of splitting (see below); binary search shows low / mid / high | Make each swap; for merge sort drag the smaller front item up into the merged row; grab the item at mid |

**Teaching moments built into the demos:**

- **Linked list:** in a doubly linked delete, both neighbours are re-pointed past the node
  before it is freed.
- **Hash map:** two keys collide into one chain, then a fourth key pushes the load factor
  over 0.75 and the whole table rehashes.
- **Graph:** BFS finds the route to F with the fewest edges (3), but Dijkstra finds the
  cheapest one (A–C–G–E–F, cost 7). Taking out edge C–G changes the answer to 10.
- **Linear probing:** deleting 42 leaves a tombstone, and a later search for 32 must step
  past it.
- **Tree traversals:** inorder on a binary search tree comes out sorted.

**How quick sort and merge sort are drawn.** Both are divide-and-conquer sorts, so while
they run the items leave their bars and float in rows, one row per level of splitting:

- **Merge sort:** the whole array splits in half, and each half drops a row with a gap
  opening between them. This repeats until every item sits alone on the bottom row. Then
  each pair of halves merges back up into the row they came from, smallest front item
  first, until the whole sorted array is back on the top row.
- **Quick sort:** each part is partitioned around its pivot in its own row. The pivot stays
  where it lands, final, with its slot turning green. The two sides drop a row to be
  sorted on their own, so the rows trace the recursion.

At the end the items drop back onto their slots as bars.

---

## 5. Watch mode and By hand mode

The whole lab switches together, from the title's Home or Settings page, any board's
**Mode** button, the **M** key, or **X** on the left controller.

### Watch

The operation plays automatically, one beat at a time. The board's status card says
what is happening, the log lists every step, and a progress bar fills. **Step** (Enter,
or A on the right controller) freezes playback and advances one beat per press. **Speed**
cycles normal, half, quarter and double speed.

Pressing another operation while one is playing never waits: the one playing stops, its
items jump to where it would have ended, and the new one starts at once. Only the orange
**Demo** buttons queue several operations to play in a row.

### By hand

The station still runs the real algorithm, so it always knows the right answer. Each
step a hand could do waits for the learner instead of playing. Steps that are pure
reasoning (a comparison that moves nothing, a narration line) still play by themselves.

There are two kinds of hand task:

- **Move:** drag an item to a target, which is one of:
  - **a slot:** push onto the top, enqueue at the rear, put an entry in its bucket;
  - **another item:** a swap;
  - **a place in the row above:** a merge in merge sort, marked by a small *here* arrow;
  - **the bin:** pop, dequeue, extractMin.
- **Pick:** grab the item the algorithm deals with next: BFS's next node, the next node in
  a traversal, the node a reference should point to, the slot a search checks.

The board's **Your turn** card says what to do in one plain line, with the item and the
place picked out in gold, and why underneath. For example:

> **Your turn**
> Swap **4** with its parent **20**: drag one onto the other.
> *4 is smaller than 20. In a min-heap a parent is never bigger than its children, so it rises.*

The card turns amber and pops when it becomes your turn. Then:

1. **First wrong move:** the item snaps back and the card says **Not quite**, why, and
   reminds you what to do.
2. **Second wrong move:** the card gives the answer and lights the item.
3. **Step button:** does the waiting move for the learner.
4. **End of the operation:** a score, e.g. "push(16) done: 1 of 1 step by hand, 1 miss."

---

## 6. The interface

- **Title:** a menu standing in the middle of the hall, so a headset sees it exactly as a
  monitor does. Every wall's niche is in view from it.
  - **Home:** a card for each structure, plus the Watch / By hand switch.
  - **Controls:** tabs for keyboard and mouse and for VR controllers.
  - **Settings:** mode, animation speed, sound.
  - **About.**
- **Station boards** share one layout:
  - title and a one-line summary with the complexity (e.g. "push and pop are O(1)");
  - a mode chip;
  - two columns:
    - **left, the now card:** a label and icon (*Ready*, *Now*, *Your turn*, *Not quite*,
      *Finished*), one plain line saying what is happening or what to do, and why
      underneath, with a progress bar; its colour follows its state;
    - **right, the steps so far:** the log, newest line bright, and a readout of the
      structure's state;
  - the operation buttons;
  - a footer with Step, Speed, Mode and Next station.
- **Tray and bin:** where items come from and go to by hand. The tray is a teal plate with
  a plus; the bin is a coral plate with a bin icon. Each has its word (*New item*, *Drop to
  remove*) on a tab above the plate, so an item sitting on it never hides the word. They
  appear only at the station whose operation is running.
- **Desktop task card** (top left of the screen, clear of the station titles and of the
  controls hint in the top right): the station you are nearest, what to do now, the
  progress, and the shortcut keys. G hides it.
- **VR wrist menu**: the same information on the left wrist, shown when the left palm turns
  towards the eyes; Y pins it open. It uses the same three lines as the boards (label, what
  to do, why), and has Step, Mode, Next and Title buttons for the right hand.
- **VR hands**: white gloves with teal cuffs; the trigger curls the index finger, the grip
  curls the others.

---

## 7. Controls

### Keyboard and mouse

The mouse steers the view and the centre of the screen is the pointer.

| Action | Key |
|---|---|
| Press a button; grab, drag and drop an item | Left mouse button |
| Move / run | W A S D / Left Shift |
| Up / down | Space / Left Ctrl |
| Push or pull a held tree node; rotate it | Scroll; Q / E |
| Frame the tree / walk it in order | F / T |
| Undo / redo / start again (tree) | Z / Y / R |
| Order lesson (tree) | O |
| Next station | N |
| Step through an operation | Enter |
| Watch / by hand | M |
| Back to the title | H |
| Hide or show the task card | G |
| Release the cursor | Escape |
| Controls overlay | F1 |

### VR controllers (Meta Quest Touch)

| Button | Does |
|---|---|
| Grip (either hand) | Press a button; grab, drag and drop an item |
| Left stick | Move |
| Right stick | Turn; push forward and release over the floor to teleport |
| A (right) | Step: next beat, or do the waiting move for me |
| B (right) | Next station |
| X (left) | Watch / by hand |
| Y (left) | Pin the hand menu open |
| Menu (left) | Back to the title |
| Left palm towards you | Show the hand menu |

---

## 8. How it works (architecture)

**Pattern: model, then steps, then view.**

1. **Model** (plain C#, no Unity types, in `Scripts/Core`): each structure is an ordinary
   class, for example `HeapModel` or `GraphModel`. Every operation does the real work *and*
   narrates it as a list of `OpStep`s.
2. **Steps** (`OpStep`): small records of one beat. Each has a kind and its arguments, and
   most have a caption:
   - Visit, Compare, Found, Fail
   - Create, Remove, Update
   - Link (re-point a reference), Marker (top, front, rear, low, mid, high)
   - Place, Swap, Resize
   - Frontier (what a search is waiting to visit)
   - Settle (the operation is over)
3. **View** (`Station` and its subclasses, in `Scripts/Stations`): plays the steps back
   beat by beat. After each operation it *settles* onto the model's final state, so the
   picture can never drift from the truth.

**By hand mode** is a layer in the `Station` base class:

- Each station declares which steps become hand tasks (`AsTask`) and where its drop
  targets are (`Target`).
- The base class waits for the move, checks it against the step the model produced,
  replays it, and keeps the score.
- An item being dragged slides along the station's own plane under the pointer. On a
  desktop the pointer is the centre of the screen; in a headset it is the controller.

**Other rules the code keeps** (written up in `ARCHITECTURE.md`):

- **The scene is authored, not generated.**
  - Everything in the lab is saved in the scene and prefabs; nothing builds the lab at
    startup.
  - Editor scripts were used to author it, then deleted.
  - Runtime only pools items from prefabs.
- **One input source.**
  - All gameplay input goes through one actions asset (`PivotInput.inputactions`).
  - The help screens read their key names from it, so a rebind updates them.
- **No branching on the rig.**
  - The desktop mouse ray is an XR interactor, so buttons and grabbing work the same way
    on both rigs.
  - `RigManager` enables exactly one rig: the headset if an XR runtime is running,
    otherwise the desktop.
- **Built for a standalone headset from the start.**
  - Budget: Quest at 72 Hz, 13.9 ms per frame, under about 150 draw calls, no steady-state
    allocations.
  - Everything is pooled.
  - Text and buttons are culled past 7.5 m (`DetailCulling`).

---

## 9. Technology

- **Engine:** Unity 6 (6000.5.4f1), Universal Render Pipeline (URP 17), C#.
- **XR:** OpenXR 1.18, XR Interaction Toolkit 3.6 (starter rig: near-far interactors, poke,
  teleport), Meta Quest support feature.
- **Input:** Unity Input System 1.19 with one actions asset; desktop and XR binding groups.
- **UI:** uGUI world-space canvases with TextMeshPro. The rounded panels and icons are
  generated sprites; there are no third-party art assets.
- **Testing:** Unity Test Framework, run in batch mode.
- **Size:**
  - about 17,900 lines of runtime C# and about 7,150 lines of tests;
  - 10 structure models, 9 station views plus the tree lab.

---

## 10. Testing

Both suites pass: **EditMode 181 / 181**, **PlayMode 77 / 77**.

- **EditMode**
  - Every model behaves as the textbook says:
    - the four traversal orders;
    - BFS, DFS and Dijkstra results, including when edges are removed;
    - probing with wrap-round and tombstones;
    - heap order;
    - hash map growth.
  - For every sort, the moves it narrates are *replayed* from the start and must end
    exactly where the sort ends. A narration that does not add up is a wrong picture.
  - The saved scene and prefabs are checked as files.
- **PlayMode** drives the running lab through the *real* mouse and keyboard:
  - clicking board buttons;
  - dragging a stack item to a wrong slot and then the right one;
  - picking BFS nodes in order;
  - switching mode from the title;
  - opening the Controls and Settings pages;
  - checking that the task card shows "Your turn" and that G hides it;
  - posing the headset rig to check the wrist menu shows when the palm faces the eyes.
- An **input coverage guard** fails if any input action exists that no test drives, so a
  control cannot silently die.

---

## 11. Repository layout

| Path | Contents |
|---|---|
| `Assets/_Project/Scripts/Core` | The models (plain C#) and the tree's core |
| `Assets/_Project/Scripts/Stations` | Station base class, the station views, boards, buttons, hand tasks, the guide |
| `Assets/_Project/Scripts/Interaction` | Rigs, input actions, mouse ray, desktop movement, VR hand poses |
| `Assets/_Project/Scripts/UI` | Title pages, task card and wrist menu, help overlay |
| `Assets/_Project/Scenes/01_TreeLab.unity` | The one scene: the whole lab |
| `Assets/_Project/UI` | Generated UI sprites and icons |
| `Assets/_Project/Tests` | EditMode tests; `Tests/PlayMode` for play tests |
| `docs/` | This document, the Quest 3 guide, screenshots |
| `README.md`, `ARCHITECTURE.md`, `RELEASE.md` | Running it, the design rules, the release checklist |

---

## 12. Presenting it

### A 10-minute live demo

1. **Title (1 min).** Show the Home page and the structure cards. Point out the Controls
   page: keyboard and VR tabs.
2. **Watch a stack (1 min).** Press *Demo: overflow*. Point at the board: each line is one
   step. Press **Step** to freeze and advance a beat at a time.
3. **Linked list delete (1.5 min).** *Demo: delete (doubly)*. The two neighbours are
   re-pointed past the node before it is freed. That is the order the code must follow.
4. **Switch to By hand (2 min).** Press M. On the heap, press *insert* and drag the new item
   into the next free slot, then make the swaps. Make one deliberate wrong move to show the
   snap-back and the explanation. Finish to show the score.
5. **Graph (2 min).** *Demo: BFS vs Dijkstra.* BFS reaches F in 3 edges; Dijkstra finds the
   cheaper 4-edge path (cost 7). Toggle C–G and rerun: cost 10.
6. **Sorting (1.5 min).** Quick sort: watch the sides drop a row at a time while each
   pivot stays put. Then binary search for 31: watch low, mid and high halve the range.
7. **VR (1 min, if a headset is there).** Hands, the wrist menu, grabbing a node.

### A suggested slide outline

1. Title: Pivot, data structures you can pick up, move, and watch work.
2. The problem: static diagrams hide the steps; watching is passive.
3. The idea: a walkable hall, one niche per structure, every step narrated.
4. Two modes: Watch vs By hand (with the feedback ladder).
5. The ten stations (grid of screenshots).
6. Deep dive: one by-hand operation, frame by frame (heap insert or linked-list delete).
7. Teaching moments: BFS vs Dijkstra; tombstones; doubly linked delete; merge sort's levels.
8. Desktop and VR: one codebase, hands, wrist menu.
9. Architecture: model, then steps, then view; by-hand layer; rules the code keeps.
10. Quality: 258 automated tests, real-input testing, coverage guard, performance budget.
11. Limitations and next steps.
12. Demo / questions.

### Screenshots

Ready-made screenshots are in `docs/images/` (see the list in `docs/images/README.md`).

---

## 13. Limitations and what has not been verified

Please present these honestly:

- **One headset run so far.** The team has run Pivot on a Meta Quest 3, and it worked well.
  Their feedback was that the instructions were hard for a beginner to follow and the bin
  hard to recognise. That led to the readability pass (section 5), which has not been
  re-tried on the headset yet.
- **Not tuned on the headset:** where the hands sit on the controllers, and which way
  counts as "left palm towards you" for the wrist menu. The wrist menu worked in that run;
  pressing Y pins it open regardless.
- **Performance on Quest is unmeasured.** The design targets 72 Hz and under about 150 draw
  calls, but frame time and draw calls have not been measured on device.
- **The hall has not been on the headset yet.** It came after the Quest 3 run. Its walls,
  floor, trim and lights are merged into one mesh per material (ten in all) and cast no
  shadows, to keep the cost down; the words on the walls add 33 text objects. How it
  looks and runs there is untested.
- **Rebinding.** The controls pages show the current bindings, but there is no in-app
  rebinding.
- **Some operations stay automatic in By hand mode** because they would be tedious move by
  move:
  - clearing a structure;
  - building a heap's starting array;
  - switching a list between singly and doubly linked.
- **Fixed data.** Each station uses preset values (e.g. the hash keys cat, dog, act), chosen
  so the demos show the interesting cases. Learners cannot type their own values yet.

**Possible next steps:**

- re-try the readability pass on the Quest 3, and measure frame time and draw calls there;
- learner-entered values;
- more structures (tries, AVL / red-black balancing, union-find);
- a progress record per learner;
- in-app rebinding.

---

## 14. Glossary

- **Station:** one structure's area in the lab: the 3D view plus its board.
- **Beat / step:** one narrated change, such as a swap, a re-pointed reference or a visit.
- **Settle:** at the end of an operation, the view snaps to the model's true final state.
- **Tray / bin:** where a new item waits to be placed by hand / where items are dropped to
  remove them.
- **Hand task:** one step the learner performs in By hand mode (Move or Pick).
- **Rig:** the player setup: the desktop rig (keyboard, mouse, camera) or the VR rig
  (headset, controllers, hands).
- **Tombstone:** a marker left by a delete in linear probing, so searches keep probing past
  it.

---

## 15. Using this document to make slides or a script

If you are turning this document into a presentation, a script or a summary:

- **Use only what is written here.**
  - Do not add features, numbers, user studies or results that are not stated.
  - It is fine to say it runs on a Meta Quest 3 and that the team tried it there.
  - Do not claim performance figures on the Quest (frame rate, draw calls); they have not
    been measured.
  - Do not claim a user study or learning results; there has been none.
- **Keep the exact figures:**
  - 10 structures, 11 stops;
  - 181 EditMode and 77 PlayMode tests, 258 in total;
  - about 17,900 lines of runtime C#;
  - Unity 6 with URP;
  - OpenXR with XR Interaction Toolkit 3.6.
- **Use the names exactly:** "Watch" and "By hand" (the two modes), "Demo" (the orange
  scripted shows), "Step", "Next station".
- **Keep the tone:** clear and friendly, aimed at students and lecturers. The key message
  is *see every step, then do every step*.
- **Screenshots:** refer to the file names in `docs/images/README.md`.
