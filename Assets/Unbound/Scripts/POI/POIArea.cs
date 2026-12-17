using UnityEngine;
using Unbound.Common;

namespace Unbound.POI
{
    /// <summary>
    /// Designer-editable world region controlling POI density, tag affinity boosts,
    /// or exclusion zones (e.g., keep a sacred valley free of procedural settlements).
    /// </summary>
    [ExecuteAlways]
    public sealed class POIArea : MonoBehaviour
    {
        [SerializeField, Min(5f)] private float _radius = 80f;
        [SerializeField] private bool _excludeProceduralPOIs;
        [SerializeField] private POITagBoosts _tagBoosts = new();

        public float Radius => _radius;
        public bool ExcludeProceduralPOIs => _excludeProceduralPOIs;
        public POITagBoosts TagBoosts => _tagBoosts;

        private void OnEnable() => SceneCache.Register(this);
        private void OnDisable() => SceneCache.Unregister(this);

        public bool ContainsXZ(Vector3 worldPos)
        {
            float dx = worldPos.x - transform.position.x;
            float dz = worldPos.z - transform.position.z;
            return (dx * dx + dz * dz) <= (_radius * _radius);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = _excludeProceduralPOIs
                ? new Color(1f, 0.25f, 0.25f, 0.5f)
                : new Color(1f, 0.8f, 0.2f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, _radius);
        }
    }
}
