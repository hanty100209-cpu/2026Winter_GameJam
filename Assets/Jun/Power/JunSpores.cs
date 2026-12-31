using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// 떠다니는 포자, 버섯, 그리고 한 점에서 터지는 폭발. 수치는 JunBalance에 있다. KTH_MyceliumNetwork가 자동으로 붙인다.
/// - 포자: 다 자란 줄기 끝에서 나와 떠다닌다. 줄기가 닿으면 터지며 수분을 준다.
/// - 버섯: 다 썩은 음식 위에서 자라 포자를 뿜는다.
/// - 음식 폭발: 다 썩은 음식이 터지며 둘레를 감염시킨다.
/// </summary>
[DisallowMultipleComponent]
public class JunSpores : MonoBehaviour
{
    private class Spore
    {
        public Transform body;
        public Vector2 position, velocity;
        public float born, phase, nextLook;
        public KTH_Food goal; // 유도 포자가 날아가는 음식
        public bool isPopped;
    }

    private class Mushroom
    {
        public Transform body;
        public Vector2 position;
        public float born, load;
    }

    private static readonly Color MoldColor = new Color(0.66f, 0.80f, 0.58f);
    private static readonly Color SporeColor = new Color(0.95f, 0.93f, 0.85f);

    private const int SortingOrder = 16;      // 균사(10)와 싹 파티클(15)보다 위
    private const float TouchGap = 0.12f;     // 포자의 크기보다 이만큼 멀어도 닿은 것으로 본다
    private const float YoungTime = 0.2f;     // 갓 나온 포자는 만든 줄기에 바로 닿지 않는다
    private const float MushroomReach = 0.7f;
    private const float SwellScale = 1.25f;   // 음식이 터지기 직전에 부푸는 크기
    private const float SwellDuration = 0.2f;
    private const float SettleDuration = 0.5f;

    // 버섯 그림. o = 갓, . = 점, | = 대
    private static readonly string[] MushroomShape =
    {
        "  oooo  ",
        " oo.ooo ",
        "ooooo.oo",
        "o.oooooo",
        "  ||||  ",
        "   ||   ",
        "   ||   "
    };

    private readonly List<Spore> spores = new List<Spore>();
    private readonly List<Mushroom> mushrooms = new List<Mushroom>();
    private KTH_MyceliumNetwork network;
    private KTH_FoodManager foods;
    private ParticleSystem particles;
    private Material material;
    private Sprite sporeSprite, mushroomSprite;
    private int waiting; // After로 미뤄 둔 일의 수

    /// <summary>포자가 나왔을 때 (위치).</summary>
    public event Action<Vector2> SporeLaunched;
    /// <summary>포자나 버섯이 터졌을 때 (위치).</summary>
    public event Action<Vector2> SporeExploded;
    /// <summary>다 썩은 음식이 터졌을 때 (위치).</summary>
    public event Action<Vector2> Bloomed;

    private static JunBalance.SporeRules Rules => JunBalance.Current.spore;
    private static JunBalance.MushroomRules Shroom => JunBalance.Current.mushroom;
    private KTH_MyceliumStats Stats => network.Stats;

    /// <summary>곧 터질 것이 남아 있는지.</summary>
    public bool IsBusy => waiting > 0;

    private void Awake()
    {
        network = GetComponent<KTH_MyceliumNetwork>();
        foods = KTH_FoodManager.Instance;
        material = new Material(Shader.Find("Sprites/Default"));
        sporeSprite = CreateSporeSprite();
        mushroomSprite = CreateMushroomSprite();
        CreateParticles();

        network.StemFinished += Shed;
        network.BurstStarted += OnBurstStarted;
        if (foods != null) foods.FullyInfected += OnRotten;
    }

    private void OnDestroy()
    {
        network.StemFinished -= Shed;
        network.BurstStarted -= OnBurstStarted;
        if (foods != null) foods.FullyInfected -= OnRotten;
        foreach (Sprite sprite in new[] { sporeSprite, mushroomSprite })
        {
            Destroy(sprite.texture);
            Destroy(sprite);
        }
        Destroy(material);
    }

