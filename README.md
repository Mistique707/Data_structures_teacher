# Pivot

Data structures you can pick up, move, and watch work. Pivot is a hall you walk around,
on a desktop or in a headset, with one station per structure. Every operation is played
back one step at a time, and a board beside the station says what each step did and why.
Or switch to **by hand**, and do each step yourself: the board says what has to happen
next, and you grab, drag and drop it.

The hall has eleven sides. You come in through the doors on one of them; each of the
other ten has a structure standing in a lit niche, with its name, a short description
and its costs written on the wall above. The menu stands in the middle.

![The hall: ten walls with a structure in each niche, the menu in the middle](docs/images/00-the-hall.jpg)

**More:**

- [`docs/PROJECT_OVERVIEW.md`](docs/PROJECT_OVERVIEW.md): the whole project explained, with a
  demo script and a slide outline.
- [`docs/QUEST3.md`](docs/QUEST3.md): trying it on a Meta Quest 3, step by step.
- [`docs/images/`](docs/images/README.md): screenshots.

- **Binary search tree.** Pick values up from the bin and drop them into the tree, grab
  nodes to rotate or delete them, and walk the tree in order.
- **Stack.** push, pop, peek, size, isEmpty, clear, and an overflow demo.
- **Queue.** A circular array drawn as a ring: enqueue, dequeue, peek, size, isEmpty,
  clear, and a demo where rear wraps round past the last slot.
- **Linked list.** Singly or doubly linked. Insert at head, at tail or after a value;
  delete the head, the tail or from the middle; search, reverse and size. Every
  reference that changes swings across to its new target on its own beat, so a delete
  shows the neighbours being pointed past a node until nothing refers to it.
- **Hash map.** Separate chaining. put, get, remove, containsKey and size. The board
  shows each key's hash and bucket as arithmetic, collisions chain under one bucket, and
  passing a load factor of 0.75 doubles the table and rehashes every entry.
- **Min-heap (priority queue).** insert, extractMin, peek, size, isEmpty, clear, and
  build-heap. Drawn twice, as the tree and as the array it is stored in, with the same
  slot numbers on both.
- **Weighted graph.** Breadth-first search, depth-first search, Dijkstra's shortest path
  and the adjacency list, on seven nodes. Nodes turn sand when first reached and blue
  once visited, orange arrows show the edge each node was reached by, and a row
  underneath shows what waits: BFS's queue, DFS's call stack, or Dijkstra's priority
  queue. Two edges can be taken out to change the answer.
- **Sorting and searching.** Bubble, selection, insertion, quick and merge sort, linear
  search and binary search, on an array of eight drawn as a bar chart. A slot turns
  green when its item is in its final place, and binary search shows low, mid and high
  and greys out the half it has ruled out. Quick sort and merge sort show how they
  divide: the array lifts into a row and splits into levels. Quick sort leaves each
  pivot where it lands and drops the two sides a level. Merge sort halves it down to
  single items, then merges them back up a level at a time.
- **Tree traversals.** Preorder, inorder, postorder and level order on one binary tree.
  The visit order is written out underneath, next to the call stack (or, for level
  order, the queue) the walk is holding on to.
- **Hash table with linear probing.** Open addressing: insert, search and delete in one
  array of ten slots. Keys that share a home probe along to the next free slot, wrapping
  at the end, and a delete leaves a tombstone that searches step past and inserts reuse.

## Watch, or do it by hand

The **mode** button on every board, and on the title screen, switches the whole lab
between two ways of running an operation:

- **Watch.** The operation plays by itself, step by step, with the board narrating.
  Pressing another operation while one plays stops it (the items jump to where it would
  have ended) and starts the new one at once. Only the orange **Demo** buttons run
  several operations in a row.
- **By hand.** The station still works out the right answer, but every step a hand could
  do waits for you. The board's **Your turn** card says, in plain words, what to do (the
  item and the place are picked out in gold) and, underneath, why. Then you do it:
  - **Put a new item in place**: it appears on the *New item* tray, and you drag it to
    the slot it belongs in (push onto the top, enqueue at the rear, insert at the end of
    the heap, hash an entry into its bucket, probe along to a free slot).
  - **Take an item out**: drag it to the *Drop to remove* bin (pop, dequeue,
    extractMin, an unlinked node, a removed entry).
  - **Swap two items**: drag one onto the other (every sort's swaps, the heap's sift up
    and sift down).
  - **Merge**: in merge sort, drag the smaller front item of two halves up into the
    row above; a small *here* arrow marks the place.
  - **Choose the next one**: grab the node the algorithm deals with next (BFS, DFS and
    Dijkstra's visits, a traversal's order, where a linked-list reference should now
    point, the next slot a search checks).

  A wrong move goes back where it came from and the card says **Not quite** and why;
  from the second miss on it gives the answer and lights the item. The **Step** button
  (or Enter) does the waiting move for you. When the operation ends the card says how
  many steps you did yourself and how many misses you made. The tray and the bin only
  appear at a station while one of its operations is running.

Every board has two columns: on the left that card (*Now* while watching, *Your turn*
when it is your move), and on the right the steps so far, newest last, with the
structure's state underneath.

On a desktop, hold the left mouse button on an item, turn to point at where it goes,
and let go: the item slides along the station under the pointer. In a headset, squeeze
the grip on it, point, and let go.

## Running it

Open the project in **Unity 6000.5.4f1** (URP, XR Interaction Toolkit 3, Input System).
`Assets/_Project/Scenes/01_TreeLab.unity` opens on load. Press Play.

