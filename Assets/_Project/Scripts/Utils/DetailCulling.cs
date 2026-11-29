using Pivot.Interaction;
using UnityEngine;

namespace Pivot.Utils
{
    /// <summary>
    /// Stops drawing small detail — board text, buttons, slot numbers — beyond the distance it
    /// can be read from. From the title the whole lab is in view, and without this every board
    /// in it costs its draw calls while showing nothing but specks.
    /// </summary>
    public sealed class DetailCulling : MonoBehaviour
    {
        [SerializeField] string _layer = "Detail";

        [Tooltip("Metres from the eye beyond which the layer is not drawn.")]
        [SerializeField] float _distance = 7.5f;

        void Start()
        {
            RigManager rig = RigManager.Instance;
            int layer = LayerMask.NameToLayer(_layer);
            if (rig == null || rig.ActiveCamera == null || layer < 0) return;

            float[] distances = rig.ActiveCamera.layerCullDistances;
            distances[layer] = _distance;
            rig.ActiveCamera.layerCullDistances = distances;
        }
    }
}
