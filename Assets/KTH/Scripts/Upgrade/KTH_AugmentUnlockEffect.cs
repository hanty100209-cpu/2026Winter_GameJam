using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Random = UnityEngine.Random;

/// <summary>
/// 노드 해금 연출. 게임이 멈춰 있어도 움직인다.
/// 1. 잠식: 곰팡이가 열린 노드에서 선을 타고 기어와, 닿은 자리부터 노드를 뒤덮는다. 막 뻗은 균사는 희고 점점 검초록으로 익는다.
///    화면이 다가가고 노드는 숨 쉬듯 들썩인다. 강화할 때는 노드 둘레에서 바로 돋아난다.
/// 2. 터짐: 움츠렸다가 껍질이 고운 포자로 흩어지고, 둘레의 노드들이 밀려났다가 돌아온다.
/// 3. 성장: 열린 노드에서 다음 노드로 선이 자라난다. 화면은 잠시 머물다 천천히 원래 위치로 돌아온다.
/// 도중에 아무 키나 누르면 빨리 감는다.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class KTH_AugmentUnlockEffect : MaskableGraphic
{
    /// <summary>연출이 진행될 때 불리는 함수들.</summary>
    public struct Callbacks
    {
        public Action burst;               // 터지는 순간. 여기서 노드가 열린다
        public Action<float> spread;       // 다음 노드로 선이 자란 정도 (0~1)
        public Action arrive;              // 다 자랐을 때
        public Action<float, float> focus; // 노드로 다가가는 화면 (배율, 다가간 정도). 정도가 0이면 원래 위치
        public Action<float> recoil;       // 둘레의 노드들이 밀려난 거리. 0이면 제자리
    }

    /// <summary>균사가 지나가는 도트 한 칸.</summary>
    private struct Thread
    {
        public Vector2Int cell;
        public float distance; // 노드까지 균사를 따라 남은 거리 (0 = 노드, 1 = 출발한 곳)
        public float noise;
        public Color32 color;
    }

    /// <summary>노드 위에 피는 곰팡이 한 칸.</summary>
    private struct Cover
    {
        public Vector2 offset; // 노드 가운데에서 떨어진 거리
        public float time;     // 모이는 동안 언제 피는지 (0~1)
        public float noise;
        public Color32 color;
    }

    /// <summary>터질 때 흩어지는 포자.</summary>
    private struct Spore
    {
        public Vector2 position;
        public Vector2 velocity;
        public float life;
        public Color32 color;
    }

    [Header("시간 (초)")]
    [Tooltip("노드를 처음 열 때 곰팡이가 뒤덮는 시간")]
    [SerializeField, Range(0.1f, 4f)] private float gatherDuration = 1.5f;
    [Tooltip("이미 연 노드를 강화할 때 곰팡이가 뒤덮는 시간")]
    [SerializeField, Range(0.1f, 4f)] private float upgradeGatherDuration = 0.5f;
    [Tooltip("터진 뒤 다음 노드들이 자라나는 시간")]
    [SerializeField, Range(0.05f, 3f)] private float spreadDuration = 1f;
    [Tooltip("강화할 때 색이 번지는 시간")]
    [SerializeField, Range(0.05f, 3f)] private float upgradeSpreadDuration = 0.4f;
    [Tooltip("아무 키나 눌렀을 때 몇 배로 빨리 감을지")]
    [SerializeField, Range(1f, 30f)] private float skipSpeed = 8f;

    [Header("줌")]
    [Tooltip("모이는 동안 몇 배까지 다가갈지. 1이면 다가가지 않는다")]
    [SerializeField, Range(1f, 3f)] private float zoom = 1.4f;
    [Tooltip("강화할 때 몇 배까지 다가갈지")]
    [SerializeField, Range(1f, 3f)] private float upgradeZoom = 1.2f;
    [Tooltip("터진 뒤 날아가는 것을 보여 주려고 다가간 채로 머무는 시간(초)")]
    [SerializeField, Range(0f, 3f)] private float holdDuration = 0.8f;
    [Tooltip("강화할 때 머무는 시간(초)")]
    [SerializeField, Range(0f, 3f)] private float upgradeHoldDuration = 0.3f;
    [Tooltip("원래 위치로 돌아오는 시간(초)")]
    [SerializeField, Range(0.05f, 3f)] private float returnDuration = 1.2f;
    [Tooltip("강화할 때 돌아오는 시간(초). 조금만 다가가므로 짧아도 급해 보이지 않는다")]
    [SerializeField, Range(0.05f, 3f)] private float upgradeReturnDuration = 0.7f;

    [Header("숨쉬기")]
    [Tooltip("숨 한 번에 걸리는 대략적인 시간(초). 짧을수록 가쁘다")]
    [SerializeField, Range(0.15f, 1.5f)] private float breathDuration = 0.42f;
    [Tooltip("숨 쉴 때 노드가 부풀고 오므라드는 정도")]
    [SerializeField, Range(0f, 0.6f)] private float breathAmount = 0.12f;

    [Header("터지는 힘")]
    [Tooltip("터질 때 노드가 부푸는 정도")]
    [SerializeField, Range(0f, 2f)] private float burstSwell = 0.55f;
    [Tooltip("터질 때 둘레의 노드들이 밀려나는 거리")]
    [SerializeField, Range(0f, 200f)] private float burstRecoil = 70f;
    [Tooltip("터질 때 화면이 순간적으로 더 다가가는 정도")]
    [SerializeField, Range(0f, 1f)] private float burstKick = 0.14f;
    [Tooltip("강화할 때는 터지는 힘을 이만큼으로 줄인다")]
    [SerializeField, Range(0f, 1f)] private float upgradePower = 0.6f;

    [Header("화면 흔들림")]
    [Tooltip("Cinemachine 카메라와 같이 흔들 UI")]
    [SerializeField] private RectTransform[] shakeTargets;
    [Tooltip("모이는 동안 가장 세게 흔들릴 때의 크기")]
    [SerializeField, Min(0f)] private float gatherShake = 20f;
    [Tooltip("터질 때의 크기")]
    [SerializeField, Min(0f)] private float burstShake = 55f;

    [Header("곰팡이")]
    [Tooltip("선을 타고 오는 곰팡이의 굵기 (도트)")]
    [SerializeField, Range(1, 8)] private int crawlWidth = 4;
    [Tooltip("기어오는 곰팡이에서 옆으로 뻗는 잔가지의 양")]
    [SerializeField, Range(0f, 1f)] private float twigChance = 0.4f;
    [Tooltip("강화할 때 노드 둘레에서 돋는 균사 수")]
    [SerializeField, Range(0, 40)] private int upgradeThreads = 12;
    [Tooltip("흩어지는 포자의 양. 1이면 덮고 있던 곰팡이가 전부 포자가 된다")]
    [SerializeField, Range(0f, 1f)] private float sporeAmount = 0.7f;
    [Tooltip("포자가 날아가는 거리")]
    [SerializeField, Min(10f)] private float sporeReach = 260f;
    [Tooltip("균사 색. 노드를 덮는 곰팡이는 첫 번째 색이 바탕, 두 번째가 반점 가운데, 마지막이 검은 포자다")]
    [SerializeField] private Color[] moldColors =
    {
        new Color(0.16f, 0.29f, 0.16f), new Color(0.10f, 0.19f, 0.12f), new Color(0.24f, 0.38f, 0.19f), new Color(0.05f, 0.10f, 0.07f)
    };
    [Tooltip("막 뻗은 균사와 막 핀 곰팡이의 색")]
    [SerializeField] private Color youngColor = new Color(0.72f, 0.75f, 0.67f);
    [Tooltip("흰 균사가 짙어지는 중간의 보송보송한 색")]
    [SerializeField] private Color fuzzColor = new Color(0.45f, 0.53f, 0.38f);

    private const float CrawlEnd = 0.45f;          // 곰팡이가 노드에 닿는 때 (모이는 시간 대비)
    private const float SwallowStart = 0.7f;       // 뻗어 있던 균사가 노드로 빨려들기 시작하는 때
    private const float CoverYoungTime = 0.09f;    // 막 핀 곰팡이가 희게 남는 시간 (모이는 시간 대비)
    private const float CoverFuzzTime = 0.16f;     // 그 뒤 보송보송한 색을 거쳐 완전히 익을 때까지
    private const float YoungAge = 0.13f;          // 균사가 희게 남는 시간과 다 익는 시간 (모이는 시간 대비)
    private const float RipeAge = 0.25f;
    private const float CoverSpill = 1.2f;         // 곰팡이가 노드 밖으로 삐져나오는 정도
    private const float MaxCrawl = 1100f;          // 멀리서 올 때도 노드 가까이 이만큼만 그린다
    private const float SqueezeDuration = 0.16f;   // 터지기 직전에 숨을 멈추고 움츠리는 시간
    private const float SqueezeScale = 0.76f;
    private const float PaleDuration = 0.04f;      // 터지는 순간 껍질이 창백해지는 시간
    private const float SpreadDelay = 0.18f;       // 터지고 나서 다음 노드가 자라기 시작할 때까지
    private const float SettleDuration = 0.8f;     // 밀려난 노드들이 제자리에 멈출 때까지
    private const float ShakeInterval = 0.03f;
    private const float BurstShakeDuration = 0.4f;
    private const float SporeDrag = 6f;

    private readonly List<Thread> threads = new List<Thread>();
    private readonly List<Cover> covers = new List<Cover>();
    private readonly List<Spore> spores = new List<Spore>();
    private readonly KTH_CameraShake cameraShake = new KTH_CameraShake();
    private Vector2[] shakeOrigins;
    private Callbacks callbacks;
    private Transform node;
    private Vector2 center;
    private float radius;
    private float pixelSize = 6f;
    private float gather;
    private float hold;
    private float spread;
    private float goBack;
    private float time;
    private float speed;
    private float shakeTimer;
    private float power = 1f; // 터지는 힘
    private float focusZoom = 1f;
    private float focusStart; // 앞선 연출이 돌아오던 중이었다면 그 자리에서 이어 다가간다
    private float focusAmount;
    private int breaths;      // 모이는 동안 쉬는 숨의 수
    private bool hasBurst;
    private bool hasArrived;

    public bool IsPlaying { get; private set; }
    /// <summary>아직 터지지 않아서 노드가 열리지 않은 상태.</summary>
    public bool IsGathering => IsPlaying && !hasBurst;

    /// <summary>
    /// target에서 연출을 시작한다. 앞선 연출이 남아 있으면 바로 끝낸다.
    /// route는 곰팡이가 기어올 길(먼 곳부터)이고, 비어 있으면 노드 둘레에서 돋는다. 강화할 때는 짧게 보여 준다.
    /// </summary>
    public void Play(RectTransform target, bool square, bool isUpgrade, List<Vector2> route, float dotSize, Callbacks newCallbacks)
    {
        float carried = IsPlaying && node == target ? Mathf.Max(0f, focusAmount) : 0f;
        FinishNow();
        bool hasRoute = route.Count > 0;
        node = target;
        center = target.anchoredPosition;
        radius = target.sizeDelta.x * 0.5f;
        pixelSize = dotSize;
        callbacks = newCallbacks;
        gather = isUpgrade ? upgradeGatherDuration : gatherDuration;
        hold = isUpgrade ? upgradeHoldDuration : holdDuration;
        spread = isUpgrade ? upgradeSpreadDuration : spreadDuration;
        goBack = isUpgrade ? upgradeReturnDuration : returnDuration;
        focusZoom = isUpgrade ? upgradeZoom : zoom;
        power = isUpgrade ? upgradePower : 1f;
        focusStart = carried;
        time = shakeTimer = 0f;
        speed = 1f;
        breaths = Mathf.Max(1, Mathf.RoundToInt(gather / breathDuration));
        hasBurst = hasArrived = false;
        IsPlaying = true;

        shakeOrigins = new Vector2[shakeTargets.Length];
        for (int i = 0; i < shakeTargets.Length; i++) shakeOrigins[i] = shakeTargets[i].anchoredPosition;
        threads.Clear();
        if (hasRoute) CreateCrawl(route);
        else CreateTufts();
        CreateCovers(square, hasRoute ? (route[^1] - center) / radius : (Vector2?)null);
        Focus(focusStart);
        SetVerticesDirty();
    }

    /// <summary>남은 과정을 건너뛰고 바로 끝낸다. 아직 안 열린 노드도 연다.</summary>
    public void FinishNow()
    {
        if (!IsPlaying) return;
        if (!hasBurst) Burst();
        if (!hasArrived) Arrive();
        Stop();
    }

    /// <summary>이미 터졌다면 다음 노드가 자라는 과정만 바로 끝낸다. 화면은 하던 대로 천천히 돌아온다.</summary>
    public void FinishSpread()
    {
        if (IsPlaying && hasBurst && !hasArrived) Arrive();
    }

    protected override void OnDisable()
    {
        FinishNow();
        base.OnDisable();
    }

    private void Update()
    {
        if (!IsPlaying) return;
        if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) speed = skipSpeed;

        float delta = Mathf.Min(Time.unscaledDeltaTime, 0.05f) * speed;
        time += delta;
        if (!hasBurst && time >= gather) Burst();
        float after = time - gather; // 터진 뒤 지난 시간

        if (hasBurst && !hasArrived)
        {
            float grown = (after - SpreadDelay) / spread;
            callbacks.spread?.Invoke(Mathf.Clamp01(grown));
            if (grown >= 1f) Arrive();
        }

        if (after > PaleDuration) MoveSpores(delta);
        MoveFocus(after);
        MoveNodes(after);
        Shake(after, delta);
        SetVerticesDirty();

        if (hasArrived && after >= Mathf.Max(hold + goBack, SettleDuration) && spores.Count == 0) Stop();
    }

    private void Burst()
    {
        hasBurst = true;
        threads.Clear();
        foreach (Cover cover in covers)
        {
            if (cover.noise > sporeAmount) continue;
            // 껍질이 있던 자리에서 바깥으로 흩어진다. 몇몇은 훨씬 멀리 날아간다.
            Vector2 direction = (cover.offset.normalized + Random.insideUnitCircle * 0.5f).normalized;
            float far = Random.value;
            spores.Add(new Spore
            {
                position = center + cover.offset,
                velocity = direction * (sporeReach * SporeDrag * power * Mathf.Lerp(0.15f, 1f, far * far)),
                life = Random.Range(0.25f, 0.8f),
                color = Random.value < 0.25f ? fuzzColor : cover.color
            });
        }
        callbacks.burst?.Invoke();
    }

    private void Arrive()
    {
        hasArrived = true;
        callbacks.spread?.Invoke(1f);
        callbacks.arrive?.Invoke();
    }

    private void Stop()
    {
        IsPlaying = false;
        Focus(0f);
        callbacks.recoil?.Invoke(0f);
        if (node != null) node.localScale = Vector3.one;
        cameraShake.Stop();
        for (int i = 0; i < shakeTargets.Length; i++) shakeTargets[i].anchoredPosition = shakeOrigins[i];
        threads.Clear();
        covers.Clear();
        spores.Clear();
        SetVerticesDirty();
    }

    // ---------- 움직임 ----------

    /// <summary>모이는 동안의 숨. 0이면 다 내쉬었고 1이면 다 들이쉬었다. 들이쉰 채로 터진다.</summary>
    private float Breath
    {
        get
        {
            float phase = Mathf.Repeat(time / gather * (breaths - 0.4f), 1f);
            // 천천히 들이쉬고 빠르게 내쉰다.
            return phase < 0.6f ? Mathf.SmoothStep(0f, 1f, phase / 0.6f) : 1f - Mathf.SmoothStep(0f, 1f, (phase - 0.6f) / 0.4f);
        }
    }

    /// <summary>터지기 직전에 움츠린 정도 (0~1).</summary>
    private float Squeeze => Mathf.Clamp01(1f - (gather - time) / Mathf.Min(SqueezeDuration, gather * 0.2f));

    private void Focus(float amount, float kick = 0f)
    {
        focusAmount = amount;
        callbacks.focus?.Invoke(focusZoom * (1f + kick), amount);
    }

    private void MoveFocus(float after)
    {
        if (!hasBurst)
        {
            Focus(Mathf.Lerp(focusStart, 1f, Mathf.SmoothStep(0f, 1f, time / gather)));
            return;
        }
        // 터지는 순간 확 다가갔다가 풀리고, 머물다가 부드럽게 돌아온다.
        float kick = after < hold ? Mathf.Pow(1f - after / hold, 4f) * burstKick * power : 0f;
        Focus(1f - Mathf.SmoothStep(0f, 1f, (after - hold) / goBack), kick);
    }

    private void MoveNodes(float after)
    {
        if (!hasBurst)
        {
            // 곰팡이가 닿은 뒤부터 숨이 거칠어진다.
            float charge = Mathf.InverseLerp(CrawlEnd * 0.8f, 1f, time / gather);
            float size = 1f + (Breath - 0.35f) * breathAmount * charge * 1.5f;
            node.localScale = Vector3.one * Mathf.Lerp(size, SqueezeScale, Squeeze * Squeeze);
            return;
        }
        // 노드는 크게 부풀고 둘레는 밀려났다가, 같이 출렁이며 멈춘다.
        float left = Mathf.Clamp01(1f - after / SettleDuration);
        float swing = left * left * left * Mathf.Cos(after * 15f);
        node.localScale = Vector3.one * (1f + burstSwell * power * swing);
        callbacks.recoil?.Invoke(burstRecoil * power * swing);
    }

    private void Shake(float after, float delta)
    {
        shakeTimer -= delta / speed; // 빨리 감아도 흔들리는 빠르기는 같다
        if (shakeTimer > 0f) return;
        shakeTimer = ShakeInterval;

        float strength;
        if (hasBurst)
        {
            float fade = Mathf.Clamp01(1f - after / BurstShakeDuration);
            strength = burstShake * power * fade * fade;
        }
        else
        {
            // 터지기 직전에는 딱 멎어서 터지는 순간이 더 세게 느껴진다.
            float charge = Mathf.InverseLerp(CrawlEnd * 0.8f, 1f, time / gather);
            strength = gatherShake * charge * charge * Mathf.Lerp(0.3f, 1f, Breath) * (1f - Squeeze);
        }
        // 가운데 근처로 뽑히면 약해 보이므로 항상 끝까지 밀어낸다.
        float angle = Random.Range(0f, Mathf.PI * 2f);
        Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (strength * Random.Range(0.7f, 1f));

        // 카메라와 UI가 같은 임펄스로 흔들린다.
        float screenHeight = ((RectTransform)canvas.rootCanvas.transform).rect.height;
        cameraShake.Set(offset / screenHeight);
        Vector2 uiOffset = cameraShake.UiOffset * screenHeight;
        for (int i = 0; i < shakeTargets.Length; i++) shakeTargets[i].anchoredPosition = shakeOrigins[i] + uiOffset;
    }

    private void MoveSpores(float delta)
    {
        for (int i = spores.Count - 1; i >= 0; i--)
        {
            Spore spore = spores[i];
            spore.life -= delta;
            if (spore.life <= 0f)
            {
                spores.RemoveAt(i);
                continue;
            }
            spore.position += spore.velocity * delta;
            spore.velocity *= Mathf.Exp(-SporeDrag * delta); // 퍽 흩어졌다가 떠다닌다
            spores[i] = spore;
        }
    }

    // ---------- 만들기 ----------

    /// <summary>선을 따라 기어오는 곰팡이. 울퉁불퉁한 몸통에서 잔가지가 옆으로 뻗는다.</summary>
    private void CreateCrawl(List<Vector2> route)
    {
        int first = Mathf.Max(0, route.Count - Mathf.RoundToInt(MaxCrawl / pixelSize));
        int count = route.Count - first;
        for (int i = 0; i < count; i++)
        {
            Vector2 point = route[first + i];
            Vector2 next = route[Mathf.Min(route.Count - 1, first + i + 1)], previous = route[Mathf.Max(0, first + i - 1)];
            Vector2 forward = (next - previous).normalized;
            var side = new Vector2(-forward.y, forward.x);
            float distance = 1f - (float)(i + 1) / count;

            // 굵기가 천천히 달라져서 덩어리진 것처럼 보인다.
            float width = crawlWidth * Mathf.Lerp(0.35f, 1.25f, Mathf.PerlinNoise(i * 0.17f, center.x * 0.01f));
            for (float w = -width * 0.5f; w < width * 0.5f; w += 0.5f) // 비스듬한 곳에 구멍이 나지 않게 반 칸씩
            {
                AddThread(point + side * (w * pixelSize), distance - Mathf.Abs(w) * 0.012f, RandomColor(0.25f));
            }
            if (Random.value >= twigChance) continue;
            float turn = (Random.value < 0.5f ? -1f : 1f) * Random.Range(0.5f, 1.3f);
            GrowTwig(point, Mathf.Atan2(forward.y, forward.x) + turn, Random.Range(4, 15), distance, -0.01f);
        }
    }

    /// <summary>기어올 길이 없을 때 노드 둘레에서 돋는 짧은 균사.</summary>
    private void CreateTufts()
    {
        float turn = Random.Range(0f, Mathf.PI * 2f);
        for (int i = 0; i < upgradeThreads; i++)
        {
            float angle = turn + (i + Random.Range(-0.4f, 0.4f)) * Mathf.PI * 2f / upgradeThreads;
            Vector2 edge = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius * 0.9f);
            GrowTwig(edge, angle, Random.Range(6, 15), 0f, 0.06f);
        }
    }

    /// <summary>살짝 휘며 뻗는 가는 균사. distanceStep은 한 칸 갈 때마다 노드에서 멀어지는(음수면 늦게 자라는) 정도.</summary>
    private void GrowTwig(Vector2 position, float angle, int length, float distance, float distanceStep)
    {
        float drift = Random.Range(-0.1f, 0.1f);
        Color32 twigColor = RandomColor(0f);
        for (int i = 0; i < length; i++)
        {
            position += new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * pixelSize;
            distance += distanceStep;
            angle += drift + Random.Range(-0.18f, 0.18f);
            AddThread(position, distance, twigColor);
            if (i > 2 && length - i > 3 && Random.value < 0.12f) GrowTwig(position, angle + (Random.value < 0.5f ? -0.8f : 0.8f), (length - i) / 2 + 1, distance, distanceStep);
        }
    }

    private void AddThread(Vector2 position, float distance, Color32 threadColor)
    {
        threads.Add(new Thread
        {
            cell = Vector2Int.FloorToInt(position / pixelSize),
            distance = distance,
            noise = Random.value,
            color = threadColor
        });
    }

    /// <summary>칸마다 곰팡이가 피는 때를 정한다. contact(반지름 대비)가 있으면 그 자리부터, 없으면 여기저기서 번진다.</summary>
    private void CreateCovers(bool square, Vector2? contact)
    {
        covers.Clear();
        var seeds = new List<Vector2>(); // 곰팡이 반점의 가운데 (반지름 대비)
        for (int i = 0; i < 9; i++) seeds.Add(Random.insideUnitCircle * 1.05f);

        int diameter = Mathf.RoundToInt(radius * 2f / pixelSize);
        int spill = Mathf.CeilToInt(diameter * (CoverSpill - 1f) * 0.5f);
        float half = diameter * 0.5f;
        var shift = new Vector2(Random.Range(0f, 50f), Random.Range(0f, 50f));
        for (int y = -spill; y < diameter + spill; y++)
        {
            for (int x = -spill; x < diameter + spill; x++)
            {
                var place = new Vector2(x + 0.5f - half, y + 0.5f - half) / half;
                bool isInside = KTH_PixelDisc.IsInside(x, y, diameter, square);
                float rough = Mathf.PerlinNoise(shift.x + x * 0.35f, shift.y + y * 0.35f);
                float outside = (square ? Mathf.Max(Mathf.Abs(place.x), Mathf.Abs(place.y)) : place.magnitude) - 1f;
                // 노드 밖으로는 울퉁불퉁하게 조금만 삐져나온다.
                if (!isInside && outside > (rough - 0.35f) * 2f * (CoverSpill - 1f)) continue;

                float near = float.MaxValue, second = float.MaxValue;
                foreach (Vector2 seed in seeds)
                {
                    float distance = Vector2.Distance(seed, place);
                    if (distance < near)
                    {
                        second = near;
                        near = distance;
                    }
                    else second = Mathf.Min(second, distance);
                }

                float noise = Random.value;
                float bloom = contact.HasValue
                    ? CrawlEnd - 0.03f + Vector2.Distance(contact.Value, place) * 0.13f + rough * 0.12f
                    : 0.12f + near * 0.5f + rough * 0.15f;
                covers.Add(new Cover
                {
                    offset = new Vector2(x - half, y - half) * pixelSize,
                    time = Mathf.Clamp(bloom + noise * 0.03f, 0f, 0.8f), // 터지기 전에 다 익도록
                    noise = noise,
                    color = ColonyColor(isInside ? second - near : 0f, noise)
                });
            }
        }
    }

    /// <summary>
    /// 곰팡이 반점의 색. 반점끼리 맞닿는 가장자리(edge가 0에 가까움)는 보송보송하고, 가운데로 갈수록 검어진다.
    /// </summary>
    private Color32 ColonyColor(float edge, float noise)
    {
        if (moldColors.Length == 0) return Color.black;
        edge += (noise - 0.5f) * 0.12f;
        if (edge < 0.05f) return Color.Lerp(fuzzColor, moldColors[0], 0.7f);
        if (noise > 0.93f) return moldColors[^1]; // 드문드문 박힌 검은 포자
        return moldColors[edge < 0.17f ? 0 : Mathf.Min(1, moldColors.Length - 1)];
    }

    /// <summary>균사 색. mixed가 클수록 여러 색이 섞인다.</summary>
    private Color32 RandomColor(float mixed)
    {
        if (moldColors.Length == 0) return Color.black;
        return moldColors[Random.value < mixed ? Random.Range(0, moldColors.Length) : 0];
    }

    // ---------- 그리기 ----------

    protected override void OnPopulateMesh(VertexHelper helper)
    {
        helper.Clear();
        if (!IsPlaying) return;
        if (!hasBurst || time - gather < PaleDuration)
        {
            AddThreads(helper);
            AddCovers(helper);
            return;
        }
        foreach (Spore spore in spores) AddQuad(helper, (Vector2)Vector2Int.FloorToInt(spore.position / pixelSize) * pixelSize, pixelSize, spore.color);
    }

    /// <summary>먼 곳에서부터 노드 쪽으로 자라 들어온 뒤, 뒤쪽부터 노드로 빨려든다.</summary>
    private void AddThreads(VertexHelper helper)
    {
        float t = time / gather;
        float cycle = Mathf.PI * 2f * (breaths - 0.4f);
        float surged = t - Mathf.Sin(t * cycle) / cycle * 0.6f; // 숨에 맞춰 울컥울컥 나아간다
        float tail = 1f - Mathf.Pow(Mathf.InverseLerp(SwallowStart, 0.92f, t), 2f) * 1.3f;
        foreach (Thread thread in threads)
        {
            float age = surged - (1f - thread.distance) * CrawlEnd; // 자란 지 지난 시간
            if (age < 0f || thread.distance > tail) continue;
            age += (thread.noise - 0.5f) * 0.08f;
            Color32 cellColor = age < YoungAge ? youngColor : age < RipeAge ? fuzzColor : thread.color;
            AddQuad(helper, (Vector2)thread.cell * pixelSize, pixelSize, cellColor);
        }
    }

    private void AddCovers(VertexHelper helper)
    {
        float t = time / gather;
        float scale = node.localScale.x;
        foreach (Cover cover in covers)
        {
            float age = t - cover.time;
            if (age < 0f) continue;
            // 막 핀 곳은 희고, 시간이 지나면 짙어진다. 터지는 순간에는 통째로 창백해진다.
            float ripeness = age / (0.6f + cover.noise * 0.6f);
            Color32 cellColor = !hasBurst && ripeness < CoverYoungTime ? youngColor : hasBurst || ripeness < CoverFuzzTime ? fuzzColor : (Color)cover.color;
            AddQuad(helper, center + cover.offset * scale, pixelSize * scale, cellColor);
        }
    }

    private static void AddQuad(VertexHelper helper, Vector2 min, float size, Color32 quadColor)
    {
        Vector2 max = min + Vector2.one * size;
        int first = helper.currentVertCount;
        helper.AddVert(min, quadColor, Vector4.zero);
        helper.AddVert(new Vector3(min.x, max.y), quadColor, Vector4.zero);
        helper.AddVert(max, quadColor, Vector4.zero);
        helper.AddVert(new Vector3(max.x, min.y), quadColor, Vector4.zero);
        helper.AddTriangle(first, first + 1, first + 2);
        helper.AddTriangle(first + 2, first + 3, first);
    }
}
