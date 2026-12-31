using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 이벤트가 일어났을 때 화면 위쪽에 뜨는 큰 글자와, 화면 전체에 덮는 색.
/// 처음 부를 때 스스로 만들어지므로 씬에 놓지 않아도 된다. 글꼴은 균사의 혼잣말(JunHint)과 같다. 클릭을 막지 않는다.
/// </summary>
public class KTH_EventBanner : MonoBehaviour
{
    private const int SortingOrder = 40;      // HUD보다 위, 장면 전환 화면보다 아래
    private const int TintOrder = -80;        // 성에(-90)보다 위, HUD보다 뒤
    private const float ShowTime = 2.2f;
    private const float FadeTime = 0.3f;

    private static KTH_EventBanner instance;

    private CanvasGroup group;
    private Text title, detail;
    private Image tint;
    private Sequence showing;

    private static KTH_EventBanner Instance => instance != null ? instance : instance = Create();

    /// <summary>큰 글자 한 줄과 작은 설명 한 줄을 띄운다. 앞서 뜬 것이 있으면 바꾼다.</summary>
    public static void Show(string titleText, string detailText, Color color, float scale = 1f)
    {
        KTH_EventBanner banner = Instance;
        banner.title.text = titleText;
        banner.title.color = color;
        banner.detail.text = detailText;
        banner.showing?.Kill();
        RectTransform rect = banner.title.rectTransform;
        rect.localScale = Vector3.one * (scale * 1.7f);
        rect.localRotation = Quaternion.Euler(0f, 0f, -2f);
        banner.group.alpha = 0f;
        banner.showing = DOTween.Sequence().SetUpdate(true).SetLink(banner.gameObject)
            .Join(banner.group.DOFade(1f, 0.1f))
            .Join(rect.DOScale(scale, 0.28f).SetEase(Ease.OutBack))
            .Append(rect.DOShakeAnchorPos(0.25f, 9f * scale, 24))
            .Insert(ShowTime, banner.group.DOFade(0f, FadeTime));
    }

    /// <summary>화면을 color로 물들인다. HUD는 물들지 않는다. seconds에 걸쳐 바뀐다.</summary>
    public static void Tint(Color color, float seconds)
    {
        Image image = Instance.tint;
        image.DOKill();
        image.enabled = true;
        image.DOColor(color, seconds).SetUpdate(true).SetLink(image.gameObject).OnComplete(() => image.enabled = image.color.a > 0f);
    }

    /// <summary>화면이 color로 번쩍였다가 돌아온다.</summary>
    public static void Flash(Color color, float seconds)
    {
        Image image = Instance.tint;
        image.DOKill();
        image.color = color;
        Tint(new Color(color.r, color.g, color.b, 0f), seconds);
    }

    private static KTH_EventBanner Create()
    {
        var banner = new GameObject(nameof(KTH_EventBanner)).AddComponent<KTH_EventBanner>();
        banner.Build();
        return banner;
    }

    private void Build()
    {
        tint = CreateCanvas("Tint", TintOrder).gameObject.AddComponent<Image>();
        tint.raycastTarget = false;
        tint.color = Color.clear;
        tint.enabled = false;

        RectTransform root = CreateCanvas("Text", SortingOrder);
        group = root.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = group.interactable = false;
        group.alpha = 0f;
        Font font = Resources.Load<JunHint>("JunHint").GetComponentInChildren<Text>(true).font;
        title = CreateLabel(root, font, 84, 250f);
        detail = CreateLabel(root, font, 36, 168f);
    }

    private RectTransform CreateCanvas(string canvasName, int order)
    {
        var holder = new GameObject(canvasName, typeof(Canvas), typeof(CanvasScaler));
        holder.transform.SetParent(transform, false);
        var canvas = holder.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        var scaler = holder.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        return (RectTransform)holder.transform;
    }

    private static Text CreateLabel(Transform parent, Font font, int size, float height)
    {
        var label = new GameObject("Label", typeof(RectTransform)).AddComponent<Text>();
        label.transform.SetParent(parent, false);
        label.font = font;
        label.fontSize = size;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        label.rectTransform.sizeDelta = new Vector2(1600f, size * 1.4f);
        label.rectTransform.anchoredPosition = new Vector2(0f, height);
        var outline = label.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.04f, 0.07f, 0.08f, 0.9f);
        outline.effectDistance = new Vector2(3f, -3f);
        return label;
    }
}