    /// <summary>포자와 버섯을 모두 치우고, 미뤄 둔 폭발도 취소한다.</summary>
    public void Clear()
    {
        StopAllCoroutines();
        waiting = 0;
        foreach (Spore spore in spores)
        {
            if (!spore.isPopped) Destroy(spore.body.gameObject);
        }
        foreach (Mushroom mushroom in mushrooms) Destroy(mushroom.body.gameObject);
        spores.Clear();
        mushrooms.Clear();
    }

    /// <summary>delay초 뒤에 action을 한다. 그 전에 하루가 끝나면 하지 않는다.</summary>
    public void After(float delay, Action action)
    {
        waiting++;
        StartCoroutine(Run());

        IEnumerator Run()
        {
            yield return new WaitForSeconds(delay);
            waiting--;
            if (network.Day.IsRunning) action();
        }
    }

    private void Update()
    {
        if (!network.Day.IsRunning) return;
        MoveSpores(Mathf.Min(Time.deltaTime, 0.1f));
        GrowMushrooms();
    }

    // ---------- 포자 ----------

    private void Shed(Vector2 position, Vector2 heading)
    {
        if (network.Day.IsEnding || Random.value >= Stats.Get(KTH_MyceliumStat.SporeChance, 0f)) return;
        Vector2 direction = Quaternion.Euler(0f, 0f, Random.Range(-69f, 69f)) * heading;
        AddSpore(position, direction);
        SporeLaunched?.Invoke(position);
    }

    private void AddSpore(Vector2 position, Vector2 direction)
    {
        if (spores.Count >= Rules.most) return;
        spores.Add(new Spore
        {
            body = CreateBody("JunSpore", sporeSprite, position),
            position = position,
            velocity = direction * Random.Range(1.5f, 3f),
            born = Time.time,
            phase = Random.Range(0f, 9f)
        });
    }

    /// <summary>한 점에서 사방으로 포자를 내보낸다. 벽 속에서는 나오지 않는다.</summary>
    private void Release(Vector2 center, int count, float spread)
    {
        float turn = Random.Range(0f, 360f);
        for (int i = 0; i < count; i++)
        {
            Vector2 direction = Quaternion.Euler(0f, 0f, turn + i * 360f / count) * Vector2.right;
            network.IsBlocked(center, center + direction * spread, out Vector2 position);
            AddSpore(position, direction);
        }
    }

    private void MoveSpores(float deltaTime)
    {
        bool isHoming = Stats.Has(KTH_MyceliumStat.SporeHoming);
        for (int i = 0; i < spores.Count; i++)
        {
            Spore spore = spores[i];
            if (spore.isPopped) continue;
            if (isHoming && Time.time - spore.born > Rules.homeWait && FlyHome(spore, deltaTime)) continue;

            var drift = new Vector2(Mathf.Cos(Time.time * 0.7f + spore.phase * 5f), Mathf.Sin(Time.time * 0.9f + spore.phase * 3f)) * Rules.drift;
            spore.velocity = Vector2.Lerp(spore.velocity, drift, deltaTime * 1.6f);
            float speed = spore.velocity.magnitude;
            if (speed > 0.0001f && network.TryHitWall(spore.position, spore.velocity / speed, speed * deltaTime + 0.1f, out Vector2 normal))
                spore.velocity = Vector2.Reflect(spore.velocity, normal);
            else spore.position += spore.velocity * deltaTime;
            spore.body.position = ToWorld(spore.position);
            spore.body.localScale = Vector3.one * (Rules.radius * 2f * Mathf.Clamp01((Time.time - spore.born) * 5f));
        }
        spores.RemoveAll(spore => spore.isPopped);
    }

