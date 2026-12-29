using System.Collections.Generic;
using System.Text;
using DG.Tweening;
using JCY;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 증강 창. 트리 데이터로 노드를 배치하고, 선택과 진화를 처리한다.
/// 노드를 한 번 누르면 설명창이 뜨고, 한 번 더 누르면 영양을 내고 연다.
/// 업그레이드 노드는 화면이 움직이지 않고 제자리에서 터져서, 연달아 누르거나 꾹 눌러 계속 강화할 수 있다.
/// 아직 열 수 없는 노드는 숨겨 두었다가, 앞 노드를 열면 그 노드에서 선이 자라나며 나타난다.
/// </summary>
public class KTH_AugmentPanel : MonoBehaviour
{
    [SerializeField] private KTH_AugmentTree tree;
    [Tooltip("비어 있으면 씬에서 찾는다")]
    [SerializeField] private KTH_MyceliumNetwork network;

    [Header("노드 영역")]
    [SerializeField] private KTH_AugmentPanZoom panZoom;
    [SerializeField] private RectTransform content;
    [SerializeField] private KTH_AugmentLines lines;
    [Tooltip("꺼 둔 견본. 노드마다 복제한다")]
    [SerializeField] private KTH_AugmentNodeView nodeTemplate;

    [Header("노드 정보와 해금 연출")]
    [SerializeField] private KTH_AugmentTooltip tooltip;
    [SerializeField] private KTH_AugmentUnlockEffect unlockEffect;

    [Tooltip("노드를 찍을 때 터지는 포자. 노드 위에 그린다")]
    [SerializeField] private JunSporeBurst sporeBurst;
    [Tooltip("창 뒤를 떠다니는 포자")]
    [SerializeField] private JunSporeAir air;

    [Header("모습")]
    [Tooltip("도트 하나의 크기. 클수록 도트가 굵어진다")]
    [SerializeField, Range(2f, 16f)] private float pixelSize = 4f;
    [SerializeField] private Color lockedColor = new Color(0.27f, 0.33f, 0.35f);
    [SerializeField] private Color availableColor = new Color(0.95f, 0.93f, 0.85f);
    [SerializeField] private Color unlockedColor = new Color(0.66f, 0.85f, 0.54f);
    [SerializeField] private Color nodeFillColor = new Color(0.20f, 0.27f, 0.28f);
    [SerializeField] private Color unlockedFillColor = new Color(0.40f, 0.62f, 0.38f);
    [Tooltip("지금 살 수 있는 노드의 테두리")]
    [SerializeField] private Color canBuyRingColor = new Color(0.45f, 0.88f, 0.35f);
    [Tooltip("영양이 모자란 노드의 테두리")]
    [SerializeField] private Color cannotBuyRingColor = new Color(0.88f, 0.32f, 0.30f);
    [Tooltip("진화를 마쳤거나 최대 레벨인 노드의 테두리")]
    [SerializeField] private Color completeRingColor = new Color(0.90f, 0.96f, 1f);
    [Tooltip("진화를 마쳤거나 최대 레벨인 노드의 안쪽")]
    [SerializeField] private Color completeFillColor = new Color(0.13f, 0.17f, 0.21f);
    [Tooltip("가장 비싼 스킬을 연 뒤의 테두리")]
    [SerializeField] private Color specialRingColor = new Color(0.85f, 0.50f, 1f);
    [Tooltip("터지는 포자의 색")]
    [SerializeField] private Color[] burstColors =
    {
        new Color(0.62f, 1f, 0.42f), new Color(0.30f, 0.85f, 0.42f), new Color(0.88f, 1f, 0.62f), new Color(0.32f, 0.88f, 0.75f)
    };

    [Header("등장, 종료 애니메이션")]
    [SerializeField] private CanvasGroup canvasGroup;
    [Tooltip("노드가 하나씩 나오는 간격(초)"), Range(0f, 0.5f)]
    [SerializeField] private float revealInterval = 0.08f;
    [Tooltip("선이 다음 노드까지 자라는 시간(초)"), Range(0.01f, 1f)]
    [SerializeField] private float lineDuration = 0.2f;
    [Tooltip("노드 하나가 커지는 시간(초)"), Range(0.01f, 1f)]
    [SerializeField] private float popDuration = 0.35f;
    [Tooltip("창 전체가 서서히 나타나는 시간(초)"), Range(0.01f, 1f)]
    [SerializeField] private float fadeDuration = 0.2f;
    [Tooltip("닫을 때 등장을 거꾸로 되감는 데 걸리는 전체 시간(초)"), Range(0.05f, 2f)]
    [SerializeField] private float closeDuration = 0.5f;

    /// <summary>부모와 자식을 잇는 선 하나.</summary>
    private struct Link
    {
        public KTH_AugmentNode parent;
        public KTH_AugmentNode node;
        public float startTime;  // 선이 자라기 시작하는 시각
    }

