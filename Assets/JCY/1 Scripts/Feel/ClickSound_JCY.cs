using System;
using UnityEngine;

namespace JCY
{
    /// <summary>짧은 조작음. 소리 파일 없이 코드로 만든다.</summary>
    public static class ClickSound_JCY
    {
        private const int SampleRate = 44100;

        private static AudioClip snap, deny, collect, kill, ding;

        /// <summary>끝까지 당겼을 때의 "딱".</summary>
        public static AudioClip Snap => snap != null ? snap : snap = Create("Snap_JCY", 0.05f, time =>
            (Mathf.Sin(time * 1900f * Mathf.PI * 2f) * 0.6f + Noise(time) * 0.4f) * Mathf.Exp(-time * 120f));

        /// <summary>수분이 모자랄 때의 "틱틱".</summary>
        public static AudioClip Deny => deny != null ? deny : deny = Create("Deny_JCY", 0.16f, time =>
        {
            float local = time < 0.075f ? time : time - 0.075f;
            return Mathf.Sin(local * 210f * Mathf.PI * 2f) * Mathf.Exp(-local * 45f);
        });

        /// <summary>영양이나 수분 방울이 들어올 때의 "뽁".</summary>
        public static AudioClip Collect => collect != null ? collect : collect = Create("Collect_JCY", 0.09f, time =>
            Mathf.Sin((620f + 2600f * time) * time * Mathf.PI * 2f) * Mathf.Exp(-time * 45f));

        /// <summary>킬 표시가 꽂힐 때의 묵직한 "챙".</summary>
        public static AudioClip Kill => kill != null ? kill : kill = Create("Kill_JCY", 0.45f, time =>
            Mathf.Sin(time * 85f * Mathf.PI * 2f) * 0.5f * Mathf.Exp(-time * 22f)
            + (Mathf.Sin(time * 1320f * Mathf.PI * 2f) + Mathf.Sin(time * 1985f * Mathf.PI * 2f) * 0.6f) * 0.25f * Mathf.Exp(-time * 11f)
            + Noise(time) * 0.25f * Mathf.Exp(-time * 70f));

        /// <summary>굴러가던 숫자가 멈출 때의 "띵!".</summary>
        public static AudioClip Ding => ding != null ? ding : ding = Create("Ding_JCY", 0.9f, time =>
            (Mathf.Sin(time * 2093f * Mathf.PI * 2f) * 0.55f * Mathf.Exp(-time * 5f)
            + Mathf.Sin(time * 4186f * Mathf.PI * 2f) * 0.25f * Mathf.Exp(-time * 9f)
            + Mathf.Sin(time * 5650f * Mathf.PI * 2f) * 0.15f * Mathf.Exp(-time * 18f)) * 0.8f);

        private static float Noise(float time) => Mathf.PerlinNoise(time * 9000f, 0.5f) * 2f - 1f;

        private static AudioClip Create(string clipName, float length, Func<float, float> wave)
        {
            var samples = new float[Mathf.CeilToInt(length * SampleRate)];
            for (int i = 0; i < samples.Length; i++)
            {
                float time = (float)i / SampleRate;
                float edge = Mathf.Min(1f, i / 40f, (samples.Length - 1 - i) / 200f); // 시작과 끝에서 튀는 소리를 막는다
                samples[i] = wave(time) * edge;
            }
            AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
