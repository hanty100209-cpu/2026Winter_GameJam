using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>증강 창. 트리 데이터로 노드를 배치하고, 선택과 진화를 처리한다.</summary>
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

    [Header("노드 정보")]
    [SerializeField] private Text nameText;
    [SerializeField] private Text descriptionText;
    [Tooltip("영양 아이콘과 가격 글자 묶음. 낼 값이 없으면 끈다")]
    [SerializeField] private GameObject priceGroup;
    [SerializeField] private Text priceText;
    [SerializeField] private Button evolveButton;
    [SerializeField] private Text evolveButtonText;

    [Header("모습")]
    [Tooltip("도트 하나의 크기. 클수록 도트가 굵어진다")]
    [SerializeField, Range(2f, 16f)] private float pixelSize = 6f;
    [SerializeField] private Color selectedColor = new Color(1f, 0.80f, 0.35f);
    [SerializeField] private Color lockedColor = new Color(0.27f, 0.33f, 0.35f);
    [SerializeField] private Color availableColor = new Color(0.95f, 0.93f, 0.85f);
    [SerializeField] private Color unlockedColor = new Color(0.66f, 0.85f, 0.54f);
    [SerializeField] private Color nodeFillColor = new Color(0.20f, 0.27f, 0.28f);
    [SerializeField] private Color unlockedFillColor = new Color(0.40f, 0.62f, 0.38f);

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

    private const float FitPadding = 65f;

    private readonly List<KTH_AugmentNodeView> views = new List<KTH_AugmentNodeView>();
    private readonly Dictionary<string, int> levels = new Dictionary<string, int>();
    private readonly Dictionary<string, float> revealTimes = new Dictionary<string, float>(); // 노드가 나오는 시각
    private KTH_AugmentNode selected;
    private Sequence reveal;
    private float revealElapsed;
    private bool isClosing;

    private static int Nutrition => KTH_CurrencyManager.Instance != null ? KTH_CurrencyManager.Instance.Get(KTH_Currency.Nutrition) : 0;

    private void Awake()
    {
        if (network == null) network = FindFirstObjectByType<KTH_MyceliumNetwork>();
        if (KTH_CurrencyManager.Instance == null)
            Debug.LogError("씬에 KTH_CurrencyManager가 없습니다. 메뉴 KTH > 매니저와 설정 연결하기를 실행하세요.", this);
        evolveButton.onClick.AddListener(EvolveSelected);
        Build();
    }

    private void OnEnable()
    {
        Time.timeScale = 0f; // 창이 떠 있는 동안 게임을 멈춘다. 창의 애니메이션은 SetUpdate(true)라 계속 움직인다
        if (KTH_CurrencyManager.Instance != null) KTH_CurrencyManager.Instance.Changed += OnCurrencyChanged;
        isClosing = false;
        FitContent();
        PlayReveal();
        Refresh();
    }

    private void OnDisable()
    {
        Time.timeScale = 1f;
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
        reveal.timeScale = Mathf.Max(1f, reveal.Duration() / closeDuration);
        reveal.PlayBackwards();
    }

    public void Toggle()
    {
        if (gameObject.activeSelf && !isClosing) Close();
        else Open();
    }

    private void OnCurrencyChanged(KTH_Currency currency, int value) => RefreshDetail();

    private void OnRectTransformDimensionsChange()
    {
        if (views.Count > 0) FitContent();
    }

    /// <summary>노드의 현재 레벨. 아직 안 열었으면 0.</summary>
    public int GetLevel(KTH_AugmentNode node) => levels.GetValueOrDefault(node.id);
    /// <summary>열린 노드인지. 빈 노드는 살 수 없으므로 부모를 따라 저절로 열린다.</summary>
    public bool IsUnlocked(KTH_AugmentNode node) => node.IsEmpty ? IsReachable(node) : GetLevel(node) > 0;
    public bool IsMaxLevel(KTH_AugmentNode node) => GetLevel(node) >= node.MaxLevel;

    /// <summary>레벨을 더 올릴 수 있는지. 처음 열 때는 부모가 없거나 부모 중 하나라도 열려 있어야 한다.</summary>
    public bool IsAvailable(KTH_AugmentNode node)
    {
        if (IsMaxLevel(node)) return false;
        return IsUnlocked(node) || IsReachable(node);
    }

    private bool IsReachable(KTH_AugmentNode node)
    {
        return node.parentIds.Count == 0 || node.parentIds.Exists(id => tree.Find(id) is KTH_AugmentNode parent && IsUnlocked(parent));
    }

    /// <summary>영양을 내고 노드를 진화시키거나 한 단계 강화한다. 조건이 안 맞으면 false.</summary>
    public bool TryEvolve(KTH_AugmentNode node)
    {
        KTH_CurrencyManager currency = KTH_CurrencyManager.Instance;
        if (!IsAvailable(node) || currency == null || !currency.TrySpend(KTH_Currency.Nutrition, node.GetPrice(GetLevel(node)))) return false;
        LevelUp(node);
        Refresh();
        return true;
    }

    private void LevelUp(KTH_AugmentNode node)
    {
        levels[node.id] = GetLevel(node) + 1;
        if (node.ability == null) return;
        if (network == null)
        {
            Debug.LogWarning($"KTH_MyceliumNetwork가 없어 '{node.displayName}' 능력을 적용하지 못했습니다.", this);
            return;
        }
        node.ability.Apply(network);
    }

    private void Build()
    {
        nodeTemplate.gameObject.SetActive(false);
        foreach (KTH_AugmentNode node in tree.nodes)
        {
            KTH_AugmentNodeView view = Instantiate(nodeTemplate, content);
            view.name = $"Node_{node.displayName}";
            view.Setup(node, Select, pixelSize);
            view.gameObject.SetActive(true);
            views.Add(view);
            if (node.unlockedAtStart && !node.IsEmpty) LevelUp(node);
        }
        PlanReveal();
    }

    /// <summary>시작 노드에서 연결을 따라 퍼지도록 노드마다 나오는 시각을 정한다.</summary>
    private void PlanReveal()
    {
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
                foreach (KTH_AugmentNode node in tree.nodes)
                {
                    if (node.parentIds.Contains(current.id) || current.parentIds.Contains(node.id)) Add(node, earliest);
                }
            }
        }

        foreach (KTH_AugmentNode node in tree.nodes)
        {
            if (node.unlockedAtStart) Add(node, 0f);
        }
        Spread();
        // 시작 노드와 이어지지 않은 노드들
        foreach (KTH_AugmentNode node in tree.nodes)
        {
            Add(node, 0f);
            Spread();
        }
    }

    /// <summary>노드를 하나씩 튀어나오게 하고, 그 사이의 선을 자라게 한다.</summary>
    private void PlayReveal()
    {
        reveal?.Kill();
        revealElapsed = 0f;
        canvasGroup.alpha = 0f;
        // 게임이 멈춰 있어도 재생하고, 닫을 때 되감아야 하므로 끝나도 지우지 않는다.
        reveal = DOTween.Sequence().SetUpdate(true).SetAutoKill(false);
        reveal.Insert(0f, canvasGroup.DOFade(1f, fadeDuration));
        foreach (KTH_AugmentNodeView view in views)
        {
            view.transform.localScale = Vector3.zero;
            reveal.Insert(revealTimes[view.Node.id], view.transform.DOScale(1f, popDuration).SetEase(Ease.OutBack));
        }
        reveal.OnUpdate(() =>
        {
            revealElapsed = reveal.Elapsed();
            lines.SetLines(CreateLines(), pixelSize);
        });
        reveal.OnComplete(() =>
        {
            revealElapsed = float.PositiveInfinity;
            lines.SetLines(CreateLines(), pixelSize);
        });
        reveal.OnRewind(() =>
        {
            if (isClosing) gameObject.SetActive(false);
        });
    }

    private void Select(KTH_AugmentNode node)
    {
        if (isClosing) return;
        selected = node;
        Refresh();
    }

    private void EvolveSelected()
    {
        if (selected != null && !isClosing) TryEvolve(selected);
    }

    private void Refresh()
    {
        foreach (KTH_AugmentNodeView view in views)
        {
            bool isUnlocked = IsUnlocked(view.Node);
            Color ring = view.Node == selected ? selectedColor : StateColor(view.Node);
            Color text = isUnlocked || IsAvailable(view.Node) ? availableColor : Color.Lerp(lockedColor, availableColor, 0.35f);
            view.Show(GetLevel(view.Node), ring, isUnlocked ? unlockedFillColor : nodeFillColor, text);
        }
        lines.SetLines(CreateLines(), pixelSize);
        RefreshDetail();
    }

    private void RefreshDetail()
    {
        bool hasSelection = selected != null;
        nameText.text = hasSelection ? selected.displayName : "노드를 선택하세요";
        if (hasSelection && selected.IsUpgrade) nameText.text += $"   Lv.{GetLevel(selected)}/{selected.MaxLevel}";
        descriptionText.text = hasSelection && !selected.IsEmpty ? selected.description : string.Empty;
        priceGroup.SetActive(hasSelection && !IsMaxLevel(selected));
        evolveButton.gameObject.SetActive(hasSelection && !selected.IsEmpty);
        if (!hasSelection || selected.IsEmpty) return;

        int price = selected.GetPrice(GetLevel(selected));
        bool isMax = IsMaxLevel(selected);
        bool canPay = Nutrition >= price;
        priceText.text = $"영양 {price}";
        evolveButton.interactable = IsAvailable(selected) && canPay;

        if (isMax) evolveButtonText.text = selected.IsUpgrade ? "최대 레벨" : "진화 완료";
        else if (!IsAvailable(selected)) evolveButtonText.text = "잠김";
        else if (!canPay) evolveButtonText.text = "영양 부족";
        else evolveButtonText.text = selected.IsUpgrade ? "업그레이드" : "진화";
    }

    private Color StateColor(KTH_AugmentNode node)
    {
        if (IsUnlocked(node)) return unlockedColor;
        return IsAvailable(node) ? availableColor : lockedColor;
    }

    private List<KTH_AugmentLines.Line> CreateLines()
    {
        var result = new List<KTH_AugmentLines.Line>();
        foreach (KTH_AugmentNode node in tree.nodes)
        {
            foreach (string parentId in node.parentIds)
            {
                KTH_AugmentNode parent = tree.Find(parentId);
                if (parent == null) continue;
                Color color = IsUnlocked(parent) ? StateColor(node) : lockedColor;
                float parentTime = revealTimes[parent.id], nodeTime = revealTimes[node.id];
                float start = Mathf.Max(Mathf.Min(parentTime, nodeTime), Mathf.Max(parentTime, nodeTime) - lineDuration);
                result.Add(new KTH_AugmentLines.Line
                {
                    from = parent.position,
                    to = node.position,
                    color = color,
                    progress = Mathf.Clamp01((revealElapsed - start) / lineDuration),
                    growFromEnd = nodeTime < parentTime // 먼저 나온 노드에서 자란다
                });
            }
        }
        return result;
    }

    /// <summary>노드가 아무리 넓게 퍼져 있어도 영역 안에 모두 보이도록 맞춘다.</summary>
    private void FitContent()
    {
        if (views.Count == 0) return;
        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        foreach (KTH_AugmentNodeView view in views)
        {
            Vector2 half = Vector2.one * (view.Node.size * 0.5f + FitPadding);
            min = Vector2.Min(min, view.Node.position - half);
            max = Vector2.Max(max, view.Node.position + half);
        }
        panZoom.Fit(min, max);
    }
}