    private const float FitPadding = 60f;
    private const float BurstReach = 340f;
    private const int BurstCount = 170;
    private const float UpgradeGrowDuration = 0.5f; // 업그레이드 노드를 처음 열 때 다음 노드가 자라는 시간

    private readonly List<KTH_AugmentNodeView> views = new List<KTH_AugmentNodeView>();
    private readonly Dictionary<string, int> levels = new Dictionary<string, int>();
    private readonly Dictionary<string, float> revealTimes = new Dictionary<string, float>(); // 노드가 나오는 시각
    private readonly List<Link> links = new List<Link>();
    private readonly List<KTH_AugmentLines.Line> lineBuffer = new List<KTH_AugmentLines.Line>(); // links와 순서가 같다
    private readonly Dictionary<KTH_AugmentNode, float> sprouting = new Dictionary<KTH_AugmentNode, float>(); // 자라나는 중인 새 노드와 자라기 시작하는 때(0~1)
    private float sproutWindow = 1f; // 새 노드 하나가 자라는 데 쓰는 구간 (0~1)
    private float sproutAmount;
    private UpgradePop_JCY upgradePop;
    private Tween growth;             // 업그레이드 노드에서 다음 노드가 자라는 중
    private KTH_AugmentNode growthSource;
    private KTH_AugmentNode selected;
    private Sequence reveal;
    private float revealElapsed;
    private bool isClosing;

    /// <summary>true인 동안 영양을 내지 않고 노드를 연다. 테스트 키(KthLink_HTY)가 켜고, 창이 닫히면 꺼진다.</summary>
    public bool IsFree
    {
        get => isFree;
        set
        {
            isFree = value;
            if (isActiveAndEnabled) Refresh();
        }
    }
    private bool isFree;

    private static int Nutrition => KTH_CurrencyManager.Instance != null ? KTH_CurrencyManager.Instance.Get(KTH_Currency.Nutrition) : 0;

    private void Awake()
    {
        if (network == null) network = FindFirstObjectByType<KTH_MyceliumNetwork>();
        if (KTH_CurrencyManager.Instance == null)
            Debug.LogError("씬에 KTH_CurrencyManager가 없습니다. 메뉴 KTH > 매니저와 설정 연결하기를 실행하세요.", this);
        tooltip.Clicked += EvolveSelected;
        panZoom.BackgroundClicked += Deselect;
        KTH_AugmentTree.Edited += ApplyPowers;
        Build();
    }

    private void OnDestroy() => KTH_AugmentTree.Edited -= ApplyPowers;

    private void OnEnable()
    {
        Time.timeScale = 0f; // 창이 떠 있는 동안 게임을 멈춘다. 창의 애니메이션은 SetUpdate(true)라 계속 움직인다
        if (KTH_CurrencyManager.Instance != null) KTH_CurrencyManager.Instance.Changed += OnCurrencyChanged;
        isClosing = false;
        FitContent();
        CreateReveal();
        MyceliumSound_JCY.Play(MyceliumSfx_JCY.NodeAppear); // 노드마다 내면 연타처럼 들리므로 펼쳐질 때 한 번만 낸다
        Refresh();
    }

    private void OnDisable()
    {
        Time.timeScale = 1f;
        isFree = false;
        selected = null;
        unlockEffect.FinishNow();
        FinishGrowth();
        reveal?.Kill();
        if (KTH_CurrencyManager.Instance != null) KTH_CurrencyManager.Instance.Changed -= OnCurrencyChanged;
    }

