# Pivot

Data structures you can pick up, move, and watch work. Pivot is a lab you walk around,
on a desktop or in a headset, with one station per structure. Every operation is played
back one step at a time, and a board beside the station says what each step did and why.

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
  green when its item is in its final place, merge sort brings out its temporary array,
  and binary search shows low, mid and high and greys out the half it has ruled out.

## Running it

Open the project in **Unity 6000.5.4f1** (URP, XR Interaction Toolkit 3, Input System).
`Assets/_Project/Scenes/01_TreeLab.unity` opens on load. Press Play.

A session starts at the title screen. Its buttons take you to a station, and the
**next station** button on every board (or **N**) walks the lab in order: tree, linked
list, hash map, heap, graph, sorting, queue, stack, then back to the title.

The rig is chosen at startup: a headset if an XR loader is running, otherwise the
desktop rig. `Assets/_Project/Settings/StartupConfig.asset` can force either.

## Controls

On a desktop the mouse steers the view and the centre of the screen is the pointer.

| Action | Key |
|---|---|
| Press a board button | Left mouse button |
| Move / run | W A S D / Left Shift |
| Up / down | Space / Left Ctrl |
| Grab / release a value or node | Left mouse button |
| Push or pull a held node | Scroll |
| Rotate a held node | Q / E |
| Frame the tree | F |
| Walk the tree in order | T |
| Undo / redo / start again | Z / Y / R |
| Empty tree for the order lesson | O |
| Next station | N |
| Step through an operation | Enter |
| Release the cursor | Escape |
| Show the controls | F1 |

The title screen lists the same controls, read from the input actions asset, so a
rebind shows there too.

In a headset, point a controller at a board button and squeeze the grip; the same grip
grabs values and nodes. The left stick moves, and the right stick turns, or teleports
when pushed forward and released over the floor. The rig is the XR Interaction Toolkit's
starter rig.

## Presenting an operation

- Each board's orange **Demo** button runs a short scripted show, for example deleting
  from the middle of a doubly linked list, or BFS and then Dijkstra on the same graph to
  show that the fewest edges is not always the cheapest way.
- Press **Enter** (or the board's **step** button) while an operation is playing to
  hold it and show one beat per press. Timed playback returns when it finishes.
- The **speed** button cycles normal, half, quarter and double speed for the session.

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
  list, hash map, heap, the five sorts, both searches and the graph searches), and checks
  the saved scene and prefabs as files. For each sort, the moves it narrates are replayed
  and must end where the sort ends.
- **PlayMode** drives the lab through the real input devices: the mouse clicking board
  buttons, the keyboard's keys, and grabs in the tree. It also checks things like the
  doubly linked delete re-pointing both neighbours before the node disappears, and
  Dijkstra painting A, C, G, E, F as the cheapest way to F.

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

- The headset path has not been run on a device in this round of work. The boards use
  the same ray interaction as the desktop, but nothing here has been checked in VR.
- Frame time has not been measured on a Quest. Distant board text and buttons are culled
  past 7.5 metres to keep draw calls down, but the budget is unverified on hardware.
- The tree's on-screen hint panel is desktop only. A headset reads the same text on the
  console on the bench.
