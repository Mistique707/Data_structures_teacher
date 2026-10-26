using System;
using System.Collections.Generic;
using Pivot.Core;
using Pivot.Structures;
using Pivot.Utils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace Pivot.Interaction
{
    public enum DropOutcome
    {
        /// <summary>Let go on the slot that accepts it. It is now a node in the tree.</summary>
        Placed,

        /// <summary>Let go on a slot that does not accept it. Refused and sent home.</summary>
        Refused,

        /// <summary>Let go without lining it up on any slot. Sent home.</summary>
        NotAimed
    }

    /// <summary>
    /// The values waiting to go into the tree, and what happens when one is carried.
    ///
    /// Picking one up shows every empty slot. Letting go on a slot asks the rules, in
    /// exactly the words a dragged node would get. A legal drop becomes a real insert
    /// into the live model; an illegal one is refused with the interval named and the
    /// orb flies home. It is never quietly moved to the slot it should have gone in:
    /// the refusal is the lesson, and correcting it for the player would delete it.
    ///
    /// Which orbs are on offer is not tracked here, it is read off the tree: an orb is
    /// in the bin exactly when its value is not in the tree. Undo, redo and reset then
    /// bring orbs back without this knowing they happened.
    ///
    /// The bin also takes values back. A node of the tree carried to the bin and let go
    /// there is deleted from the tree, and if it is one of the bin's values its orb
    /// reappears, by the same rule.
    /// </summary>
    public sealed class OrbBin : MonoBehaviour
    {
        [SerializeField] TreeLab _lab;
        [SerializeField] SlotField _slots;
        [SerializeField] ThemeSO _theme;
        [SerializeField] BinOrb[] _orbs = new BinOrb[0];

        [Tooltip("Seconds for a refused or unaimed orb to fly back to its place in the bin.")]
        [SerializeField, Range(0.1f, 1.5f)] float _returnDuration = 0.55f;

        [Tooltip("Label push, as a fraction of the orb's diameter.")]
        [SerializeField, Range(0.4f, 1f)] float _labelPush = 0.55f;

        [Tooltip("How close to the middle of the bin, in metres, a carried tree node has to be " +
                 "lined up for letting go to delete it.")]
        [SerializeField] float _deleteRadius = 0.32f;

        [Tooltip("Height of the middle of the bin's opening above its origin, in metres.")]
        [SerializeField] float _openingHeight = 0.3f;

        BinOrb _carried;
        int _aimed = -1;
        bool _dirty = true;
        float _idleTime;

        int _heldTreeNode;
        bool _treeNodeOverBin;

        /// <summary>An orb was picked up.</summary>
        public event Action<BinOrb> PickedUp;

        /// <summary>The slot a carried orb is lined up with changed. -1 is none.</summary>
        public event Action<BinOrb, int> AimChanged;

        /// <summary>An orb was let go. The string is the refusal, verbatim, when there is one.</summary>
        public event Action<BinOrb, DropOutcome, string> Dropped;

        /// <summary>A node of the tree was let go over the bin and deleted. The int is its value.</summary>
        public event Action<int> Deleted;

        public BinOrb Carried
        {
            get { return _carried; }
        }

        public IReadOnlyList<BinOrb> Orbs
        {
            get { return _orbs; }
        }

        public SlotField Slots
        {
            get { return _slots; }
        }

        /// <summary>True while a node of the tree is carried lined up with the bin.</summary>
        public bool TreeNodeOverBin
        {
            get { return _treeNodeOverBin; }
        }

        /// <summary>How many orbs are still waiting in the bin.</summary>
        public int Waiting
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _orbs.Length; i++)
                {
                    if (_orbs[i] != null && _orbs[i].gameObject.activeSelf) n++;
                }

                return n;
            }
        }

        void OnEnable()
        {
            for (int i = 0; i < _orbs.Length; i++)
            {
                if (_orbs[i] == null) continue;
                _orbs[i].Grab.selectEntered.AddListener(OnPickedUp);
                _orbs[i].Grab.selectExited.AddListener(OnLetGo);
            }

            if (_lab != null) _lab.Changed += MarkDirty;
            _dirty = true;
        }

        void OnDisable()
        {
            for (int i = 0; i < _orbs.Length; i++)
            {
                if (_orbs[i] == null || _orbs[i].Grab == null) continue;
                _orbs[i].Grab.selectEntered.RemoveListener(OnPickedUp);
                _orbs[i].Grab.selectExited.RemoveListener(OnLetGo);
            }

            if (_lab != null) _lab.Changed -= MarkDirty;
        }

        void MarkDirty()
        {
            _dirty = true;
        }

        static Transform Viewer()
        {
            RigManager rig = RigManager.Instance;
            return rig != null ? rig.Viewer : null;
        }

        // -------------------------------------------------------------- carrying

        void OnPickedUp(SelectEnterEventArgs args)
        {
            BinOrb orb = args.interactableObject.transform.GetComponent<BinOrb>();
            if (orb == null) return;

            // It may still be on its way home from the last attempt.
            TweenRunner.Instance.Cancel(orb.transform, TweenChannel.Position);
            if (orb.View != null) orb.View.SetHighlight(Color.white, 0f);

            _carried = orb;
            _aimed = -1;
            if (_slots != null) _slots.Show(orb.Value, Viewer());

            Action<BinOrb> handler = PickedUp;
            if (handler != null) handler(orb);
        }

        void OnLetGo(SelectExitEventArgs args)
        {
            BinOrb orb = args.interactableObject.transform.GetComponent<BinOrb>();
            if (orb == null || orb != _carried) return;

            int aimed = _slots != null ? _slots.Aim(orb.transform.position) : -1;
            EmptySlot slot = aimed >= 0 ? _slots.SlotAt(aimed) : default(EmptySlot);

            if (_slots != null) _slots.Hide();
            _carried = null;
            _aimed = -1;

            if (aimed < 0)
            {
                SendHome(orb, false);
                Report(orb, DropOutcome.NotAimed, null);
                return;
            }

            ValidationResult verdict = _lab.ValidateInto(orb.Value, slot.ParentId, slot.Side);
            if (!verdict.Ok)
            {
                SendHome(orb, true);
                AudioService.Fire(Sfx.Error);
                Report(orb, DropOutcome.Refused, verdict.Reason);
                return;
            }

            int nodeId;
            if (!_lab.TryInsert(orb.Value, out nodeId))
            {
                SendHome(orb, false);
                Report(orb, DropOutcome.NotAimed, null);
                return;
            }

            // The node the model just made starts where the orb was let go, and the orb
            // itself goes when the bin next syncs with the tree, so it is one object
            // travelling into its slot rather than one vanishing and another appearing.
            _lab.View.LaunchFrom(nodeId, orb.transform.position);
            AudioService.Fire(Sfx.Chime);
            Report(orb, DropOutcome.Placed, null);
        }

        void Report(BinOrb orb, DropOutcome outcome, string reason)
        {
            Action<BinOrb, DropOutcome, string> handler = Dropped;
            if (handler != null) handler(orb, outcome, reason);
        }

        void SendHome(BinOrb orb, bool refused)
        {
            NodeView view = orb.View;
            AnimationCurve curve = _theme != null ? _theme.Reflow : null;

            if (refused && view != null && _theme != null)
            {
                view.SetHighlight(_theme.InvalidDrop, 0.85f);
                TweenRunner.Instance.Move(orb.transform, orb.HomePosition, _returnDuration, curve,
                    () => view.SetHighlight(Color.white, 0f));
            }
            else
            {
                TweenRunner.Instance.Move(orb.transform, orb.HomePosition, _returnDuration, curve);
            }

            TweenRunner.Instance.RotateTo(orb.transform, orb.HomeRotation, _returnDuration, curve);
        }

        // ------------------------------------------------------------ per frame

        void LateUpdate()
        {
            WatchHeldTreeNode();
            if (_dirty) SyncWithTree();

            if (_carried != null && _slots != null)
            {
                int aimed = _slots.Aim(_carried.transform.position);
                if (aimed != _aimed)
                {
                    _aimed = aimed;
                    Action<BinOrb, int> handler = AimChanged;
                    if (handler != null) handler(_carried, aimed);
                }
            }

            _idleTime += Time.deltaTime;
            Transform viewer = Viewer();

            for (int i = 0; i < _orbs.Length; i++)
            {
                BinOrb orb = _orbs[i];
                if (orb == null || !orb.gameObject.activeSelf || orb.View == null) continue;

                orb.View.ApplyIdle(_idleTime, _theme);
                if (viewer != null) orb.View.FaceLabel(viewer.position, orb.View.Body.lossyScale.x * _labelPush);
            }
        }

        /// <summary>
        /// Follows a node of the tree while it is carried, and deletes it if it is let go
        /// lined up with the bin. Read off the view rather than off a grab event, so it works
        /// for whichever rig is carrying it.
        /// </summary>
        void WatchHeldTreeNode()
        {
            if (_lab == null || _lab.View == null) return;

            int held = _lab.View.HeldNodeId();
            if (held != 0)
            {
                NodeView view;
                _heldTreeNode = held;
                _treeNodeOverBin = _lab.View.TryGetNode(held, out view) && LinedUpWithBin(view.transform.position);
                return;
            }

            if (_heldTreeNode == 0) return;

            int released = _heldTreeNode;
            bool overBin = _treeNodeOverBin;
            _heldTreeNode = 0;
            _treeNodeOverBin = false;
            if (!overBin) return;

            BstNode node = _lab.Tree.GetById(released);
            int value = node != null ? node.Value : 0;
            if (!_lab.TryDelete(released)) return;

            AudioService.Fire(Sfx.Pop);
            Action<int> handler = Deleted;
            if (handler != null) handler(value);
        }

        /// <summary>
        /// Whether a point lines up with the bin's opening as seen from the viewer: the
        /// same by-eye test the slots use, so a node held out in front of the bin counts.
        /// </summary>
        bool LinedUpWithBin(Vector3 point)
        {
            Vector3 opening = transform.position + Vector3.up * _openingHeight;
            Vector3 onPlane = point;

            Transform viewer = Viewer();
            if (viewer != null)
            {
                Vector3 facing = viewer.position - opening;
                facing.y = 0f;
                if (facing.sqrMagnitude > 1e-6f)
                {
                    Plane plane = new Plane(facing.normalized, opening);
                    Ray sight = new Ray(viewer.position, point - viewer.position);
                    float distance;
                    if (plane.Raycast(sight, out distance)) onPlane = sight.GetPoint(distance);
                }
            }

            return (onPlane - opening).sqrMagnitude <= _deleteRadius * _deleteRadius;
        }

        /// <summary>
        /// An orb is in the bin exactly when its value is not in the tree. Run after the
        /// frame's events rather than inside them, so an orb is never switched off from
        /// within its own release callback.
        /// </summary>
        void SyncWithTree()
        {
            _dirty = false;
            if (_lab == null || _lab.Tree == null) return;

            for (int i = 0; i < _orbs.Length; i++)
            {
                BinOrb orb = _orbs[i];
                if (orb == null || orb == _carried) continue;

                bool waiting = !_lab.Tree.Contains(orb.Value);
                if (orb.gameObject.activeSelf == waiting) continue;

                if (!waiting)
                {
                    TweenRunner.Instance.CancelAll(orb.transform);
                    orb.gameObject.SetActive(false);
                    continue;
                }

                // Back in the bin: undo, redo or reset took its value out of the tree.
                orb.transform.SetPositionAndRotation(orb.HomePosition, orb.HomeRotation);
                orb.gameObject.SetActive(true);
                if (orb.View != null)
                {
                    orb.View.SetHighlight(Color.white, 0f);
                    if (_theme != null)
                    {
                        TweenRunner.Instance.Punch(orb.View.Body, orb.View.RestScale, _theme.SpawnPunch,
                            _theme.PopDuration, _theme.Pop);
                    }
                }
            }
        }

#if UNITY_EDITOR
        public void EditorBind(TreeLab lab, SlotField slots, ThemeSO theme, BinOrb[] orbs)
        {
            _lab = lab;
            _slots = slots;
            _theme = theme;
            _orbs = orbs;
        }
#endif
    }
}
