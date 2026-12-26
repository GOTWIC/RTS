using UnityEngine;

namespace Rts.Client
{
    /// <summary>
    /// A share from 0 to 1 that the server tells in steps, shown as if it told it all the time: it runs on at the
    /// speed of the last steps until the next one arrives.
    /// </summary>
    public sealed class SmoothShare
    {
        // Longer than the pause between two updates of a base
        private const float Longest = 0.4f;

        private long subject = long.MinValue;
        private float told, speed, since;

        public float Shown { get; private set; }

        /// <param name="about">Whatever the share is about. When that changes, it starts afresh.</param>
        public float Step(long about, float value, float deltaTime)
        {
            if (about != subject || value <= 0f)
            {
                subject = about;
                Shown = told = value;
                speed = since = 0f;
                return Shown;
            }
            since += deltaTime;
            if (value != told)
            {
                speed = since < Longest * 2f ? (value - told) / Mathf.Max(since, 0.05f) : 0f;
                told = value;
                since = 0f;
            }
            else if (since > Longest) { speed = 0f; }
            Shown = Mathf.Clamp01(Mathf.Lerp(Shown, told + speed * since, 1f - Mathf.Exp(-9f * deltaTime)));
            return Shown;
        }
    }
}
