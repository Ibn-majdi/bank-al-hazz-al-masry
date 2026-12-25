// Minimal stand-in for the slice of UnityEngine that the rules scripts touch.
// Lives OUTSIDE Assets/, so Unity never compiles it — it exists only so the
// real gameplay scripts in Assets/Scripts can be compiled and unit-tested with
// plain `dotnet test`, with no Unity Editor and no Unity licence.
//
// The whole Unity surface used by the rules layer is: Mathf (4 methods),
// Random.Range, Time.deltaTime, MonoBehaviour, and three attributes.
// If that list ever grows, add it here — do not add Unity types to the rules.

using System;

namespace UnityEngine
{
    public static class Mathf
    {
        public static int Min(int a, int b) => Math.Min(a, b);
        public static int Max(int a, int b) => Math.Max(a, b);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static int Clamp(int value, int min, int max) =>
            value < min ? min : (value > max ? max : value);
        // Unity rounds halves to the even number, and the server must agree with the phones.
        public static int RoundToInt(float f) => (int)Math.Round(f);
    }

    public static class Random
    {
        // Deterministic in tests: seeded once so a failing test is reproducible.
        private static readonly System.Random Rng = new System.Random(20261222);

        /// <summary>Unity's int overload: max is EXCLUSIVE.</summary>
        public static int Range(int minInclusive, int maxExclusive) =>
            Rng.Next(minInclusive, maxExclusive);
    }

    public static class Time
    {
        /// <summary>Settable in tests so the match/turn clocks can be driven by hand.</summary>
        public static float deltaTime = 0f;
    }

    public static class Debug
    {
        public static void Log(object message) { }
        public static void LogWarning(object message) { }
        public static void LogError(object message) { }
    }

    /// <summary>
    /// Plain stand-in. Awake/Start are NOT called automatically here, which is
    /// deliberate: a test must construct and wire objects explicitly, the same
    /// way an authoritative host will have to.
    /// </summary>
    public class MonoBehaviour
    {
        public T GetComponent<T>() where T : class => null;
        public static T FindObjectOfType<T>() where T : class => null;
        public static T FindFirstObjectByType<T>() where T : class => null;
    }

    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
    public sealed class SerializeFieldAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
    public sealed class HeaderAttribute : Attribute
    {
        public HeaderAttribute(string header) { }
    }

    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
    public sealed class TooltipAttribute : Attribute
    {
        public TooltipAttribute(string tooltip) { }
    }
}
