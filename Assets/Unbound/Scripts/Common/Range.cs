using System;
using UnityEngine;

namespace Unbound.Common
{
    [Serializable]
    public struct FloatRange
    {
        public float Min;
        public float Max;

        public FloatRange(float min, float max)
        {
            Min = min;
            Max = max;
        }

        public float Span => Max - Min;
        public float Center => (Min + Max) * 0.5f;

        public float Lerp(float t) => Mathf.Lerp(Min, Max, t);
        public float InverseLerp(float value) => Mathf.InverseLerp(Min, Max, value);
        public float Clamp(float value) => Mathf.Clamp(value, Min, Max);
        public bool Contains(float value) => value >= Min && value <= Max;
        public float Next(ref Rnd rnd) => rnd.NextFloat(Min, Max);
    }

    [Serializable]
    public struct IntRange
    {
        public int Min;
        public int Max;

        public IntRange(int min, int max)
        {
            Min = min;
            Max = max;
        }

        public int Span => Max - Min;
        public int Clamp(int value) => Mathf.Clamp(value, Min, Max);
        public bool Contains(int value) => value >= Min && value <= Max;
        public int NextInclusive(ref Rnd rnd) => rnd.NextInt(Min, Max + 1);
    }
}
