using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>고른 노드 바로 위에 쫀득하게 튀어나오는 설명창. 위쪽 자리가 모자라면 노드 아래에 나온다.</summary>
public class KTH_AugmentTooltip : MonoBehaviour, IPointerClickHandler
{
    /// <summary>설명창에 보여 줄 내용. 빈 글자인 줄은 숨긴다.</summary>
    public struct Info
    {
        public Sprite icon;
        public string name;
        public string description;
        public string level;
        public string price;
        public bool showCurrencyIcon;
        public bool canBuy;
    }

    [SerializeField] private Image icon;
    [SerializeField] private Text nameText;
    [SerializeField] private GameObject descriptionGroup;
    [SerializeField] private Text descriptionText;
    [SerializeField] private GameObject levelGroup;
    [SerializeField] private Text levelText;
    [SerializeField] private Image priceRow;
    [SerializeField] private GameObject currencyIcon;
    [SerializeField] private Text priceText;

    [Header("모습")]
    [SerializeField] private Color canBuyColor = new Color(0.25f, 0.45f, 0.27f);
    [SerializeField] private Color cannotBuyColor = new Color(0.40f, 0.17f, 0.17f);
    [Tooltip("노드와 설명창 사이의 간격")]
    [SerializeField, Min(0f)] private float gap = 14f;
    [Tooltip("튀어나오는 시간(초)")]
    [SerializeField, Range(0.05f, 1f)] private float popDuration = 0.45f;

    private const float ScreenMargin = 20f;
    private const float HideDuration = 0.1f;
    private const float DenyDuration = 0.3f;
    private const float PunchDuration = 0.3f;

    private RectTransform box;
    private RectTransform parent;
    private RectTransform target;
    private float denyTime;
    private float punchSide = 1f;

    /// <summary>설명창을 눌렀을 때.</summary>
    public event Action Clicked;

    public bool IsShown => target != null;

    private RectTransform Box => box != null ? box : box = (RectTransform)transform;

    private void LateUpdate() => Follow();

    private void OnDisable()
    {
        Box.DOKill();
        target = null;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && IsShown) Clicked?.Invoke();
    }

    /// <summary>노드 위에 설명창을 띄운다.</summary>
    public void Show(RectTransform node, Info info)
    {
        gameObject.SetActive(true);
        target = node;
        denyTime = 0f;
        SetInfo(info);
        Follow();

        // 납작하고 작은 상태에서 늘어나며 출렁인다. 게임이 멈춰 있어도 움직인다.
        Box.DOKill();
        Box.localRotation = Quaternion.identity;
        Box.localScale = new Vector3(0.6f, 0.2f, 1f);
        Box.DOScaleX(1f, popDuration).SetEase(Ease.OutElastic, 1f, 0.45f).SetUpdate(true);
        Box.DOScaleY(1f, popDuration * 0.7f).SetEase(Ease.OutBack, 2.5f).SetUpdate(true);
    }

    public void SetInfo(Info info)
    {
        icon.gameObject.SetActive(info.icon != null);
        icon.sprite = info.icon;
        nameText.text = info.name;
        descriptionGroup.SetActive(!string.IsNullOrEmpty(info.description));
        descriptionText.text = info.description;
        levelGroup.SetActive(!string.IsNullOrEmpty(info.level));
        levelText.text = info.level;
        priceRow.gameObject.SetActive(!string.IsNullOrEmpty(info.price));
        priceRow.color = info.canBuy ? canBuyColor : cannotBuyColor;
        currencyIcon.SetActive(info.showCurrencyIcon);
        priceText.text = info.price;
        LayoutRebuilder.ForceRebuildLayoutImmediate(Box);
    }

    public void Hide()
    {
        if (!IsShown) return;
        target = null;
        Box.DOKill();
        Box.DOScale(new Vector3(0.7f, 0f, 1f), HideDuration).SetEase(Ease.InQuad).SetUpdate(true)
            .OnComplete(() => gameObject.SetActive(false));
    }

    /// <summary>강화될 때마다 기우뚱하며 튄다. strength는 0~1이다.</summary>
    public void Punch(float strength)
    {
        if (!IsShown) return;
        Box.DOKill();
        Box.localRotation = Quaternion.identity;
        Box.localScale = Vector3.one;
        punchSide = -punchSide; // 번갈아 기울어야 연달아 눌러도 눈에 띈다
        Box.DOPunchRotation(Vector3.forward * (punchSide * Mathf.Lerp(4f, 9f, strength)), PunchDuration, 7, 0.6f).SetUpdate(true);
        Box.DOPunchScale(Vector3.one * Mathf.Lerp(0.05f, 0.14f, strength), PunchDuration, 5, 0.5f).SetUpdate(true);
    }

    /// <summary>살 수 없다고 좌우로 흔든다.</summary>
    public void Deny() => denyTime = DenyDuration;

    /// <summary>처음 보는 글자가 나올 때 끊기지 않도록 폰트에 미리 만들어 둔다. 켜져 있을 때 불러야 한다.</summary>
    public void PrepareGlyphs(string names, string descriptions)
    {
        Prepare(nameText, names);
        Prepare(descriptionText, descriptions);
        Prepare(levelText, "Lv. /0123456789");
        Prepare(priceText, "0123456789 / 잠김 최대 레벨 진화 완료");
    }

    public static void Prepare(Text text, string characters)
    {
        if (text.font == null || !text.font.dynamic) return;
        int size = Mathf.RoundToInt(text.fontSize * text.pixelsPerUnit); // 화면 해상도에 맞춰 실제로 그려지는 크기
        text.font.RequestCharactersInTexture(characters, size, text.fontStyle);
    }

    /// <summary>확대하거나 끌어도 노드를 따라다닌다. 화면 밖으로는 나가지 않는다.</summary>
    private void Follow()
    {
        if (target == null) return;
        if (parent == null) parent = (RectTransform)Box.parent;
        // 노드가 튀며 커졌다 작아져도 흔들리지 않도록 원래 크기로 계산한다.
        Vector3 half = target.rect.size * 0.5f;
        Vector2 min = parent.InverseTransformPoint(target.parent.TransformPoint(target.localPosition - half));
        Vector2 max = parent.InverseTransformPoint(target.parent.TransformPoint(target.localPosition + half));
        Rect area = parent.rect;
        Vector2 size = Box.rect.size;

        bool isAbove = max.y + gap + size.y <= area.yMax - ScreenMargin;
        Box.pivot = new Vector2(0.5f, isAbove ? 0f : 1f);
        float limit = Mathf.Max(0f, area.width * 0.5f - size.x * 0.5f - ScreenMargin);
        float x = Mathf.Clamp((min.x + max.x) * 0.5f, area.center.x - limit, area.center.x + limit);

        denyTime = Mathf.Max(0f, denyTime - Time.unscaledDeltaTime);
        x += Mathf.Sin(denyTime * 50f) * 14f * (denyTime / DenyDuration);
        Box.localPosition = new Vector3(x, isAbove ? max.y + gap : min.y - gap, 0f);
    }
}
