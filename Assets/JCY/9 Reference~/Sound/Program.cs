using System;
using System.IO;

// 균사 효과음 합성기. 실행: dotnet run -- <출력 폴더>
// 숫자를 바꾸고 다시 실행하면 같은 이름의 wav를 덮어쓴다.
internal static class Program
{
    private const int Rate = 44100;
    private static Random random = new Random(1);
    private static string folder = "";

    private static void Main(string[] args)
    {
        folder = args[0];
        Directory.CreateDirectory(folder);

        Make("Grow_Loop", 100, GrowLoop, 0.28f);
        Make("Rot_Loop", 200, RotLoop, 0.28f);
        for (int i = 1; i <= 3; i++) Make($"Shoot_{i}", 300 + i, Shoot, 0.45f);
        for (int i = 1; i <= 3; i++) Make($"Infect_{i}", 400 + i, Infect, 0.7f);
        for (int i = 1; i <= 2; i++) Make($"RotDone_{i}", 500 + i, RotDone, 0.8f);
        for (int i = 1; i <= 3; i++) Make($"SporeRelease_{i}", 600 + i, SporeRelease, 0.6f);
        for (int i = 1; i <= 4; i++) Make($"SporePop_{i}", 700 + i, SporePop, 0.85f);
        for (int i = 1; i <= 2; i++) Make($"FoodBurst_{i}", 800 + i, FoodBurst, 0.95f);
        for (int i = 1; i <= 3; i++) Make($"Leak_{i}", 900 + i, Leak, 0.7f);
    }

    // ---------- 소리 ----------
    // 거품이나 음이 또렷한 소리는 쓰지 않는다. 마른 섬유, 포자 가루, 눅눅하고 낮은 울림으로만 만든다.

    // 멀리서 "스스스" 하고 은은하게 일렁이며 번지는 소리. 계속 반복되므로 귀에 걸리지 않아야 한다.
    // 3000Hz 위가 세거나 음절 사이가 완전히 비면 거슬린다.
    private static float[] GrowLoop()
    {
        float[] b = New(4f);
        AddLoopNoise(b, 600f, 0.9f, 0.10f, 2);
        AddLoopNoise(b, 1500f, 0.9f, 0.06f, 3);
        AddDrone(b, 110f, 0.022f, 1);
        AddDrone(b, 116.5f, 0.018f, 2);
        for (int i = 0; i < 12; i++) // 앞뒤가 겹쳐서 끊기지 않고 물결친다
        {
            float f = Range(1300f, 1900f);
            AddSlither(b, i / 3f + Range(0f, 0.08f), Range(0.55f, 0.75f), f, f * Range(0.75f, 1.1f), 1f, Range(0.3f, 0.45f));
        }
        return b;
    }

    // 보송한 곰팡이가 음식을 뒤덮으며 삭아 가는 소리. 낮고 눅눅한 숨결 위에 잔 바스락거림.
    private static float[] RotLoop()
    {
        float[] b = New(4f);
        AddLoopNoise(b, 150f, 0.6f, 0.20f, 2);
        AddLoopNoise(b, 700f, 0.5f, 0.09f, 3);
        AddLoopNoise(b, 5000f, 0.5f, 0.03f, 5);
        for (int i = 0; i < 420; i++)
            AddNoiseHit(b, Range(0f, 4f), Range(0.001f, 0.004f), Range(900f, 3600f), 1.2f, Range(0.03f, 0.16f), true);
        for (int i = 0; i < 9; i++) AddCreak(b, Range(0f, 4f), Range(0.25f, 0.6f), Range(18f, 32f), Range(14f, 26f), Range(260f, 620f), 0.3f, true);
        return b;
    }

    // 균사가 "스슥" 하고 미끄러져 나가는 소리. 세게 치거나 음이 빠르게 올라가면 채찍처럼 들린다.
    private static float[] Shoot()
    {
        float[] b = New(0.45f);
        float k = Range(0.9f, 1.1f);
        AddSlither(b, 0f, 0.16f, 2900f * k, 2700f * k, 1.2f, 0.7f);
        AddSlither(b, 0.11f, 0.28f, 3300f * k, 2500f * k, 1.2f, 1f);
        AddSlither(b, 0.02f, 0.34f, 620f * k, 480f * k, 1.5f, 0.7f);
        return b;
    }

    // 균사가 겉면을 뜯고 파고드는 소리.
    private static float[] Infect()
    {
        float[] b = New(0.55f);
        float k = Range(0.85f, 1.15f);
        AddNoiseHit(b, 0f, 0.02f, 380f * k, 0.8f, 1.1f, false);
        AddSweep(b, 0f, 0.22f, 1500f * k, 500f * k, 0.7f, 0.6f, 0.006f);
        AddCreak(b, 0.03f, 0.3f, 90f * k, 38f * k, 750f * k, 0.8f, false);
        AddCrackle(b, 0.02f, 0.45f, 30, 900f, 4200f, 0.6f, false);
        return b;
    }

