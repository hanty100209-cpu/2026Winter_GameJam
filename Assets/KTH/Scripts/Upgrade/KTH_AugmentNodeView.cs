using System;
using DG.Tweening;
using JCY;
using UnityEngine;
using UnityEngine.UI;

/// <summary>증강 창에 보이는 노드 버튼 하나. 업그레이드 노드는 레벨만큼 액체가 차오른다.</summary>
public class KTH_AugmentNodeView : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image ring;
    [SerializeField] private Image fill;
    [SerializeField] private Image icon;
    [Tooltip("테두리의 빛과 솜털")]
    [SerializeField] private JunSporeSkin skin;

    [Header("레벨만큼 차오르는 액체")]
    [Tooltip("물결의 높이, 개수, 빠르기와 수면 색은 이 머티리얼에서 바꾼다")]
    [SerializeField] private Material liquidMaterial;
    [Tooltip("레벨이 올랐을 때 차오르는 시간(초)"), Range(0.05f, 3f)]
    [SerializeField] private float fillDuration = 0.9f;
    [Tooltip("차오르는 동안 물결이 얼마나 더 출렁이는지. 0이면 평소와 같다"), Range(0f, 4f)]
    [SerializeField] private float splash = 1f;

    private static readonly int FillId = Shader.PropertyToID("_Fill");
    private static readonly int WaveHeightId = Shader.PropertyToID("_WaveHeight");
    private static readonly int PixelCountId = Shader.PropertyToID("_PixelCount");
    private static readonly int UnscaledTimeId = Shader.PropertyToID("_UnscaledTime");
    private static readonly int LiquidColorId = Shader.PropertyToID("_LiquidColor");
    private static readonly int EmptyColorId = Shader.PropertyToID("_EmptyColor");

    private const float CharacterDot = 7f; // 가운데 캐릭터의 도트 하나 크기
    private const float SpecialSize = 150f; // 이보다 큰 노드는 화려하게 꾸민다
    /// <summary>가장 비싼 스킬처럼 크게 놓은 노드인지.</summary>
    public static bool IsSpecial(KTH_AugmentNode node) => node.size >= SpecialSize && !IsCharacter(node);
    /// <summary>우리 캐릭터로 보여 줄 한가운데 노드인지. 처음부터 열려 있든 직접 열게 해 두었든 같다.</summary>
    public static bool IsCharacter(KTH_AugmentNode node) => node.icon != null && (node.unlockedAtStart || node.parentIds.Count == 0);

    private Material liquid; // 노드마다 높이가 달라서 따로 복제한다. 업그레이드 노드가 아니면 null
    private Tween filling;
    private float waveHeight;
    private int shownLevel = -1;

    public KTH_AugmentNode Node { get; private set; }
    /// <summary>노드의 그림. 가운데 노드에서는 우리 캐릭터다.</summary>
    public RectTransform Icon => icon.rectTransform;
    /// <summary>꾹 누르기. 되풀이할 일은 증강 창이 정한다.</summary>
    public HoldButton_JCY Hold { get; private set; }
    /// <summary>도트 칸에 맞춘 제자리.</summary>
    public Vector2 Home { get; private set; }

    public void Setup(KTH_AugmentNode node, Action<KTH_AugmentNode> onClick, float pixelSize)
    {
        Node = node;
        var rect = (RectTransform)transform;

        // 크기와 위치를 도트 칸에 맞춘다.
        int diameter = Mathf.Max(5, Mathf.RoundToInt(node.size / pixelSize));
        float snappedSize = diameter * pixelSize;
        Vector2 corner = node.position - Vector2.one * (snappedSize * 0.5f);
        corner = new Vector2(Mathf.Round(corner.x / pixelSize), Mathf.Round(corner.y / pixelSize)) * pixelSize;
        Home = corner + Vector2.one * (snappedSize * 0.5f);
        rect.anchoredPosition = Home;
        rect.sizeDelta = Vector2.one * snappedSize;
        ring.sprite = KTH_PixelDisc.GetRing(diameter);
        fill.sprite = KTH_PixelDisc.GetFill(diameter);
        fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
        if (node.IsUpgrade && liquidMaterial != null) CreateLiquid(diameter);

        icon.sprite = node.icon;
        icon.enabled = node.icon != null && !node.IsEmpty;
        bool isSpecial = IsSpecial(node);
        // 아이콘의 도트 하나가 노드의 도트와 같은 크기가 되게 한다. 진화 노드와 큰 노드는 조금 키운다.
        if (icon.enabled) icon.rectTransform.sizeDelta = node.icon.rect.size * (pixelSize * (node.size >= SpecialSize ? 1.5f : node.IsUpgrade ? 1f : 1.25f));
        skin.Setup(node.id.GetHashCode(), pixelSize, diameter, node.IsUpgrade, isSpecial);
        if (IsCharacter(node)) ShowCharacter();
        Hold = button.gameObject.AddComponent<HoldButton_JCY>();
        button.onClick.AddListener(() =>
        {
            if (!Hold.WasHeld) onClick(node); // 꾹 눌러 강화한 뒤 손을 떼는 것은 클릭이 아니다
        });
    }

    /// <summary>시작 노드는 둥근 포자 대신 캐릭터만 보여 준다.</summary>
    private void ShowCharacter()
    {
        ring.enabled = fill.enabled = skin.enabled = false;
        icon.rectTransform.sizeDelta = Node.icon.rect.size * CharacterDot;
        icon.raycastTarget = true; // 테두리 대신 그림을 눌러 고른다
    }

    public void Show(int level, bool isUnlocked, JunNodeState state, bool isSelected, Color ringColor, Color unlockedFillColor, Color emptyFillColor)
    {
        ring.color = state == JunNodeState.CannotBuy ? ringColor * new Color(0.75f, 0.75f, 0.75f) : ringColor;
        bool isDim = state == JunNodeState.Locked || (state == JunNodeState.CannotBuy && !isUnlocked);
        icon.color = isDim ? new Color(0.42f, 0.45f, 0.48f) : Color.white;
        skin.Show(state, ringColor, isSelected);
        if (liquid == null)
        {
            fill.color = isUnlocked ? unlockedFillColor : emptyFillColor;
            return;
        }
        liquid.SetColor(LiquidColorId, unlockedFillColor);
        liquid.SetColor(EmptyColorId, emptyFillColor);
        FillTo(level);
    }

    private void Update()
    {
        // 창이 떠 있으면 게임이 멈춰서 셰이더의 시간도 멈추므로, 멈추지 않는 시간을 넣어 준다.
        // 노드마다 물결이 똑같이 움직이지 않도록 위치에 따라 어긋나게 한다.
        if (liquid != null) liquid.SetFloat(UnscaledTimeId, Time.unscaledTime + Home.x * 0.013f + Home.y * 0.007f);
    }

    private void OnDisable() => filling?.Complete();

    private void OnDestroy()
    {
        filling?.Kill();
        if (liquid != null) Destroy(liquid);
    }

    private void CreateLiquid(int diameter)
    {
        liquid = new Material(liquidMaterial);
        waveHeight = liquid.GetFloat(WaveHeightId);
        liquid.SetFloat(PixelCountId, diameter);
        fill.material = liquid;
        fill.color = Color.white; // 색은 머티리얼이 정한다
    }

    /// <summary>레벨에 맞는 높이로 채운다. 보이는 동안 레벨이 바뀌면 출렁이며 차오른다.</summary>
    private void FillTo(int level)
    {
        if (level == shownLevel) return;
        bool isFirst = shownLevel < 0;
        shownLevel = level;
        filling?.Kill();
        float target = (float)level / Node.MaxLevel;
        if (isFirst || !isActiveAndEnabled)
        {
            SetLiquid(target, 0f);
            return;
        }
        float start = liquid.GetFloat(FillId);
        filling = DOVirtual.Float(0f, 1f, fillDuration, t =>
        {
            SetLiquid(Mathf.Lerp(start, target, DOVirtual.EasedValue(0f, 1f, t, Ease.OutCubic)), Mathf.Sin(t * Mathf.PI));
        }).SetEase(Ease.Linear).SetUpdate(true);
    }

    private void SetLiquid(float amount, float splashAmount)
    {
        liquid.SetFloat(FillId, amount);
        liquid.SetFloat(WaveHeightId, waveHeight * (1f + splash * splashAmount));
    }
}
