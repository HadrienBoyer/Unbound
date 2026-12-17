using UnityEngine;

namespace Unbound.Common
{
    /// <summary>
    /// Lightweight procedural invisible wall collider builder for steep cliffs,
    /// world borders, or POI enclosures to keep gameplay navigation clean.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class WallCollider : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float _height = 20f;
        [SerializeField, Min(0.2f)] private float _thickness = 1f;

        private BoxCollider _box;

        private void Awake()
        {
            _box = GetComponent<BoxCollider>();
        }

        public void ConfigureSegment(Vector3 start, Vector3 end)
        {
            if (_box == null) _box = GetComponent<BoxCollider>();

            Vector3 delta = end - start;
            float length = delta.magnitude;
            if (length < 0.01f) return;

            transform.position = (start + end) * 0.5f + Vector3.up * (_height * 0.5f);
            transform.rotation = Quaternion.LookRotation(delta.normalized, Vector3.up);
            _box.size = new Vector3(_thickness, _height, length);
        }
    }
}