    // 속이 다 삭아 푸석하게 내려앉는 소리.
    private static float[] RotDone()
    {
        float[] b = New(1.3f);
        float k = Range(0.9f, 1.1f);
        AddSweep(b, 0f, 0.5f, 170f * k, 70f, 0.9f, 1.5f, 0.01f);
        AddSweep(b, 0f, 0.8f, 1100f * k, 240f, 0.6f, 0.8f, 0.02f);
        AddCreak(b, 0f, 0.55f, 75f * k, 20f, 480f * k, 0.9f, false);
        AddCrackle(b, 0f, 0.9f, 70, 600f, 3600f, 0.6f, false);
        AddSweep(b, 0.25f, 1f, 5200f, 2600f, 0.6f, 0.16f, 0.2f); // 내려앉는 가루
        return b;
    }

    // 포자가 마디에서 푸스스 떨어져 나와 떠오르는 소리.
    private static float[] SporeRelease()
    {
        float[] b = New(0.6f);
        float k = Range(0.88f, 1.15f);
        AddNoiseHit(b, 0f, 0.006f, 1100f * k, 0.8f, 0.6f, false);
        AddSweep(b, 0f, 0.5f, 1500f * k, 3800f * k, 0.6f, 0.5f, 0.07f);
        AddCrackle(b, 0f, 0.3f, 12, 2500f, 7000f, 0.4f, false);
        return b;
    }

    // 포자가 퍽 터지고, 한 박자 뒤 마른 가지가 쩌억 갈라지며 균사가 뻗어 나가는 소리.
    private static float[] SporePop()
    {
        float[] b = New(1f);
        float k = Range(0.88f, 1.14f);
        AddNoiseHit(b, 0f, 0.006f, 1900f * k, 0.5f, 2f, false);
        AddNoiseHit(b, 0f, 0.028f, 210f * k, 0.8f, 3f, false);
        AddSweep(b, 0.004f, 0.2f, 1600f * k, 600f * k, 0.5f, 1f, 0.004f);
        AddWoodCrack(b, 0.12f, 0.3f, 0.026f, 0.06f, 620f * k, 1.5f);
        AddTendrils(b, 0.24f, 0.7f, 5, 750f * k, 0.55f);
        return b;
    }

    // 음식이 낮고 크게 퍽 터지고, 한 박자 뒤 통나무가 쩌억 쪼개지며 균사가 사방으로 뻗는 소리.
    private static float[] FoodBurst()
    {
        float[] b = New(1.7f);
        float k = Range(0.92f, 1.08f);
        AddNoiseHit(b, 0f, 0.012f, 1100f * k, 0.5f, 2.2f, false);
        AddNoiseHit(b, 0f, 0.075f, 95f * k, 0.9f, 5f, false);
        AddSweep(b, 0f, 0.35f, 1500f * k, 200f, 0.5f, 1.6f, 0.004f);
        AddWoodCrack(b, 0.17f, 0.55f, 0.03f, 0.085f, 430f * k, 4.2f);
        AddTendrils(b, 0.4f, 1.2f, 8, 560f * k, 0.7f);
        return b;
    }

    // 물러진 껍질이 찢기며 즙이 배어 나오는 소리.
    private static float[] Leak()
    {
        float[] b = New(0.6f);
        float k = Range(0.88f, 1.15f);
        AddCreak(b, 0f, 0.12f, 120f * k, 60f * k, 900f * k, 0.7f, false);
        AddSweep(b, 0.02f, 0.3f, 2000f * k, 800f * k, 0.8f, 0.8f, 0.01f);
        AddSweep(b, 0.2f, 0.32f, 1300f * k, 600f * k, 0.8f, 0.35f, 0.04f);
        AddCrackle(b, 0.04f, 0.4f, 12, 900f, 2600f, 0.4f, false);
        return b;
    }

    // ---------- 재료 ----------

    /// <summary>마른 섬유가 잘게 부서지는 소리. 앞쪽에 몰려 있다가 드문드문해진다.</summary>
    private static void AddCrackle(float[] b, float start, float length, int count, float low, float high, float volume, bool loop)
    {
        for (int i = 0; i < count; i++)
        {
            float t = Range(0f, 1f) * Range(0f, 1f);
            AddNoiseHit(b, start + t * length, Range(0.0008f, 0.005f), Range(low, high), 1.6f, volume * Range(0.25f, 1f) * (1f - 0.7f * t), loop);
        }
    }

