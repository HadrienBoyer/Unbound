using UnityEngine;
using Unbound.Utils;

namespace Unbound.Common
{
    /// <summary>
    /// Deterministic persistent identity helpers for hand-placed POIs, stamps,
    /// and chunk artifacts so manual edits remain bound to the right objects.
    /// </summary>
    public static class ObjectIdExt
    {
        public static ulong GetStableWorldId(this Component component)
        {
            if (component == null) return 0UL;
            Vector3 p = component.transform.position;
            int qx = Mathf.RoundToInt(p.x * 100f);
            int qz = Mathf.RoundToInt(p.z * 100f);
            int nameHash = component.gameObject.name.GetHashCode();
            return InternalHelper.HashCoords(qx, qz, nameHash);
        }

        public static string GetShortHexId(this Component component)
        {
            return component.GetStableWorldId().ToString("X16");
        }
    }
}