    /// <summary>유도 포자: 가까운 음식으로 날아가 닿으면 폭발한다. 터졌으면 true.</summary>
    private bool FlyHome(Spore spore, float deltaTime)
    {
        if (Time.time >= spore.nextLook)
        {
            spore.nextLook = Time.time + 0.4f;
            spore.goal = FindFreshFood(spore.position);
        }
        if (spore.goal == null || spore.goal.IsFullyInfected) return false;

        Vector2 point = spore.goal.ClosestPoint(spore.position);
        Vector2 toFood = point - spore.position;
        if (toFood.magnitude < 0.25f)
        {
            network.BlastFood(spore.goal, point);
            Pop(spore, true);
            return true;
        }
        spore.velocity = Vector2.Lerp(spore.velocity, toFood.normalized * Rules.homeSpeed, deltaTime * 5f);
        return false;
    }

    private KTH_Food FindFreshFood(Vector2 position)
    {
        KTH_Food best = null;
        float nearest = Rules.homeRange;
        foreach (KTH_Food food in foods.Foods)
        {
            if (food.IsFullyInfected || food.Shell > 0f) continue;
            Vector2 point = food.ClosestPoint(position);
            float distance = Vector2.Distance(point, position);
            if (distance >= nearest || network.IsBlocked(position, point, out _)) continue;
            nearest = distance;
            best = food;
        }
        return best;
    }

    /// <summary>range 안에서 가장 가까운 포자. 자동 성장이 향할 곳을 찾을 때 쓴다.</summary>
    public bool TryFindNear(Vector2 position, float range, out Vector2 found)
    {
        found = default;
        float best = range * range;
        bool any = false;
        foreach (Spore spore in spores)
        {
            float distance = (spore.position - position).sqrMagnitude;
            if (spore.isPopped || distance >= best || network.IsBlocked(position, spore.position, out _)) continue;
            best = distance;
            found = spore.position;
            any = true;
        }
        return any;
    }

    /// <summary>자라는 끝이 포자에 닿았는지 본다. 포자가 터지며 나온 줄기는 '포자 폭발+'가 있어야 다른 포자를 터뜨린다.</summary>
    public void Touch(Vector2 position, bool isChained)
    {
        if (spores.Count == 0 || (isChained && !Stats.Has(KTH_MyceliumStat.SporeChain))) return;
        PopNear(position, Rules.radius + TouchGap, isChained);
    }

    /// <summary>뿌리 끝에 닿은 포자를 터뜨린다.</summary>
    public void TouchByRoot(Vector2 position, float reach) => PopNear(position, Rules.radius + reach, false);

    private void PopNear(Vector2 position, float reach, bool isChained)
    {
        for (int i = 0; i < spores.Count; i++) // 터지는 동안 새 포자가 늘어날 수 있다
        {
            Spore spore = spores[i];
            if (spore.isPopped || Time.time - spore.born <= YoungTime) continue;
            if ((spore.position - position).sqrMagnitude < reach * reach) Pop(spore, isChained);
        }
    }

    /// <summary>포자가 터진다. isChained면 직접 이은 것이 아니라 저절로 터진 것이라 수분을 조금만 준다.</summary>
    private void Pop(Spore spore, bool isChained)
    {
        if (spore.isPopped) return;
        spore.isPopped = true; // 목록에서는 MoveSpores가 뺀다
        Destroy(spore.body.gameObject);
        Vector2 position = spore.position;
        network.Chain.Bump(position);
        network.Day.GiveMoisture(Stats.Get(KTH_MyceliumStat.SporeWater, isChained ? Rules.chainWater : Rules.water));

        bool isBursting = Stats.Has(KTH_MyceliumStat.SporeBurst) && Rules.ways.Length > 0;
        int ways = isBursting ? Rules.ways[Mathf.Clamp(Stats.GetInt(KTH_MyceliumStat.SporeWays, 0), 0, Rules.ways.Length - 1)] : 0;
        network.Scatter(position, ways, Stats.Get(KTH_MyceliumStat.SporeLength, Rules.length), new Vector2(0.75f, 1.15f), Rules.speed, true);
        if (isBursting && Stats.Has(KTH_MyceliumStat.SporeChain)) PopAround(position, Rules.chainRadius);
        if (Stats.Has(KTH_MyceliumStat.ChainBlast)) BlastMushroomsNear(position);
        Puff(position, 6 + ways * 2, 1.6f + ways * 0.2f, 1.2f, SporeColor);
        SporeExploded?.Invoke(position);
    }

