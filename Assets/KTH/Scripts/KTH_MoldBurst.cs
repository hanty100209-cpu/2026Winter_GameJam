using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// 곰팡이가 한 점에서 팡 터지는 효과. 근처 음식을 감염시키고 사방으로 균사를 뻗는다.
/// - 개화: 음식이 완전히 감염되면 확률로 그 음식에서 터진다.
/// - 포자: 줄기가 다 자라면 확률로 포자가 날아가, 음식이나 벽에 닿거나 멈춘 곳에서 터진다.
/// KTH_MyceliumNetwork가 자동으로 붙인다.
/// </summary>
[DisallowMultipleComponent]
public class KTH_MoldBurst : MonoBehaviour
{
    private class Spore
    {
        public Transform transform;
        public Vector2 direction;
        public float remaining;
        public KTH_Food startFood; // 출발한 음식에서는 터지지 않는다
    }

    private static readonly Color MoldColor = new Color(0.66f, 0.80f, 0.58f);
    private static readonly Color SporeColor = new Color(0.95f, 0.93f, 0.85f);

    private const int SortingOrder = 16;      // 균사(10)와 싹 파티클(15)보다 위
    private const float SporeSize = 0.14f;
    private const int SporeAimAttempts = 12;
    private const float SwellScale = 1.25f;   // 개화 직전에 부푸는 크기
    private const float SwellDuration = 0.2f;
    private const float SettleDuration = 0.5f;

    private readonly List<Spore> spores = new List<Spore>();
    private KTH_MyceliumNetwork network;
    private KTH_FoodManager foods;
    private ParticleSystem particles;
    private Material material;
    private Sprite sporeSprite;

    /// <summary>포자가 날아가기 시작했을 때 (위치).</summary>
    public event Action<Vector2> SporeLaunched;

    /// <summary>포자가 터졌을 때 (위치).</summary>
    public event Action<Vector2> SporeExploded;

    /// <summary>다 썩은 음식에서 곰팡이가 터졌을 때 (위치).</summary>
    public event Action<Vector2> Bloomed;

    private KTH_MyceliumSettings Settings => network.Settings;