    /// <summary>나무가 쩌억 갈라지는 소리. 처음에 크게 갈라지고 점점 벌어지며 굵게 끊긴다. 간격이 0.02초보다 짧으면 괴물이 으르렁대는 소리로 들린다.</summary>
    private static void AddWoodCrack(float[] b, float start, float length, float firstGap, float lastGap, float body, float volume)
    {
        for (float t = 0f; t < length;)
        {
            float progress = t / length;
            float hit = volume * Range(0.45f, 1f) * (1f - 0.65f * progress);
            // 나무통의 울림 두 개와 결이 끊기는 딱 소리. 음 높이가 올라가면 채찍이나 거품처럼 들리므로 조금씩 내려간다.
            float pitch = body * (1f - 0.25f * progress) * Range(0.94f, 1.06f);
            AddNoiseHit(b, start + t, Range(0.010f, 0.018f), pitch, 4f, hit * 1.3f, false);
            AddNoiseHit(b, start + t, Range(0.006f, 0.010f), pitch * 2.63f, 4f, hit, false);
            AddNoiseHit(b, start + t, 0.0015f, pitch * 5f, 1f, hit * 1f, false);
            t += (firstGap + (lastGap - firstGap) * progress) * Range(0.6f, 1.4f);
        }
    }

    /// <summary>균사 가닥들이 차례로 뻗어 나가는 소리. 뒤로 갈수록 작고 드물다.</summary>
    private static void AddTendrils(float[] b, float start, float length, int count, float frequency, float volume)
    {
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / count;
            float strand = Math.Min(Range(0.16f, 0.32f), length * (1f - t));
            float at = start + t * length;
            float fade = volume * (1f - 0.8f * t);
            float f = frequency * Range(0.8f, 1.5f);
            AddSlither(b, at, strand, f, f * Range(1.1f, 1.5f), 1.4f, fade);
        }
    }

    /// <summary>섬유가 끊길 듯 뜯기는 소리. 1초에 from번에서 to번으로 불규칙하게 걸렸다 풀린다.</summary>
    private static void AddCreak(float[] b, float start, float length, float from, float to, float frequency, float volume, bool loop)
    {
        for (float t = 0f; t < length;)
        {
            float progress = t / length;
            float envelope = (float)Math.Sin(Math.PI * Math.Sqrt(progress)) * 0.85f + 0.15f * (1f - progress);
            AddNoiseHit(b, start + t, Range(0.002f, 0.006f), frequency * Range(0.75f, 1.3f), 2f, volume * envelope * Range(0.4f, 1f), loop);
            t += Range(0.55f, 1.45f) / (from + (to - from) * progress);
        }
    }

    /// <summary>짧게 툭 치는 잡음.</summary>
    private static void AddNoiseHit(float[] b, float start, float decay, float frequency, float q, float volume, bool loop)
    {
        var filter = new Filter();
        int offset = (int)(start * Rate);
        int count = (int)(decay * 6f * Rate);
        for (int i = 0; i < count; i++)
        {
            float envelope = (float)Math.Exp(-i / (decay * Rate)) * Attack(i, 0.0008f) * (1f - (float)i / count);
            Put(b, offset + i, filter.Band(Noise(), frequency, q) * volume * envelope, loop);
        }
    }

    /// <summary>필터가 from에서 to로 움직이는 바람 소리.</summary>
    private static void AddSweep(float[] b, float start, float length, float from, float to, float q, float volume, float attack)
    {
        var filter = new Filter();
        int offset = (int)(start * Rate);
        int count = (int)(length * Rate);
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / count;
            float frequency = from * (float)Math.Pow(to / from, t);
            Put(b, offset + i, filter.Band(Noise(), frequency, q) * volume * Attack(i, attack) * Decay(t), false);
        }
    }

    /// <summary>낮게 깔리는 음산한 울림. 0.25Hz 단위의 음만 써야 4초 반복에서 끊기지 않는다.</summary>
    private static void AddDrone(float[] b, float frequency, float volume, int waves)
    {
        double offset = Range(0f, 1f);
        for (int i = 0; i < b.Length; i++)
        {
            double t = (double)i / Rate;
            double turn = (double)i / b.Length;
            double phase = Math.Tau * (frequency * t + offset) + 0.8 * Math.Sin(Math.Tau * waves * turn); // 음이 살짝 휘청인다
            double swell = 0.65 + 0.35 * Math.Sin(Math.Tau * (waves * turn + offset));
            double s = 0;
            for (int h = 1; h <= 6; h++) s += Math.Sin(phase * h) / h * (h <= 2 ? 1 : swell); // 커질수록 거칠어진다
            b[i] += (float)(s * swell * volume);
        }
    }

    /// <summary>천천히 커졌다 작아지며 미끄러지는 소리. 필터를 두 번 거쳐 쉭쉭거리는 고음을 없앤다.</summary>
    private static void AddSlither(float[] b, float start, float length, float from, float to, float q, float volume)
    {
        var first = new Filter();
        var second = new Filter();
        int offset = (int)(start * Rate);
        int count = (int)(length * Rate);
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / count;
            float frequency = from * (float)Math.Pow(to / from, t);
            float swell = (float)Math.Pow(Math.Sin(Math.PI * t), 2);
            Put(b, offset + i, second.Band(first.Band(Noise(), frequency, q), frequency, q) * volume * swell, true);
        }
    }

    /// <summary>끝과 처음이 이어지는 바탕 잡음. 한 바퀴에 waves번 커졌다 작아진다.</summary>
    private static void AddLoopNoise(float[] b, float frequency, float q, float volume, int waves)
    {
        int fade = Rate / 4;
        var raw = new float[b.Length + fade];
        var filter = new Filter();
        for (int i = 0; i < Rate; i++) filter.Band(Noise(), frequency, q);
        for (int i = 0; i < raw.Length; i++) raw[i] = filter.Band(Noise(), frequency, q);
        for (int i = 0; i < b.Length; i++)
        {
            float s = raw[i];
            if (i < fade) // 끝 뒤에 남은 부분을 처음에 겹쳐 이음매를 없앤다.
            {
                double mix = (double)i / fade * Math.PI / 2;
                s = (float)(raw[i] * Math.Sin(mix) + raw[b.Length + i] * Math.Cos(mix));
            }
            b[i] += s * volume * (0.7f + 0.3f * (float)Math.Sin(Math.Tau * waves * i / b.Length));
        }
    }

    private class Filter
    {
        private float low, band;

        public float Band(float input, float frequency, float q)
        {
            float g = (float)Math.Tan(Math.PI * Math.Min(frequency, Rate * 0.45f) / Rate);
            float k = 1f / q;
            float v1 = (band + g * (input - low)) / (1f + g * (g + k));
            float v2 = low + g * v1;
            band = 2f * v1 - band;
            low = 2f * v2 - low;
            return v1 * k;
        }
    }

    private static float[] New(float seconds) => new float[(int)(seconds * Rate)];
    private static float Range(float min, float max) => min + (max - min) * (float)random.NextDouble();
    private static float Noise() => (float)random.NextDouble() * 2f - 1f;
    private static float Attack(int i, float seconds) => Math.Min(1f, i / (seconds * Rate));
    private static float Decay(float t) => (1f - t) * (1f - t);

    private static void Put(float[] b, int i, float value, bool loop)
    {
        if (loop) b[i % b.Length] += value;
        else if (i < b.Length) b[i] += value;
    }

    // ---------- 저장 ----------

    private static void Make(string name, int seed, Func<float[]> create, float peak)
    {
        random = new Random(seed);
        float[] b = create();
        float mean = 0f;
        if (name.EndsWith("Loop")) foreach (float s in b) mean += s / b.Length; // 짧은 소리에서 빼면 조용한 끝부분에 치우침이 남는다.
        float max = 0f;
        for (int i = 0; i < b.Length; i++) max = Math.Max(max, Math.Abs(b[i] -= mean));

        // 살짝 눌러서 작은 스피커에서도 알차게 들리게 한다.
        bool loop = name.EndsWith("Loop");
        int tail = Rate / 100;
        for (int i = 0; i < b.Length; i++)
        {
            float s = (float)(Math.Tanh(b[i] / max * 1.8) / Math.Tanh(1.8)) * peak;
            if (!loop) s *= Math.Min(1f, (float)(b.Length - 1 - i) / tail);
            b[i] = s;
        }

        using var w = new BinaryWriter(File.Create(Path.Combine(folder, name + ".wav")));
        w.Write("RIFF"u8); w.Write(36 + b.Length * 2); w.Write("WAVEfmt "u8);
        w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(b.Length * 2);
        foreach (float s in b) w.Write((short)(s * 32767f));

        float rms = 0f;
        foreach (float s in b) rms += s * s / b.Length;
        float step = 0f; // 이음매(seam)가 이 값보다 크면 반복될 때 튀는 소리가 난다.
        for (int i = 1; i < b.Length; i++) step = Math.Max(step, Math.Abs(b[i] - b[i - 1]));
        Console.WriteLine($"{name,-16} {(float)b.Length / Rate:0.00}s rms {Math.Sqrt(rms):0.000} seam {Math.Abs(b[0] - b[^1]):0.000} step {step:0.000}");
    }
}
