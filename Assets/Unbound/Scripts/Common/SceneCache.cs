using System;
using System.Collections.Generic;
using UnityEngine;

namespace Unbound.Common
{
    /// <summary>
    /// Fast type-indexed registry of active scene components (WorldStreamer, POIArea,
    /// POI, GrassInteractor) eliminating expensive FindObjectsByType calls in hot paths.
    /// </summary>
    public static class SceneCache
    {
        private static readonly Dictionary<Type, List<Component>> _registry = new(16);

        public static void Register<T>(T instance) where T : Component
        {
            if (instance == null) return;
            Type type = typeof(T);
            if (!_registry.TryGetValue(type, out var list))
            {
                list = new List<Component>(8);
                _registry[type] = list;
            }
            if (!list.Contains(instance))
            {
                list.Add(instance);
            }
        }

        public static void Unregister<T>(T instance) where T : Component
        {
            if (instance == null) return;
            if (_registry.TryGetValue(typeof(T), out var list))
            {
                list.Remove(instance);
            }
        }

        public static T GetFirst<T>() where T : Component
        {
            if (_registry.TryGetValue(typeof(T), out var list))
            {
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    if (list[i] == null)
                    {
                        list.RemoveAt(i);
                        continue;
                    }
                    return list[i] as T;
                }
            }
            return null;
        }

        public static void GetAll<T>(List<T> results) where T : Component
        {
            results.Clear();
            if (!_registry.TryGetValue(typeof(T), out var list)) return;

            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i] == null)
                {
                    list.RemoveAt(i);
                    continue;
                }
                if (list[i] is T typed)
                {
                    results.Add(typed);
                }
            }
        }

        public static void Clear() => _registry.Clear();
    }
}