    /// <summary>range 안의 포자를 잠깐 뒤에 터뜨린다. 벽 너머에는 닿지 않는다.</summary>
    private void PopAround(Vector2 position, float range)
    {
        foreach (Spore other in spores)
        {
            if (other.isPopped || Vector2.Distance(other.position, position) >= range) continue;
            if (network.IsBlocked(position, other.position, out _)) continue;
            After(0.1f, () => Pop(other, true));
        }
    }

    /// <summary>연쇄 폭발: 터진 포자 둘레의 다 자란 버섯도 터진다.</summary>
    private void BlastMushroomsNear(Vector2 position)
    {
        foreach (Mushroom mushroom in mushrooms)
        {
            if (!IsRipe(mushroom) || Vector2.Distance(mushroom.position, position) >= Rules.toMushroom) continue;
            if (network.IsBlocked(position, mushroom.position, out _)) continue;
            After(0.1f, () => Blast(mushroom));
        }
    }

    // ---------- 버섯 ----------

    private void TryGrowMushroom(KTH_Food food)
    {
        if (mushrooms.Count >= Shroom.most || Random.value >= Stats.Get(KTH_MyceliumStat.MushroomChance, 0f)) return;
        var position = new Vector2(food.Bounds.center.x, food.Bounds.max.y + 0.3f);
        Transform body = CreateBody("JunMushroom", mushroomSprite, position);
        body.localScale = Vector3.zero;
        body.DOScale(1f, 1f).SetEase(Ease.OutBack).SetLink(body.gameObject);
        mushrooms.Add(new Mushroom { body = body, position = position, born = Time.time });
    }

    private void GrowMushrooms()
    {
        if (network.Day.IsEnding || mushrooms.Count == 0) return;
        float load = Stats.Get(KTH_MyceliumStat.MushroomSpores, 1f) / Shroom.every * Time.deltaTime;
        foreach (Mushroom mushroom in mushrooms)
        {
            if (Time.time - mushroom.born < 1f) continue;
            mushroom.load += load;
            if (mushroom.load < 1f) continue;
            mushroom.load -= 1f;
            Release(mushroom.position, 1, 0.3f);
            SporeLaunched?.Invoke(mushroom.position);
        }
    }

    /// <summary>버섯 폭발: 줄기가 닿은 버섯이 크게 터진다.</summary>
    public void TouchMushrooms(Vector2 position)
    {
        if (mushrooms.Count == 0 || !Stats.Has(KTH_MyceliumStat.MushroomBlast)) return;
        Mushroom touched = mushrooms.Find(mushroom => IsRipe(mushroom)
            && Vector2.Distance(mushroom.position, position) < MushroomReach);
        if (touched != null) Blast(touched);
    }

    private static bool IsRipe(Mushroom mushroom) => Time.time - mushroom.born > Shroom.ripe;

    /// <summary>버섯이 터진다. '연쇄 폭발'이 있으면 둘레의 포자도 터진다.</summary>
    private void Blast(Mushroom mushroom)
    {
        if (!mushrooms.Remove(mushroom)) return; // 여러 포자가 함께 건드려도 한 번만 터진다
        network.Chain.Bump(mushroom.position);
        After(0.05f, () =>
        {
            Explode(mushroom.position, Shroom.blast, Shroom.threads);
            // 새로 나오는 포자까지 바로 터지지 않도록 먼저 고른다.
            if (Stats.Has(KTH_MyceliumStat.ChainBlast)) PopAround(mushroom.position, Shroom.toSpore);
            Release(mushroom.position, Shroom.spores, 0.4f);
            SporeExploded?.Invoke(mushroom.position);
        });
        Destroy(mushroom.body.gameObject);
    }

    // ---------- 음식 폭발 ----------