    private void Awake()
    {
        network = GetComponent<KTH_MyceliumNetwork>();
        foods = KTH_FoodManager.Instance;
        material = new Material(Shader.Find("Sprites/Default"));
        Texture2D white = Texture2D.whiteTexture;
        sporeSprite = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height), Vector2.one * 0.5f, white.width);
        CreateParticles();

        network.StemFinished += TryLaunchSpore;
        network.BurstStarted += OnBurstStarted;
        if (foods != null) foods.FullyInfected += TryBloom;
    }

    private void OnDestroy()
    {
        network.StemFinished -= TryLaunchSpore;
        network.BurstStarted -= OnBurstStarted;
        if (foods != null) foods.FullyInfected -= TryBloom;
        Destroy(sporeSprite);
        Destroy(material);
    }

    private void Update()
    {
        for (int i = spores.Count - 1; i >= 0; i--)
        {
            Spore spore = spores[i];
            if (Fly(spore)) continue;

            Vector2 position = spore.transform.position;
            Destroy(spore.transform.gameObject);
            spores.RemoveAt(i);
            Explode(position, network.Stats.Get(KTH_MyceliumStat.SporePower, Settings.SporeRadius), Settings.SporeThreads);
            SporeExploded?.Invoke(position);
        }
    }

    /// <summary>근처 음식을 감염시키고 사방으로 균사를 터뜨린다. 벽 너머에는 닿지 않는다.</summary>
    public void Explode(Vector2 center, float radius, int threads)
    {
        if (foods != null)
        {
            // 감염 이벤트에서 음식이 꺼지면 목록이 줄어들 수 있으므로 뒤에서부터 센다.
            for (int i = foods.Foods.Count - 1; i >= 0; i--)
            {
                KTH_Food food = foods.Foods[i];
                Vector2 point = food.ClosestPoint(center);
                if (Vector2.Distance(point, center) > radius || network.IsBlocked(center, point, out _)) continue;
                network.InfectFood(food, point);
            }
        }
        network.Scatter(center, threads, radius);
        Puff(center, threads * 6, radius * 3f, 1.8f, MoldColor);
        Puff(center, threads * 2, radius * 2f, 1.4f, SporeColor);
    }

    // ---------- 개화 ----------

    private void TryBloom(KTH_Food food)
    {
        if (Random.value >= network.Stats.Get(KTH_MyceliumStat.BloomChance, 0f)) return;

        // 부풀었다가 터지면서 원래 크기로 돌아온다.
        Transform target = food.transform;
        Vector3 scale = target.localScale;
        float foodRadius = food.Radius; // 음식이 커도 밖으로 터져 나가도록 가장자리부터 잰다
        DOTween.Sequence()
            .Append(target.DOScale(scale * SwellScale, SwellDuration).SetEase(Ease.InBack))
            .AppendCallback(() =>
            {
                Explode(target.position, foodRadius + network.Stats.Get(KTH_MyceliumStat.BloomRange, Settings.BloomRadius), Settings.BloomThreads);
                Bloomed?.Invoke(target.position);
            })
            .Append(target.DOScale(scale, SettleDuration).SetEase(Ease.OutElastic))
            .SetLink(food.gameObject);
    }

    // ---------- 포자 ----------

    private void TryLaunchSpore(Vector2 position, Vector2 heading)
    {
        if (Random.value >= network.Stats.Get(KTH_MyceliumStat.SporeChance, 0f)) return;

        var sporeObject = new GameObject("KTH_Spore");
        sporeObject.transform.position = new Vector3(position.x, position.y, transform.position.z);
        sporeObject.transform.localScale = Vector3.one * SporeSize;
        var sporeRenderer = sporeObject.AddComponent<SpriteRenderer>();
        sporeRenderer.sprite = sporeSprite;
        sporeRenderer.color = SporeColor;
        sporeRenderer.sortingOrder = SortingOrder;

        spores.Add(new Spore
        {
            transform = sporeObject.transform,
            direction = PickSporeDirection(position, heading),
            remaining = Random.Range(Settings.SporeDistance.x, Settings.SporeDistance.y),
            startFood = FindFoodAt(position)
        });
        SporeLaunched?.Invoke(position);
    }

    /// <summary>앞쪽으로 날리되, 벽에 막혀 있으면 점점 넓은 각도에서 열린 방향을 찾는다.</summary>
    private Vector2 PickSporeDirection(Vector2 position, Vector2 heading)
    {
        for (int i = 1; i <= SporeAimAttempts; i++)
        {
            float spread = Mathf.Lerp(30f, 180f, (float)i / SporeAimAttempts);
            Vector2 direction = Quaternion.Euler(0f, 0f, Random.Range(-spread, spread)) * heading;
            if (!network.IsBlocked(position, position + direction * 0.6f, out _)) return direction;
        }
        return -heading;
    }

    /// <summary>한 프레임만큼 날아간다. 터질 때가 되면 false.</summary>
    private bool Fly(Spore spore)
    {
        Vector2 from = spore.transform.position;
        float step = Mathf.Min(Settings.SporeSpeed * Time.deltaTime, spore.remaining);
        bool blocked = network.IsBlocked(from, from + spore.direction * step, out Vector2 to);
        spore.transform.position = new Vector3(to.x, to.y, spore.transform.position.z);
        spore.remaining -= step;
        Puff(to, 1, 0.2f, 1f, SporeColor);

        KTH_Food food = FindFoodAt(to);
        return !blocked && spore.remaining > 0f && (food == null || food == spore.startFood);
    }

    private KTH_Food FindFoodAt(Vector2 position)
    {
        if (foods == null) return null;
        foreach (KTH_Food food in foods.Foods)
        {
            if (Vector2.Distance(food.ClosestPoint(position), position) < 0.01f) return food;
        }
        return null;
    }

    // ---------- 파티클 ----------

    private void OnBurstStarted(Vector2 position) => Puff(position, 14, 2f, 1f, SporeColor);

    private void Puff(Vector2 position, int count, float speed, float sizeScale, Color color)
    {
        for (int i = 0; i < count; i++)
        {
            particles.Emit(new ParticleSystem.EmitParams
            {
                position = new Vector3(position.x, position.y, transform.position.z),
                velocity = Random.insideUnitCircle * speed,
                startColor = color,
                startSize = Random.Range(0.06f, 0.13f) * sizeScale,
                startLifetime = Random.Range(0.3f, 0.6f)
            }, 1);
        }
    }

    private void CreateParticles()
    {
        var particleObject = new GameObject("KTH_MoldParticles");
        particleObject.transform.SetParent(transform, false);
        particles = particleObject.AddComponent<ParticleSystem>();
        particles.Stop();

        ParticleSystem.MainModule main = particles.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 1000;
        ParticleSystem.EmissionModule emission = particles.emission;
        emission.enabled = false; // 필요할 때 Emit으로만 내보낸다.
        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = false;
        ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        // 텍스처가 없으면 네모난 점으로 그려져서 도트와 어울린다.
        var particleRenderer = particleObject.GetComponent<ParticleSystemRenderer>();
        particleRenderer.sharedMaterial = material;
        particleRenderer.sortingOrder = SortingOrder;
    }
}
