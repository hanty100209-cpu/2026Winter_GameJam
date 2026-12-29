using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>고른 노드 옆에 쫀득하게 튀어나오는 설명창. 상하좌우 중 다른 노드를 가장 적게 가리는 쪽에 나온다.</summary>
public class KTH_AugmentTooltip : MonoBehaviour, IPointerClickHandler
{
    /// <summary>설명창에 보여 줄 내용. 빈 글자인 줄은 숨긴다.</summary>
    public struct Info
    {
        public string name;
        public string description;
        public string now;  // 지금까지 오른 양
        public string next; // 한 단계 올렸을 때의 양. 더 올릴 수 없으면 빈 글
        public string price;
        public bool showCurrencyIcon;
        public bool canBuy;
    }

    [SerializeField] private Text nameText;
    [SerializeField] private GameObject descriptionGroup;
    [SerializeField] private Text descriptionText;
    [Tooltip("지금 양 -> 다음 양. 스킬은 숨긴다")]
    [SerializeField] private GameObject amountGroup;
    [SerializeField] private Text amountText;
    [SerializeField] private Image priceRow;
    [SerializeField] private GameObject currencyIcon;
    [SerializeField] private Text priceText;

    /// <summary>설명에 나오면 색을 입힐 낱말.</summary>
    [Serializable]
    private struct Keyword
    {
        public string word;
        public Color color;
    }

    [Header("모습")]
    [SerializeField] private Keyword[] keywords;
    [Tooltip("살 수 있을 때와 없을 때 가격 글자의 색")]
    [SerializeField] private Color canBuyTextColor = Color.white;
    [SerializeField] private Color cannotBuyTextColor = new Color(1f, 0.12f, 0.28f);
    [SerializeField] private Color canBuyColor = new Color(0.25f, 0.45f, 0.27f);
    [SerializeField] private Color cannotBuyColor = new Color(0.40f, 0.17f, 0.17f);
    [Tooltip("설명 속 숫자의 색")]
    [SerializeField] private Color numberColor = new Color(1f, 0.84f, 0.35f);
    [Tooltip("노드와 설명창 사이의 간격")]
    [SerializeField, Min(0f)] private float gap = 26f;
    [Tooltip("튀어나오는 시간(초)")]
    [SerializeField, Range(0.05f, 1f)] private float popDuration = 0.45f;

    private const string NumberPattern = @"\d+(\.\d+)?%?";
    private Regex highlights;
    private const float ScreenMargin = 20f;
    private const float TopBarHeight = 120f; // 승객과 수분이 나오는 위쪽 줄은 가리지 않는다
    private const float HideDuration = 0.1f;
    private const float DenyDuration = 0.3f;
    private const float PunchDuration = 0.3f;

    private static readonly Vector2[] Sides = { Vector2.right, Vector2.left, Vector2.down, Vector2.up };
    private Vector2 side = Vector2.right;
    private RectTransform box;
    private RectTransform parent;
    private RectTransform target;
    private float denyTime;
    private float punchSide = 1f;

    /// <summary>설명창을 눌렀을 때.</summary>
    public event Action Clicked;

    public bool IsShown => target != null;