A session starts at the menu in the middle of the hall, with the entrance behind you.
The menu has four pages: **Home** has a card for each structure and the mode switch,
**Controls** lists every control for the keyboard and mouse or for VR controllers,
**Settings** holds the mode, the animation speed and the sound, and **About** says what
Pivot is. A card takes you to its station, and the **Next station** button on every
board (or **N**) walks round the walls in order: tree, linked list, hash map, heap,
graph, linear probing, tree traversals, sorting, queue, stack, then back to the menu.

The rig is chosen at startup: a headset if an XR loader is running, otherwise the
desktop rig. `Assets/_Project/Settings/StartupConfig.asset` can force either.

## Controls

On a desktop the mouse steers the view and the centre of the screen is the pointer.

| Action | Key |
|---|---|
| Press a board button | Left mouse button |
| Move / run | W A S D / Left Shift |
| Up / down | Space / Left Ctrl |
| Grab / release a value or node, or a station item by hand | Left mouse button |
| Push or pull a held node | Scroll |
| Rotate a held node | Q / E |
| Frame the tree | F |
| Walk the tree in order | T |
| Undo / redo / start again | Z / Y / R |
| Empty tree for the order lesson | O |
| Next station | N |
| Watch / by hand | M |
| Back to the title | H |
| Hide or show the task card | G |
| Step through an operation | Enter |
| Release the cursor | Escape |
| Show the controls overlay | F1 |

The title screen lists the same controls, read from the input actions asset, so a
rebind shows there too.

A card in the top-left corner of the screen follows you round the lab: the station
you are nearest, what to do there now (in amber when it is your turn), how far through
the running operation is, and the shortcut keys.

### In a headset

Your controllers are drawn as hands, which close as you squeeze: the trigger curls the
index finger and the grip the rest. Point either hand's ray at a button or an item and
squeeze the grip to press or take hold of it. Turn your **left palm towards you** for the
hand menu: the station you are at, what to do now, how far through the operation is,
and Step, Mode, Next and Title buttons, pressed with the right hand.

| Button | Does |
|---|---|
| Grip (either hand) | Press a button; grab, drag and drop an item |
| Left stick | Move |
| Right stick | Turn; push forward and release over the floor to teleport |
| A (right) | Step: the next beat, or do the waiting move for me |
| B (right) | Next station |
| X (left) | Watch / by hand |
| Y (left) | Pin the hand menu open |
| Menu (left) | Back to the title |

The rig is the XR Interaction Toolkit's starter rig, with its controller models swapped
for the hands.

## Presenting an operation

- Each board's orange **Demo** button runs a short scripted show, for example deleting
  from the middle of a doubly linked list, or BFS and then Dijkstra on the same graph to
  show that the fewest edges is not always the cheapest way.
- Press **Enter** (or the board's **step** button) while an operation is playing to
  hold it and show one beat per press. Timed playback returns when it finishes.
- The **speed** button cycles normal, half, quarter and double speed for the session.
- The **mode** button switches between watching and doing it by hand (see above).

## Tests

Two suites, both run in batch mode:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.5.4f1\Editor\Unity.exe" -batchmode -runTests -testPlatform EditMode -projectPath . -testResults edit.xml
```

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.5.4f1\Editor\Unity.exe" -batchmode -runTests -testPlatform PlayMode -projectPath . -testResults play.xml
```

Unity Hub must be running for the licence, and the project must not be open in the
Editor at the same time.

- **EditMode** covers the models (the tree, rotations, layout, the stack, queue, linked
  list, hash map, heap, the five sorts, both searches, the graph searches, the four tree
  walks and linear probing), and checks
  the saved scene and prefabs as files. For each sort, the moves it narrates are replayed
  and must end where the sort ends.
- **PlayMode** drives the lab through the real input devices: the mouse clicking board
  buttons, the keyboard's keys, and grabs in the tree. It also checks things like the
  doubly linked delete re-pointing both neighbours before the node disappears, and
  Dijkstra painting A, C, G, E, F as the cheapest way to F. By hand, it drags items with
  the real mouse (a push dropped in the wrong slot and then the right one, a key probed
  past a taken slot, a bubble-sort swap), picks BFS's nodes in order, and has the step
  button do moves for you.

## Layout

| Folder | What is in it |
|---|---|
| `Scripts/Core` | The models. Plain C#, no Unity types. Each operation narrates its steps. |
| `Scripts/Structures` | The tree lab: its view, nodes and edges. |
| `Scripts/Stations` | The stations, their boards and buttons, and the guide between them. |
| `Scripts/Interaction` | Rigs, input actions, the mouse ray, desktop movement. |
| `Scripts/UI` | The title screen, the console, the help overlay. |
| `Tests` | EditMode tests, and `Tests/PlayMode` for the play tests. |

`ARCHITECTURE.md` records the rules the code keeps and why. `RELEASE.md` lists what must
change before a store build.

## Known limits

- It has been run on a Meta Quest 3 (see [`docs/QUEST3.md`](docs/QUEST3.md)). The latest
  readability pass came after that run and has not been re-tried in the headset yet. The
  hands' fit on the controllers and the palm angle for the hand menu are not tuned; Y pins
  the menu open.
- Frame time has not been measured on a Quest. Distant board text and buttons are culled
  past 7.5 metres to keep draw calls down, but the budget is unverified on hardware.
- The tree's on-screen hint panel is desktop only. A headset reads the same text on the
  console on the bench.
