using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 노드를 찍는 순간 터지는 포자. 빛이 번쩍이고 고리가 퍼지며, 크고 작은 포자가 흩어졌다가 천천히 가라앉는다.
/// 여러 번 겹쳐 터뜨릴 수 있고, 게임이 멈춰 있어도 움직인다.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class JunSporeBurst : MaskableGraphic
{
    private struct Spore
    {
        public Vector2 position;
        public Vector2 velocity;
        public float age, life, phase;
        public int size;
        public bool glows;
        public Color color;
    }

    private struct Wave
    {
        public Vector2 center;
        public float from, to, age, life, strength;
        public Color color;
    }

    private const float Drag = 5.5f;
    private const float Sink = 26f; // 힘이 빠진 포자가 가라앉는 빠르기
    private readonly List<Spore> spores = new List<Spore>();
    private readonly List<Wave> waves = new List<Wave>();
    private float dot = 4f;

    /// <summary>center의 반지름 radius인 노드에서 터뜨린다. reach는 포자가 날아가는 거리, strength는 빛의 세기(0~1).</summary>
    public void Burst(Vector2 center, float radius, float reach, int count, float strength, Color[] colors, float dotSize)
    {
        dot = dotSize;
        waves.Add(new Wave
        {
            center = center, from = radius * 0.8f, to = radius + reach * 0.85f, life = Mathf.Lerp(0.35f, 0.65f, strength), strength = strength, color = colors[0]
        });
        for (int i = 0; i < count; i++)
        {
            float angle = (i + Random.value) * Mathf.PI * 2f / count;
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            bool lingers = Random.value < 0.4f; // 몇몇은 남아서 천천히 떠다닌다
            float far = Random.value;
            float pick = Random.value;
            spores.Add(new Spore
            {
                position = center + direction * (radius * Random.Range(0.4f, 1f)),
                velocity = direction * (reach * Drag * Mathf.Lerp(0.15f, 1f, far * far)),
                life = lingers ? Random.Range(1.2f, 2.6f) : Random.Range(0.4f, 0.9f),
                phase = Random.value * 6.28f,
                size = pick < 0.08f ? 5 : pick < 0.25f ? 4 : pick < 0.5f ? 3 : pick < 0.78f ? 2 : 1,
                glows = pick < 0.4f,
                color = colors[Random.Range(0, colors.Length)]
            });
        }
        SetVerticesDirty();
    }

    public void Clear()
    {
        spores.Clear();
        waves.Clear();
        SetVerticesDirty();
    }

    protected override void OnDisable()
    {
        Clear();
        base.OnDisable();
    }

    private void Update()
    {
        if (spores.Count == 0 && waves.Count == 0) return;
        float delta = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        for (int i = waves.Count - 1; i >= 0; i--)
        {
            Wave wave = waves[i];
            wave.age += delta;
            if (wave.age >= wave.life) waves.RemoveAt(i);
            else waves[i] = wave;
        }
        for (int i = spores.Count - 1; i >= 0; i--)
        {
            Spore spore = spores[i];
            spore.age += delta;
            if (spore.age >= spore.life)
            {
                spores.RemoveAt(i);
                continue;
            }
            spore.velocity *= Mathf.Exp(-Drag * delta);
            float calm = Mathf.Clamp01(spore.age * 1.5f);
            var drift = new Vector2(Mathf.Sin(spore.age * 3f + spore.phase) * 30f, -Sink);
            spore.position += (spore.velocity + drift * calm) * delta;
            spores[i] = spore;
        }
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper helper)
    {
        helper.Clear();
        foreach (Wave wave in waves) AddWave(helper, wave);
        foreach (Spore spore in spores)
        {
            float left = 1f - spore.age / spore.life;
            int size = Mathf.Max(1, Mathf.CeilToInt(spore.size * Mathf.Min(1f, left * 2f))); // 사라질 때 작아진다
            Color color = Color.Lerp(spore.color, Color.white, Mathf.Clamp01(1f - spore.age * 7f)); // 터진 직후엔 하얗게 탄다
            float fade = Mathf.Min(1f, left * 3f);
            if (spore.glows) JunDots.Light(helper, spore.position, spore.size * dot * 2.8f, JunDots.Fade(spore.color, fade * 0.45f));
            JunDots.Spore(helper, spore.position, size, dot, JunDots.Fade(color, fade));
        }
    }

    private void AddWave(VertexHelper helper, Wave wave)
    {
        float t = wave.age / wave.life;
        float left = 1f - t;
        float radius = Mathf.Lerp(wave.from, wave.to, 1f - left * left * left);
        Color pale = Color.Lerp(wave.color, Color.white, 0.6f * left);

        JunDots.Light(helper, wave.center, wave.from * (2.2f + t * 2f) * Mathf.Lerp(0.8f, 1.5f, wave.strength), JunDots.Fade(pale, left * left * left * wave.strength));
        JunDots.Rim(helper, wave.center, radius, wave.from * 0.5f, JunDots.Fade(wave.color, left * left * 0.6f * wave.strength));

        // 도트를 이어 붙인 고리. 퍼질수록 가늘어지고 끊어진다.
        int steps = Mathf.CeilToInt(radius * Mathf.PI * 2f / dot);
        int thick = Mathf.CeilToInt(left * left * 3f * wave.strength);
        for (int i = 0; i < steps; i++)
        {
            if (Mathf.PerlinNoise(i * 0.13f, wave.from) < t * 0.75f) continue;
            float angle = i * Mathf.PI * 2f / steps;
            Vector2 place = wave.center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            Vector2 min = JunDots.Snap(place - Vector2.one * (thick * dot * 0.5f), dot);
            JunDots.Box(helper, min, min + Vector2.one * (thick * dot), JunDots.Fade(pale, Mathf.Min(1f, left * 2f)));
        }
    }
}