    private void OnRotten(KTH_Food food)
    {
        TryGrowMushroom(food);
        if (Random.value >= Stats.Get(KTH_MyceliumStat.BloomChance, 0f)) return;

        // 부풀었다가 터지면서 원래 크기로 돌아온다.
        Transform target = food.transform;
        Vector3 scale = target.localScale;
        Vector2 center = food.Bounds.center;
        float radius = food.Radius + Stats.Get(KTH_MyceliumStat.BloomRange, JunBalance.Current.infect.bloomRadius); // 음식이 커도 밖으로 터져 나가도록 가장자리부터 잰다
        DOTween.Sequence()
            .Append(target.DOScale(scale * SwellScale, SwellDuration).SetEase(Ease.InBack))
            .Append(target.DOScale(scale, SettleDuration).SetEase(Ease.OutElastic))
            .SetLink(food.gameObject);
        After(SwellDuration, () =>
        {
            Explode(center, radius, JunBalance.Current.infect.bloomThreads);
            Bloomed?.Invoke(center);
        });
    }

    /// <summary>뿌리+: 뿌리를 내린 자리에서 충격파가 퍼진다.</summary>
    public void Blast(Vector2 center, float radius, int threads) => Explode(center, radius, threads);

    /// <summary>포자 바람: 둘레에 포자를 count개 흩뿌린다.</summary>
    public void Sprinkle(Vector2 center, int count, float spread)
    {
        for (int i = 0; i < count; i++) Release(center + Random.insideUnitCircle * spread, 1, 0.1f);
    }

    /// <summary>둘레의 음식을 감염시키고 사방으로 균사를 터뜨린다. 벽 너머에는 닿지 않고, 단단한 껍질은 깎기만 한다.</summary>
    private void Explode(Vector2 center, float radius, int threads)
    {
        for (int i = foods.Foods.Count - 1; i >= 0; i--)
        {
            KTH_Food food = foods.Foods[i];
            if (food.IsFullyInfected) continue;
            Vector2 point = food.ClosestPoint(center);
            if (Vector2.Distance(point, center) > radius || network.IsBlocked(center, point, out _)) continue;
            if (food.Crack(JunBalance.Current.infect.blastShell)) network.BlastFood(food, point);
        }
        network.Scatter(center, threads, radius, new Vector2(0.65f, 1f), JunBalance.Current.mold.burstSpeedScale, false);
        Puff(center, threads * 6, radius * 3f, 1.8f, MoldColor);
        Puff(center, threads * 2, radius * 2f, 1.4f, SporeColor);
    }

    // ---------- 모습 ----------

    private Vector3 ToWorld(Vector2 position) => new Vector3(position.x, position.y, transform.position.z);

    private Transform CreateBody(string bodyName, Sprite sprite, Vector2 position)
    {
        var body = new GameObject(bodyName);
        body.transform.position = ToWorld(position);
        var bodyRenderer = body.AddComponent<SpriteRenderer>();
        bodyRenderer.sharedMaterial = material;
        bodyRenderer.sprite = sprite;
        bodyRenderer.sortingOrder = SortingOrder;
        return body.transform;
    }

    // 지름이 1유닛인 도트 동그라미. 가운데가 밝고 테두리가 어둡다.
    private static Sprite CreateSporeSprite()
    {
        const int Size = 9;
        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), Vector2.one * (Size - 1) * 0.5f) / (Size * 0.5f);
                texture.SetPixel(x, y, distance > 1f ? Color.clear : distance > 0.72f ? MoldColor : SporeColor);
            }
        }
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, Size, Size), Vector2.one * 0.5f, Size);
    }

    private static Sprite CreateMushroomSprite()
    {
        int width = MushroomShape[0].Length, height = MushroomShape.Length;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                char dot = MushroomShape[height - 1 - y][x];
                texture.SetPixel(x, y, dot == 'o' ? new Color(0.71f, 0.44f, 0.35f) : dot == '.' || dot == '|' ? SporeColor : Color.clear);
            }
        }
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.35f), 7f);
    }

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
        var particleObject = new GameObject("JunSporeParticles");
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