    private RectTransform Parent => parent != null ? parent : parent = (RectTransform)Box.parent;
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
        ChooseSide();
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
        nameText.text = info.name;
        descriptionGroup.SetActive(!string.IsNullOrEmpty(info.description));
        descriptionText.text = Highlight(info.description);
        amountGroup.SetActive(!string.IsNullOrEmpty(info.now));
        amountText.text = string.IsNullOrEmpty(info.next) ? Paint(info.now, numberColor) : $"{info.now}  ->  {Paint(info.next, numberColor)}";
        priceRow.gameObject.SetActive(!string.IsNullOrEmpty(info.price));
        priceRow.color = info.canBuy ? canBuyColor : cannotBuyColor;
        currencyIcon.SetActive(info.showCurrencyIcon);
        priceText.text = info.price;
        priceText.color = info.canBuy ? canBuyTextColor : cannotBuyTextColor;
        LayoutRebuilder.ForceRebuildLayoutImmediate(Box);
    }

    /// <summary>숫자와 정해 둔 낱말에 색을 입힌다.</summary>
    private string Highlight(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        if (highlights == null)
        {
            // "잔가지" 속의 "가지"만 칠해지지 않도록 긴 낱말부터 찾는다.
            var words = new List<string>();
            foreach (Keyword keyword in keywords) words.Add(Regex.Escape(keyword.word));
            words.Sort((a, b) => b.Length.CompareTo(a.Length));
            words.Add(NumberPattern);
            highlights = new Regex(string.Join("|", words));
        }
        return highlights.Replace(text, match =>
        {
            foreach (Keyword keyword in keywords)
            {
                if (keyword.word == match.Value) return Paint(match.Value, keyword.color);
            }
            return Paint(match.Value, numberColor);
        });
    }

    private static string Paint(string text, Color color) => $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{text}</color>";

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
        Prepare(amountText, "0123456789.% ->가닥초");
        Prepare(priceText, "0123456789 / 잠김 최대 레벨 진화 완료");
    }

    public static void Prepare(Text text, string characters)
    {
        if (text.font == null || !text.font.dynamic) return;
        int size = Mathf.RoundToInt(text.fontSize * text.pixelsPerUnit); // 화면 해상도에 맞춰 실제로 그려지는 크기
        text.font.RequestCharactersInTexture(characters, size, text.fontStyle);
    }

    /// <summary>다른 노드를 가장 적게 가리는 쪽을 고른다.</summary>
    private void ChooseSide()
    {
        float best = float.MaxValue;
        foreach (Vector2 candidate in Sides)
        {
            Rect place = GetPlace(candidate);
            float hidden = Overlap(place, GetNodeRect(target)) * 10f; // 고른 노드는 되도록 가리지 않는다
            foreach (Transform other in target.parent)
            {
                if (other != target && other.gameObject.activeSelf && other.TryGetComponent(out KTH_AugmentNodeView _)) hidden += Overlap(place, GetNodeRect((RectTransform)other));
            }
            if (hidden >= best) continue;
            best = hidden;
            side = candidate;
        }
    }

    private static float Overlap(Rect a, Rect b)
    {
        float width = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), height = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
        return width > 0f && height > 0f ? width * height : 0f;
    }

    /// <summary>설명창과 같은 좌표로 본 노드 자리. 노드가 튀며 커졌다 작아져도 흔들리지 않도록 원래 크기로 계산한다.</summary>
    private Rect GetNodeRect(RectTransform node)
    {
        Vector3 half = node.rect.size * 0.5f;
        Vector2 min = Parent.InverseTransformPoint(node.parent.TransformPoint(node.localPosition - half));
        Vector2 max = Parent.InverseTransformPoint(node.parent.TransformPoint(node.localPosition + half));
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    /// <summary>노드의 toSide 쪽에 놓은 설명창 자리. 화면 밖으로는 나가지 않는다.</summary>
    private Rect GetPlace(Vector2 toSide)
    {
        Rect node = GetNodeRect(target), area = Parent.rect;
        area.yMax -= TopBarHeight;
        Vector2 size = Box.rect.size;
        Vector2 center = node.center + toSide * ((node.size + size) * 0.5f + Vector2.one * gap);
        Vector2 limit = Vector2.Max(Vector2.zero, (area.size - size) * 0.5f - Vector2.one * ScreenMargin);
        center = Vector2.Max(area.center - limit, Vector2.Min(area.center + limit, center));
        return new Rect(center - size * 0.5f, size);
    }

    /// <summary>확대하거나 끌어도 노드를 따라다닌다.</summary>
    private void Follow()
    {
        if (target == null) return;
        denyTime = Mathf.Max(0f, denyTime - Time.unscaledDeltaTime);
        float shake = Mathf.Sin(denyTime * 50f) * 14f * (denyTime / DenyDuration);
        // 노드에 붙은 쪽에서 튀어나오도록 중심점을 노드 쪽에 둔다.
        Rect place = GetPlace(side);
        Box.pivot = Vector2.one * 0.5f - side * 0.5f;
        Vector2 position = place.center - side * place.size * 0.5f;
        Box.localPosition = new Vector3(position.x + shake, position.y, 0f);
    }
}
