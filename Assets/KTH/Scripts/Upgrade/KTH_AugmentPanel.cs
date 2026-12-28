using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>증강 창. 트리 데이터로 노드를 배치하고, 선택과 진화를 처리한다.</summary>
public class KTH_AugmentPanel : MonoBehaviour
{
    [SerializeField] private KTH_AugmentTree tree;
    [Tooltip("비어 있으면 씬에서 찾는다")]
    [SerializeField] private KTH_MyceliumNetwork network;

    [Header("노드 영역")]
    [SerializeField] private RectTransform viewport;
    [SerializeField] private RectTransform content;
    [SerializeField] private KTH_AugmentLines lines;
    [Tooltip("꺼 둔 견본. 노드마다 복제한다")]
    [SerializeField] private KTH_AugmentNodeView nodeTemplate;

    [Header("노드 정보")]
    [SerializeField] private Text nameText;
    [SerializeField] private Text descriptionText;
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

    private const float FitPadding = 65f;

    private readonly List<KTH_AugmentNodeView> views = new List<KTH_AugmentNodeView>();
    private readonly Dictionary<string, int> levels = new Dictionary<string, int>();
    private KTH_AugmentNode selected;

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
        if (KTH_CurrencyManager.Instance != null) KTH_CurrencyManager.Instance.Changed += OnCurrencyChanged;
        FitContent();
        Refresh();
    }

    private void OnDisable()
    {
        if (KTH_CurrencyManager.Instance != null) KTH_CurrencyManager.Instance.Changed -= OnCurrencyChanged;
    }

    private void OnCurrencyChanged(KTH_Currency currency, int value) => RefreshDetail();

    private void OnRectTransformDimensionsChange()
    {
        if (views.Count > 0) FitContent();
    }

    /// <summary>노드의 현재 레벨. 아직 안 열었으면 0.</summary>
    public int GetLevel(KTH_AugmentNode node) => levels.GetValueOrDefault(node.id);
    public bool IsUnlocked(KTH_AugmentNode node) => GetLevel(node) > 0;
    public bool IsMaxLevel(KTH_AugmentNode node) => GetLevel(node) >= node.MaxLevel;

    /// <summary>레벨을 더 올릴 수 있는지. 처음 열 때는 부모가 없거나 부모 중 하나라도 열려 있어야 한다.</summary>
    public bool IsAvailable(KTH_AugmentNode node)
    {
        if (IsMaxLevel(node)) return false;
        return IsUnlocked(node) || node.parentIds.Count == 0 || node.parentIds.Exists(levels.ContainsKey);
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
            if (node.unlockedAtStart) LevelUp(node);
        }
    }

    private void Select(KTH_AugmentNode node)
    {
        selected = node;
        Refresh();
    }

    private void EvolveSelected()
    {
        if (selected != null) TryEvolve(selected);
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
        descriptionText.text = hasSelection ? selected.description : string.Empty;
        priceText.text = string.Empty;
        evolveButton.gameObject.SetActive(hasSelection);
        if (!hasSelection) return;

        int price = selected.GetPrice(GetLevel(selected));
        bool isMax = IsMaxLevel(selected);
        bool canPay = Nutrition >= price;
        if (!isMax) priceText.text = $"영양 {price}";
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
                result.Add(new KTH_AugmentLines.Line { from = parent.position, to = node.position, color = color });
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
        Vector2 treeSize = max - min;
        Vector2 space = viewport.rect.size;
        float scale = Mathf.Min(1f, space.x / treeSize.x, space.y / treeSize.y);
        content.localScale = Vector3.one * scale;
        content.anchoredPosition = -(min + max) * 0.5f * scale;
    }
}
