#if UNITY_EDITOR
using System;
using UnityEditor;

namespace Unbound.Common
{
    /// <summary>
    /// Hooks into EditorApplication.update to drive WorldStreamerInEditor and
    /// main-thread Dispatcher callbacks smoothly in Edit Mode.
    /// </summary>
    [InitializeOnLoad]
    public static class EditorFramePump
    {
        public static event Action OnEditorTick;

        static EditorFramePump()
        {
            EditorApplication.update -= Pump;
            EditorApplication.update += Pump;
        }

        private static void Pump()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            Dispatcher.Drain(16);
            OnEditorTick?.Invoke();
        }
    }
}
#endif
