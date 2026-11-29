using TMPro;
using UnityEngine;

namespace Pivot.Stations
{
    /// <summary>
    /// One slot of an array: a tile behind where an item sits, with its index beside it.
    /// Stacks, queues and the hash map's buckets are all arrays underneath, and showing the
    /// slots, empty or not, is what makes "top = 3" or "rear wraps to 0" mean something.
    /// </summary>
    public sealed class CellView : MonoBehaviour
    {
        [SerializeField] MeshRenderer _tile;
        [SerializeField] TMP_Text _index;

        [Tooltip("Optional. Shows what the slot holds, for an array drawn beside another view of the same data.")]
        [SerializeField] TMP_Text _value;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        MaterialPropertyBlock _block;

        public string Index
        {
            get { return _index != null ? _index.text : null; }
        }

        public void Show(int index, Vector3 localPosition, Color colour)
        {
            transform.localPosition = localPosition;
            if (_index != null) _index.text = index.ToString();
            SetColour(colour);
            gameObject.SetActive(true);
        }

        /// <summary>What the slot holds, or nothing for an empty slot.</summary>
        public void SetValue(string value)
        {
            if (_value != null) _value.text = value;
        }

        public string Value
        {
            get { return _value != null ? _value.text : null; }
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        public void SetColour(Color colour)
        {
            if (_tile == null) return;
            if (_block == null) _block = new MaterialPropertyBlock();

            _tile.GetPropertyBlock(_block);
            _block.SetColor(BaseColor, colour);
            _tile.SetPropertyBlock(_block);
        }

        /// <summary>Puts the index on the given side of the tile, in the tile's own units.</summary>
        public void PlaceIndex(Vector3 localOffset)
        {
            if (_index != null) _index.transform.localPosition = localOffset;
        }

#if UNITY_EDITOR
        public void EditorBind(MeshRenderer tile, TMP_Text index)
        {
            _tile = tile;
            _index = index;
        }

        public void EditorBind(MeshRenderer tile, TMP_Text index, TMP_Text value)
        {
            EditorBind(tile, index);
            _value = value;
        }
#endif
    }
}
