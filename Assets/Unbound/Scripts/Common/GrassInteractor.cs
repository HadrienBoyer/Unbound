using System.Collections.Generic;
using UnityEngine;

namespace Unbound.Common
{
    /// <summary>
    /// Attach to players, NPCs, or vehicles to bend URP instanced grass around them
    /// with zero per-frame allocations via a shared global shader vector array.
    /// </summary>
    [ExecuteAlways]
    public sealed class GrassInteractor : MonoBehaviour
    {
        private const int MaxInteractors = 16;
        private static readonly int InteractorsPropId = Shader.PropertyToID("_UnboundGrassInteractors");
        private static readonly int InteractorCountPropId = Shader.PropertyToID("_UnboundGrassInteractorCount");

        private static readonly List<GrassInteractor> _active = new(MaxInteractors);
        private static readonly Vector4[] _shaderBuffer = new Vector4[MaxInteractors];
        private static int _lastUploadFrame = -1;

        [SerializeField, Min(0.1f)] private float _radius = 1.5f;
        [SerializeField] private Vector3 _offset = Vector3.zero;

        public float Radius
        {
            get => _radius;
            set => _radius = Mathf.Max(0.1f, value);
        }

        private void OnEnable()
        {
            if (!_active.Contains(this)) _active.Add(this);
            SceneCache.Register(this);
        }

        private void OnDisable()
        {
            _active.Remove(this);
            SceneCache.Unregister(this);
            if (_active.Count == 0)
            {
                Shader.SetGlobalInt(InteractorCountPropId, 0);
            }
        }

        private void LateUpdate()
        {
            if (_lastUploadFrame == Time.frameCount) return;
            _lastUploadFrame = Time.frameCount;

            int count = 0;
            for (int i = 0; i < _active.Count && count < MaxInteractors; i++)
            {
                GrassInteractor interactor = _active[i];
                if (interactor == null) continue;

                Vector3 pos = interactor.transform.position + interactor._offset;
                _shaderBuffer[count++] = new Vector4(pos.x, pos.y, pos.z, interactor._radius);
            }

            Shader.SetGlobalInt(InteractorCountPropId, count);
            if (count > 0)
            {
                Shader.SetGlobalVectorArray(InteractorsPropId, _shaderBuffer);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.25f, 0.9f, 0.35f, 0.45f);
            Gizmos.DrawWireSphere(transform.position + _offset, _radius);
        }
    }
}