    /// <summary>창을 연다. 닫히는 중이었다면 그 자리에서 다시 펼친다.</summary>
    public void Open()
    {
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
            return;
        }
        if (!isClosing) return;
        isClosing = false;
        reveal.timeScale = 1f;
        reveal.PlayForward();
    }

    /// <summary>등장을 거꾸로 빠르게 되감은 뒤 창을 끈다.</summary>
    public void Close()
    {
        if (!gameObject.activeSelf || isClosing) return;
        if (!gameObject.activeInHierarchy || reveal.Elapsed() <= 0f)
        {
            gameObject.SetActive(false); // 아직 보인 것이 없으면 되감을 것도 없다
            return;
        }
        isClosing = true;
        unlockEffect.FinishNow();
        FinishGrowth();
        upgradePop.Finish();
        Deselect();
        reveal.timeScale = Mathf.Max(1f, reveal.Duration() / closeDuration);
        reveal.PlayBackwards();
    }

    /// <summary>창 가운데의 캐릭터.</summary>
    public RectTransform Character
    {
        get
        {
            // 균사체를 직접 열게 해 두면 처음부터 열린 노드가 없으므로, 부모 없는 뿌리 노드를 쓴다.
            int index = views.FindIndex(view => view.Node.unlockedAtStart);
            if (index < 0) index = views.FindIndex(view => view.Node.parentIds.Count == 0);
            return views[Mathf.Max(index, 0)].Icon;
        }
    }

    /// <summary>다음 날로 넘어가는 연출을 시작하기 전에 남은 연출과 설명창을 정리한다.</summary>
    public void PrepareLeave()
    {
        unlockEffect.FinishNow();
        FinishGrowth();
        upgradePop.Finish();
        Deselect();
    }

    /// <summary>캐릭터를 인게임의 시작 자리와 같은 화면 한가운데로 데려온다. amount가 1이면 도착한다.</summary>
    public void CenterCharacter(float amount) => panZoom.MoveToScreenCenter(amount);

    /// <summary>되감지 않고 바로 닫는다. 화면이 가려져 있을 때 쓴다.</summary>
    public void CloseNow() => gameObject.SetActive(false);

    public void Toggle()
    {
        if (gameObject.activeSelf && !isClosing) Close();
        else Open();
    }

    private void OnCurrencyChanged(KTH_Currency currency, int value)
    {
        RefreshNodes();
        RefreshDetail();
    }

    private void OnRectTransformDimensionsChange()
    {
        if (views.Count > 0) FitContent();
    }

    /// <summary>노드의 현재 레벨. 아직 안 열었으면 0.</summary>
    public int GetLevel(KTH_AugmentNode node) => levels.GetValueOrDefault(node.id);
    /// <summary>열린 노드인지. 빈 노드는 살 수 없으므로 부모를 따라 저절로 열린다.</summary>
    public bool IsUnlocked(KTH_AugmentNode node) => node.IsEmpty ? IsReachable(node) : GetLevel(node) > 0;
    public bool IsMaxLevel(KTH_AugmentNode node) => GetLevel(node) >= node.MaxLevel;
    private int GetPrice(KTH_AugmentNode node) => isFree ? 0 : node.GetPrice(GetLevel(node));

    /// <summary>레벨을 더 올릴 수 있는지. 처음 열 때는 부모가 모두 열려 있어야 한다.</summary>
    public bool IsAvailable(KTH_AugmentNode node)
    {
        if (IsMaxLevel(node)) return false;
        return IsUnlocked(node) || IsReachable(node);
    }

    private bool IsReachable(KTH_AugmentNode node)
    {
        return node.parentIds.TrueForAll(id => tree.Find(id) is not KTH_AugmentNode parent || IsUnlocked(parent));
    }

    /// <summary>
    /// 영양을 내고 노드를 연다. 업그레이드 노드는 바로 한 단계 오르고, 진화 노드는 해금 연출에서 곰팡이가 터지는 순간 열린다.
    /// 조건이 안 맞으면 false.
    /// </summary>
    public bool TryEvolve(KTH_AugmentNode node)
    {
        KTH_CurrencyManager currency = KTH_CurrencyManager.Instance;
        if (unlockEffect.IsGathering || !IsAvailable(node) || currency == null) return false;
        int price = GetPrice(node);
        if (!currency.TrySpend(KTH_Currency.Nutrition, price)) return false;
        SpentNutrition += price;

        if (node.IsUpgrade)
        {
            UpgradeInPlace(node);
            return true;
        }

        FinishGrowth();
        tooltip.Hide();
        KTH_AugmentNodeView view = FindView(node);
        unlockEffect.Play((RectTransform)view.transform, IsUnlocked(node), CreateRoute(node), pixelSize, new KTH_AugmentUnlockEffect.Callbacks
        {
            burst = () =>
            {
                Unlock(node);
                sporeBurst.Burst(view.Home, node.size * 0.5f, BurstReach, BurstCount, 1f, burstColors, pixelSize);
                air.Push(view.transform.position, 420f);
            },
            spread = SpreadLines,
            arrive = () => FinishUnlock(node),
            focus = (zoom, amount) => panZoom.SetFocus(node.position, zoom, amount),
            recoil = amount => PushNodes(node, amount)
        });
        return true;
    }

    /// <summary>화면을 움직이지 않고 바로 한 단계 올린다. 앞선 연출이 끝나지 않았어도 이어서 부를 수 있다.</summary>
    private void UpgradeInPlace(KTH_AugmentNode node)
    {
        if (IsUnlocked(node))
        {
            LevelUp(node);
            Refresh();
        }
        else
        {
            // 처음 열 때는 다음 노드가 자라난다. 다른 노드에서 자라던 것과 섞이지 않게 먼저 끝낸다.
            unlockEffect.FinishSpread();
            FinishGrowth();
            Unlock(node);
            growthSource = node;
            growth = DOVirtual.Float(0f, 1f, UpgradeGrowDuration, SpreadLines).SetEase(Ease.Linear).SetUpdate(true).OnComplete(FinishGrowth);
        }

        int level = GetLevel(node);
        upgradePop.Play((RectTransform)FindView(node).transform, level, node.MaxLevel, pixelSize);
        tooltip.Punch((float)level / node.MaxLevel);
    }

    /// <summary>업그레이드 노드에서 자라던 다음 노드들을 바로 다 자라게 한다.</summary>
    private void FinishGrowth()
    {
        if (growth == null) return;
        growth.Kill();
        growth = null;
        SpreadLines(1f);
        FinishUnlock(growthSource);
    }

    /// <summary>
    /// 곰팡이가 기어올 길. 시작 노드에서 열린 노드들을 지나 node까지, 이어진 선을 따라간다. 노드에 가려지는 부분은 뺀다.
    /// 이미 연 노드를 강화할 때는 비어 있다.
    /// </summary>
    private List<Vector2> CreateRoute(KTH_AugmentNode node)
    {
        var route = new List<Vector2>();
        if (IsUnlocked(node)) return route;
        var visited = new HashSet<KTH_AugmentNode>();
        for (KTH_AugmentNode current = node; !current.unlockedAtStart && visited.Add(current);)
        {
            // 부모 쪽을 먼저 보고, 없으면 이어진 다른 열린 노드에서 온다.
            int index = links.FindIndex(link => link.node == current && IsUnlocked(link.parent) && !visited.Contains(link.parent));
            if (index < 0) index = links.FindIndex(link => link.parent == current && IsUnlocked(link.node) && !visited.Contains(link.node));
            if (index < 0) break;
            bool isFromParent = links[index].node == current;
            KTH_AugmentNode source = isFromParent ? links[index].parent : links[index].node;
            KTH_AugmentLines.Line line = lineBuffer[index];
            int steps = Mathf.CeilToInt(KTH_AugmentLines.GetLength(line) / pixelSize);
            for (int i = 0; i <= steps; i++) // 도착하는 쪽부터 거꾸로 담는다
            {
                float t = (float)i / steps;
                Vector2 point = KTH_AugmentLines.GetPoint(line, isFromParent ? 1f - t : t);
                if (IsOutside(point, current) && IsOutside(point, source)) route.Add(point);
            }
            current = source;
        }
        route.Reverse();
        return route;
    }

    private static bool IsOutside(Vector2 point, KTH_AugmentNode node) => Vector2.Distance(point, node.position) > node.size * 0.5f;

    /// <summary>노드를 열고, 이어진 선으로 색이 번지면서 다음 노드들이 자라나기 시작하게 한다.</summary>
    private void Unlock(KTH_AugmentNode node)
    {
        List<KTH_AugmentNode> hidden = tree.nodes.FindAll(other => !IsVisible(other));
        LevelUp(node);
        StartSprouting(hidden.FindAll(IsVisible), node.IsUpgrade);
        if (!isClosing && isActiveAndEnabled) MyceliumSound_JCY.Play(MyceliumSfx_JCY.NodeUnlock);

        for (int i = 0; i < links.Count; i++)
        {
            KTH_AugmentLines.Line line = lineBuffer[i];
            if (sprouting.ContainsKey(links[i].node) || sprouting.ContainsKey(links[i].parent))
            {
                // 이미 있던 노드 쪽에서 자란다.
                line.growFromEnd = !sprouting.ContainsKey(links[i].node);
            }
            else if (links[i].node == node || links[i].parent == node)
            {
                line.oldColor = line.color;
                line.spread = 0f;
                line.spreadFromEnd = links[i].node == node;
            }
            lineBuffer[i] = line;
        }
        Refresh();
    }

    /// <summary>새로 드러날 노드들을 가까운 것부터 차례로 자라게 준비한다. keepView면 화면을 옮기지 않는다.</summary>
    private void StartSprouting(List<KTH_AugmentNode> nodes, bool keepView)
    {
        sproutAmount = 0f;
        if (nodes.Count == 0) return;

        // 빈 노드가 같이 열리면 그 뒤의 노드까지 한꺼번에 드러나므로, 몇 다리 건너인지에 따라 나눈다.
        var depths = new Dictionary<KTH_AugmentNode, int>();
        int GetDepth(KTH_AugmentNode node)
        {
            if (depths.TryGetValue(node, out int known)) return known;
            depths[node] = 0; // 서로 부모인 노드가 있어도 맴돌지 않게
            bool isNext = node.parentIds.Exists(id => tree.Find(id) is KTH_AugmentNode parent && IsUnlocked(parent) && !nodes.Contains(parent));
            if (isNext) return 0;
            int depth = 0;
            foreach (string id in node.parentIds)
            {
                if (tree.Find(id) is KTH_AugmentNode parent && nodes.Contains(parent)) depth = Mathf.Max(depth, GetDepth(parent) + 1);
            }
            return depths[node] = depth;
        }

        int last = 0;
        foreach (KTH_AugmentNode node in nodes) last = Mathf.Max(last, GetDepth(node));
        sproutWindow = nodes.Count == 1 ? 1f : 0.8f / (last + 1);
        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        for (int i = 0; i < nodes.Count; i++)
        {
            float stagger = nodes.Count == 1 ? 0f : 0.2f * i / (nodes.Count - 1);
            sprouting[nodes[i]] = depths[nodes[i]] * sproutWindow + stagger;
            AddBounds(nodes[i], ref min, ref max);
            KTH_AugmentNodeView view = FindView(nodes[i]);
            view.gameObject.SetActive(true);
            view.transform.localScale = Vector3.zero;
        }
        panZoom.Include(min, max, keepView);
    }

    private void SpreadLines(float amount)
    {
        sproutAmount = amount;
        for (int i = 0; i < lineBuffer.Count; i++)
        {
            KTH_AugmentLines.Line line = lineBuffer[i];
            line.spread = Mathf.Max(line.spread, amount);
            lineBuffer[i] = line;
        }
        foreach (KTH_AugmentNode node in sprouting.Keys)
        {
            // 선이 닿으면 툭 튀어나온다.
            float pop = Mathf.InverseLerp(0.55f, 1f, GetSprout(node));
            FindView(node).transform.localScale = Vector3.one * DOVirtual.EasedValue(0f, 1f, pop, Ease.OutBack, 2.2f);
        }
        GrowLines();
    }

    /// <summary>새 노드가 자란 정도 (0~1).</summary>
    private float GetSprout(KTH_AugmentNode node) => Mathf.Clamp01((sproutAmount - sprouting[node]) / sproutWindow);

    /// <summary>새 노드가 다 자라면 설명창을 다시 띄운다.</summary>
    private void FinishUnlock(KTH_AugmentNode unlocked)
    {
        bool hasNew = sprouting.Count > 0;
        sprouting.Clear();
        if (hasNew && isActiveAndEnabled)
        {
            // 닫을 때 새 노드도 같이 되감기도록 다시 만든다.
            CreateReveal();
            reveal.Complete(true);
        }
        Refresh();
        if (selected == unlocked && !tooltip.IsShown && !isClosing && isActiveAndEnabled) ShowTooltip();
    }

    /// <summary>터지는 힘에 둘레의 노드들이 밀려났다가 돌아온다. 0이면 제자리이다.</summary>
    private void PushNodes(KTH_AugmentNode source, float amount)
    {
        foreach (KTH_AugmentNodeView view in views)
        {
            if (view.Node == source) continue;
            Vector2 away = view.Node.position - source.position;
            float weaken = 1f + away.magnitude / 300f;
            ((RectTransform)view.transform).anchoredPosition = view.Home + away.normalized * (amount / weaken);
        }
    }

    /// <summary>창에 보이는 노드인지. 열었거나 지금 열 수 있는 노드만 보인다.</summary>
    private bool IsVisible(KTH_AugmentNode node) => IsUnlocked(node) || IsAvailable(node);
    private KTH_AugmentNodeView FindView(KTH_AugmentNode node) => views.Find(view => view.Node == node);

    private void LevelUp(KTH_AugmentNode node)
    {
        levels[node.id] = GetLevel(node) + 1;
        ApplyPowers();
    }

    /// <summary>노드의 효과를 모두 지우고 지금 레벨만큼 처음부터 다시 더한다.</summary>
    private void ApplyPowers()
    {
        if (network == null) return;
        network.Stats.ClearNodeEffects();
        foreach (KTH_AugmentNode node in tree.nodes)
        {
            int level = Mathf.Min(GetLevel(node), node.MaxLevel);
            if (level > 0) node.ability?.Apply(network, level);
        }
    }

    /// <summary>지금 찍을 수 있는 노드 가운데 가장 싼 가격. 없으면 0. 창을 아직 연 적이 없어도 쓸 수 있다.</summary>
    public int GetCheapestPrice()
    {
        int cheapest = int.MaxValue;
        foreach (KTH_AugmentNode node in tree.nodes)
        {
            if (OpensForFree(node) || IsMaxLevel(node)) continue;
            if (!IsUnlocked(node) && !node.parentIds.TrueForAll(id => tree.Find(id) is not KTH_AugmentNode parent || OpensForFree(parent) || IsUnlocked(parent))) continue;
            cheapest = Mathf.Min(cheapest, node.GetPrice(GetLevel(node)));
        }
        return cheapest == int.MaxValue ? 0 : cheapest;
    }

    // 영양 없이 열 수 있는 노드(균사체)는 이미 열린 셈 치고, 그 다음 노드의 가격을 본다.
    private static bool OpensForFree(KTH_AugmentNode node) => node.unlockedAtStart || (!node.IsEmpty && node.GetPrice(0) == 0);

    /// <summary>노드 id별 현재 레벨. 저장할 때 쓴다.</summary>
    public IReadOnlyDictionary<string, int> Levels => levels;

    /// <summary>지금 노드들에 실제로 낸 영양. 공짜로 연 노드는 들어가지 않는다.</summary>
    public int SpentNutrition { get; private set; }

    /// <summary>저장해 둔 레벨과 그동안 낸 영양으로 바꾸고 능력을 처음부터 다시 적용한다. 창이 열려 있었다면 닫는다.</summary>
    public void SetLevels(IReadOnlyDictionary<string, int> newLevels, int spentNutrition)
    {
        gameObject.SetActive(false); // 진행 중인 해금 연출도 여기서 끝난다
        SpentNutrition = spentNutrition;
        levels.Clear();
        foreach (KTH_AugmentNode node in tree.nodes)
        {
            int start = node.unlockedAtStart ? 1 : 0;
            int level = Mathf.Min(Mathf.Max(start, newLevels.GetValueOrDefault(node.id)), node.MaxLevel);
            if (level > 0) levels[node.id] = level;
        }
        ApplyPowers();
    }

    /// <summary>찍은 노드를 모두 되돌리고, 돌려받을 영양을 알려 준다.</summary>
    public int ResetNodes()
    {
        int refund = SpentNutrition;
        SetLevels(new Dictionary<string, int>(), 0);
        return refund;
    }

    private void Build()
    {
        nodeTemplate.gameObject.SetActive(false);
        foreach (KTH_AugmentNode node in tree.nodes)
        {
            KTH_AugmentNodeView view = Instantiate(nodeTemplate, content);
            view.name = $"Node_{node.displayName}";
            view.Setup(node, Select, pixelSize);
            if (node.IsUpgrade) view.Hold.Repeat = () => HoldNode(node);
            view.gameObject.SetActive(true);
            views.Add(view);
            if (node.unlockedAtStart && !node.IsEmpty) LevelUp(node);
        }
        CreateLinks();
        unlockEffect.transform.SetAsLastSibling(); // 노드 위에 그린다
        upgradePop = UpgradePop_JCY.Create(unlockEffect.rectTransform, sporeBurst);
        sporeBurst.transform.SetAsLastSibling();
        PrepareGlyphs();
        tooltip.gameObject.SetActive(false);
    }

    /// <summary>
    /// 창에 나올 글자를 폰트에 미리 만들어 둔다. 처음 보는 글자가 나올 때마다 폰트를 다시 만들면
    /// 화면의 글자가 전부 다시 그려져서, 창을 열거나 노드를 고를 때 끊긴다.
    /// </summary>
    private void PrepareGlyphs()
    {
        var names = new StringBuilder();
        var descriptions = new StringBuilder();
        foreach (KTH_AugmentNode node in tree.nodes)
        {
            names.Append(node.displayName).Append(" - 레벨/0123456789");
            descriptions.Append(node.description).Append(" ->%.!0123456789");
        }
        tooltip.PrepareGlyphs(names.ToString(), descriptions.ToString());
    }

    /// <summary>시작 노드에서 연결을 따라 퍼지도록 보이는 노드마다 나오는 시각을 정한다.</summary>
    private void PlanReveal()
    {
        revealTimes.Clear();
        List<KTH_AugmentNode> nodes = tree.nodes.FindAll(IsVisible);
        var queue = new Queue<KTH_AugmentNode>();
        float last = -revealInterval;

        void Add(KTH_AugmentNode node, float earliest)
        {
            if (revealTimes.ContainsKey(node.id)) return;
            last = Mathf.Max(last + revealInterval, earliest);
            revealTimes.Add(node.id, last);
            queue.Enqueue(node);
        }

        void Spread()
        {
            while (queue.Count > 0)
            {
                KTH_AugmentNode current = queue.Dequeue();
                float earliest = revealTimes[current.id] + lineDuration; // 선이 다 자란 뒤에 나온다
                foreach (KTH_AugmentNode node in nodes)
                {
                    if (node.parentIds.Contains(current.id) || current.parentIds.Contains(node.id)) Add(node, earliest);
                }
            }
        }

        foreach (KTH_AugmentNode node in nodes)
        {
            if (node.unlockedAtStart) Add(node, 0f);
        }
        Spread();
        // 시작 노드와 이어지지 않은 노드들
        foreach (KTH_AugmentNode node in nodes)
        {
            Add(node, 0f);
            Spread();
        }

        for (int i = 0; i < links.Count; i++)
        {
            Link link = links[i];
            if (!revealTimes.TryGetValue(link.parent.id, out float parentTime) || !revealTimes.TryGetValue(link.node.id, out float nodeTime)) continue;
            link.startTime = Mathf.Max(Mathf.Min(parentTime, nodeTime), Mathf.Max(parentTime, nodeTime) - lineDuration);
            links[i] = link;
            KTH_AugmentLines.Line line = lineBuffer[i];
            line.growFromEnd = nodeTime < parentTime; // 먼저 나온 노드에서 자란다
            lineBuffer[i] = line;
        }
    }

    /// <summary>노드를 하나씩 튀어나오게 하고, 그 사이의 선을 자라게 한다.</summary>
    private void CreateReveal()
    {
        PlanReveal();
        reveal?.Kill();
        revealElapsed = 0f;
        canvasGroup.alpha = 0f;
        // 게임이 멈춰 있어도 재생하고, 닫을 때 되감아야 하므로 끝나도 지우지 않는다.
        reveal = DOTween.Sequence().SetUpdate(true).SetAutoKill(false);
        reveal.Insert(0f, canvasGroup.DOFade(1f, fadeDuration));
        foreach (KTH_AugmentNodeView view in views)
        {
            bool isVisible = revealTimes.ContainsKey(view.Node.id);
            view.gameObject.SetActive(isVisible);
            if (!isVisible) continue;
            view.transform.localScale = Vector3.zero;
            reveal.Insert(revealTimes[view.Node.id], view.transform.DOScale(1f, popDuration).SetEase(Ease.OutBack));
        }
        reveal.OnUpdate(() =>
        {
            revealElapsed = reveal.Elapsed();
            GrowLines();
        });
        reveal.OnComplete(() =>
        {
            revealElapsed = float.PositiveInfinity;
            GrowLines();
        });
        reveal.OnRewind(() =>
        {
            if (isClosing) gameObject.SetActive(false);
        });
    }

    private void Select(KTH_AugmentNode node)
    {
        if (isClosing || unlockEffect.IsGathering) return;
        if (node == selected && (tooltip.IsShown || unlockEffect.IsPlaying)) // 연출이 끝나기 전에도 이어서 강화할 수 있다
        {
            EvolveSelected();
            return;
        }
        MyceliumSound_JCY.Play(MyceliumSfx_JCY.NodeSelect);
        selected = node;
        Refresh();
        ShowTooltip();
    }

    /// <summary>업그레이드 노드를 꾹 누르는 동안 불린다. 다음에 부를 때까지의 시간을 돌려준다.</summary>
    private float HoldNode(KTH_AugmentNode node)
    {
        if (isClosing || unlockEffect.IsGathering) return HoldButton_JCY.Stop;
        if (node != selected || !tooltip.IsShown)
        {
            // 설명을 읽을 틈을 주고 나서 강화하기 시작한다.
            Select(node);
            return HoldButton_JCY.StartDelay;
        }
        if (IsMaxLevel(node)) return HoldButton_JCY.Stop;
        if (TryEvolve(node)) return HoldButton_JCY.RepeatInterval;
        tooltip.Deny();
        return HoldButton_JCY.Stop;
    }

    private void Deselect()
    {
        if (selected == null || unlockEffect.IsGathering) return;
        selected = null;
        tooltip.Hide();
        Refresh();
    }

    private void EvolveSelected()
    {
        if (selected == null || isClosing || selected.IsEmpty) return;
        if (!TryEvolve(selected)) tooltip.Deny();
    }

    private void ShowTooltip() => tooltip.Show((RectTransform)FindView(selected).transform, CreateInfo(selected));

    private void Refresh()
    {
        RefreshNodes();
        ColorLines();
        GrowLines();
        RefreshDetail();
    }

    private void RefreshNodes()
    {
        foreach (KTH_AugmentNodeView view in views)
        {
            if (!IsVisible(view.Node)) continue;
            JunNodeState state = GetState(view.Node);
            Color filled = state == JunNodeState.Complete ? completeFillColor : unlockedFillColor;
            view.Show(GetLevel(view.Node), IsUnlocked(view.Node), state, view.Node == selected, RingColor(view.Node), filled, nodeFillColor);
        }
    }

    private JunNodeState GetState(KTH_AugmentNode node)
    {
        if (node.IsEmpty) return IsUnlocked(node) ? JunNodeState.Complete : JunNodeState.Locked;
        if (IsMaxLevel(node)) return JunNodeState.Complete;
        return Nutrition >= GetPrice(node) ? JunNodeState.CanBuy : JunNodeState.CannotBuy;
    }

    /// <summary>노드를 눌러 보지 않아도 살 수 있는지 알 수 있는 테두리 색.</summary>
    private Color RingColor(KTH_AugmentNode node) => GetState(node) switch
    {
        JunNodeState.CanBuy => canBuyRingColor,
        JunNodeState.CannotBuy => cannotBuyRingColor,
        JunNodeState.Locked => lockedColor,
        _ => KTH_AugmentNodeView.IsSpecial(node) ? specialRingColor : completeRingColor
    };

    private void RefreshDetail()
    {
        if (selected != null && tooltip.IsShown) tooltip.SetInfo(CreateInfo(selected));
    }

    private KTH_AugmentTooltip.Info CreateInfo(KTH_AugmentNode node)
    {
        var info = new KTH_AugmentTooltip.Info { name = node.displayName };
        if (node.IsEmpty) return info;

        info.description = node.Describe(GetLevel(node));
        if (node.IsUpgrade)
        {
            int level = GetLevel(node);
            info.name = $"{node.displayName} - 레벨 {level} / {node.MaxLevel}";
            info.now = node.DescribeAmount(level);
            info.next = IsMaxLevel(node) ? "" : node.DescribeAmount(level + 1);
        }
        if (IsMaxLevel(node))
        {
            info.price = node.IsUpgrade ? "최대 레벨" : "진화 완료";
            info.canBuy = true;
        }
        else if (!IsAvailable(node)) info.price = "잠김";
        else
        {
            int price = GetPrice(node);
            info.price = price.ToString();
            info.showCurrencyIcon = true;
            info.canBuy = Nutrition >= price;
        }
        return info;
    }

    private Color StateColor(KTH_AugmentNode node)
    {
        if (IsUnlocked(node)) return unlockedColor;
        return IsAvailable(node) ? availableColor : lockedColor;
    }

    /// <summary>연결 관계는 바뀌지 않으므로 한 번만 계산해 둔다. 선이 자라는 시각은 창을 열 때마다 정한다.</summary>
    private void CreateLinks()
    {
        foreach (KTH_AugmentNode node in tree.nodes)
        {
            foreach (string parentId in node.parentIds)
            {
                KTH_AugmentNode parent = tree.Find(parentId);
                if (parent == null) continue;
                links.Add(new Link { parent = parent, node = node });
                lineBuffer.Add(new KTH_AugmentLines.Line { from = parent.position, to = node.position, spread = 1f });
            }
        }
    }

    /// <summary>노드 상태에 맞춰 선의 색을 정한다.</summary>
    private void ColorLines()
    {
        for (int i = 0; i < links.Count; i++)
        {
            KTH_AugmentLines.Line line = lineBuffer[i];
            Link link = links[i];
            // 한쪽이 열려 있으면 다른 쪽으로 갈 수 있는 길이다.
            line.isDotted = !IsUnlocked(link.parent) || !IsUnlocked(link.node);
            line.color = IsUnlocked(link.parent) ? StateColor(link.node) : IsUnlocked(link.node) ? StateColor(link.parent) : lockedColor;
            lineBuffer[i] = line;
        }
    }

    /// <summary>등장이 진행된 만큼 선을 자라게 하고 다시 그린다.</summary>
    private void GrowLines()
    {
        for (int i = 0; i < links.Count; i++)
        {
            KTH_AugmentLines.Line line = lineBuffer[i];
            line.progress = GetProgress(links[i]);
            lineBuffer[i] = line;
        }
        lines.SetLines(lineBuffer, pixelSize);
    }

    private float GetProgress(Link link)
    {
        if (!IsVisible(link.parent) || !IsVisible(link.node)) return 0f;
        float grown;
        if (sprouting.ContainsKey(link.node)) grown = GetSprout(link.node);
        else if (sprouting.ContainsKey(link.parent)) grown = GetSprout(link.parent);
        else return Mathf.Clamp01((revealElapsed - link.startTime) / lineDuration);
        return DOVirtual.EasedValue(0f, 1f, Mathf.Clamp01(grown / 0.65f), Ease.OutQuad);
    }

    /// <summary>보이는 노드가 아무리 넓게 퍼져 있어도 영역 안에 모두 들어오도록 맞춘다.</summary>
    private void FitContent()
    {
        if (views.Count == 0) return;
        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        foreach (KTH_AugmentNodeView view in views)
        {
            if (IsVisible(view.Node)) AddBounds(view.Node, ref min, ref max);
        }
        Vector2 half = Vector2.Max(max, -min); // 캐릭터가 늘 한가운데에 오도록 사방을 같은 폭으로 잡는다
        panZoom.Fit(-half, half);
    }

    private static void AddBounds(KTH_AugmentNode node, ref Vector2 min, ref Vector2 max)
    {
        Vector2 half = Vector2.one * (node.size * 0.5f + FitPadding);
        min = Vector2.Min(min, node.position - half);
        max = Vector2.Max(max, node.position + half);
    }
}
