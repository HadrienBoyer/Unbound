using UnityEngine;
using Unbound.Common;

namespace Unbound.POI
{
    /// <summary>
    /// Scene-placed or procedurally spawned Point of Interest instance.
    /// Designers can drop or move a POI in the Scene View and lock it as hand-placed.
    /// </summary>
    [ExecuteAlways]
    public sealed class POI : MonoBehaviour
    {
        [SerializeField, Inline] private POIData _data;
        [SerializeField] private bool _isHandPlaced = true;
        [SerializeField, ReadOnly] private ulong _worldId;

        public POIData Data
        {
            get => _data;
            set => _data = value;
        }

        public bool IsHandPlaced
        {
            get => _isHandPlaced;
            set => _isHandPlaced = value;
        }

        public ulong WorldId => _worldId != 0UL ? _worldId : (_worldId = this.GetStableWorldId());

        private void OnEnable()
        {
            _worldId = this.GetStableWorldId();
            SceneCache.Register(this);
        }

        private void OnDisable()
        {
            SceneCache.Unregister(this);
        }

        private void OnDrawGizmosSelected()
        {
            float flatR = _data != null ? _data.FlatRadius : 12f;
            float totalR = _data != null ? _data.TotalRadius : 24f;

            Gizmos.color = new Color(0.15f, 0.85f, 1f, 0.7f);
            Gizmos.DrawWireSphere(transform.position, flatR);
            Gizmos.color = new Color(0.15f, 0.85f, 1f, 0.25f);
            Gizmos.DrawWireSphere(transform.position, totalR);
        }
    }
}
