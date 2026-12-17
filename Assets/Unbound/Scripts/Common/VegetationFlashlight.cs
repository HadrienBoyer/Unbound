using UnityEngine;

namespace Unbound.Common
{
    /// <summary>
    /// Gameplay & level-design helper that parts or fades dense vegetation within
    /// a forward cone / radius so characters, loot, or roads stay readable.
    /// </summary>
    [ExecuteAlways]
    public sealed class VegetationFlashlight : MonoBehaviour
    {
        private static readonly int OriginPropId = Shader.PropertyToID("_UnboundVegFlashlightOrigin");
        private static readonly int DirPropId = Shader.PropertyToID("_UnboundVegFlashlightDir");

        [SerializeField, Min(0.5f)] private float _range = 12f;
        [SerializeField, Range(0f, 1f)] private float _strength = 1f;

        private void LateUpdate()
        {
            Vector3 pos = transform.position;
            Vector3 fwd = transform.forward;
            Shader.SetGlobalVector(OriginPropId, new Vector4(pos.x, pos.y, pos.z, _range));
            Shader.SetGlobalVector(DirPropId, new Vector4(fwd.x, fwd.y, fwd.z, _strength));
        }

        private void OnDisable()
        {
            Shader.SetGlobalVector(DirPropId, Vector4.zero);
        }
    }
}
