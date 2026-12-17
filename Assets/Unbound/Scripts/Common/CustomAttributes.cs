using System;
using UnityEngine;

namespace Unbound.Common
{
    /// <summary>Renders a serialized field as read-only in the Unity Inspector.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class ReadOnlyAttribute : PropertyAttribute { }

    /// <summary>
    /// Range slider that only commits value changes when the user releases the slider
    /// or presses Enter, preventing redundant procedural rebuilds while dragging.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class DelayedRangeAttribute : PropertyAttribute
    {
        public readonly float Min;
        public readonly float Max;

        public DelayedRangeAttribute(float min, float max)
        {
            Min = min;
            Max = max;
        }
    }

    /// <summary>Displays a contextual help box above a field in the Inspector.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class HelpBoxAttribute : PropertyAttribute
    {
        public readonly string Message;
        public HelpBoxAttribute(string message) => Message = message;
    }

    /// <summary>Marks a parameterless method to be drawn as a button in custom inspectors.</summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class InspectorButtonAttribute : Attribute
    {
        public readonly string Label;
        public InspectorButtonAttribute(string label = null) => Label = label;
    }
}
