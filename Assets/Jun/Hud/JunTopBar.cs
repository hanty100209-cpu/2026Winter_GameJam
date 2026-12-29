using DG.Tweening;
using JCY;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 화면 위쪽 한 줄. 왼쪽에 남은 승객, 가운데에 수분 막대와 영양, 오른쪽에 도감과 설정 버튼이 있다.
/// 노드 창이 열리면 수분 막대가 사라지고 영양이 한가운데로 온다.
/// 값은 GameHud_HTY가 넣는다. 그림은 각 Image의 Source Image를 바꾸면 된다.
/// </summary>
public class JunTopBar : MonoBehaviour
{
    [SerializeField] private Text survivors;
    [Tooltip("MoistureGauge 머티리얼을 쓰는 막대. 모양과 색은 그 머티리얼에서 바꾼다")]
    [SerializeField] private Image moistureBar;
    [SerializeField] private Image moistureIcon;
    [SerializeField] private Text nutrition;
    [SerializeField] private Image nutritionIcon;
    [SerializeField] private Button bookButton;
    [SerializeField] private Button settingsButton;
    [Tooltip("하루가 끝나고 노드 창이 열렸을 때만 보인다")]
    [SerializeField] private Button nextDayButton;

    [Tooltip("노드 창에서 위아래 가장자리를 어둡게 묻는 그늘")]
    [SerializeField] private JunEdgeShade edgeShade;

    [Header("노드 창에서의 영양")]
    [Tooltip("영양이 가운데로 오는 시간 (초)")]
    [SerializeField, Min(0.01f)] private float centerTime = 0.55f;
    [Tooltip("영양을 쓸 때 숫자가 내려가는 시간 (초)")]
    [SerializeField, Min(0.01f)] private float spendTime = 0.35f;
    [Tooltip("영양을 쓸 때 떨어지는 숫자의 색")]
    [SerializeField] private Color spendColor = new Color(1f, 0.36f, 0.28f);

    private const float IconGap = 6f;
    private static readonly int FillId = Shader.PropertyToID("_Fill");

    private KillMark_JCY killMark;
    private Material moistureMaterial;
    private bool isNodeWindow;
    private float centered; // 영양이 가운데로 온 정도 (0~1)
    private float textWidth;
    private Vector2 textHome, iconHome;
    private Color nutritionColor;
    private int amount, shownAmount;
    private Tween moving, rolling, flashing;

    /// <summary>남은 승객 옆에 뜨는 킬 표시.</summary>
    public KillMark_JCY KillMark => killMark != null ? killMark : killMark = KillMark_JCY.Create(survivors);

    public Button BookButton => bookButton;
    public Button SettingsButton => settingsButton;
    public Button NextDayButton => nextDayButton;

    private void Awake()
    {
        textHome = nutrition.rectTransform.anchoredPosition;
        iconHome = nutritionIcon.rectTransform.anchoredPosition;
        nutritionColor = nutrition.color;
        edgeShade.canvasRenderer.SetAlpha(0f);
    }

    public void SetSurvivors(int value) => survivors.text = value.ToString();

    /// <summary>영양을 보여 준다. 노드 창에서 줄어들면 쓰는 연출을 한다.</summary>
    public void SetNutrition(int value)
    {
        int spent = amount - value;
        amount = value;
        rolling?.Kill();
        if (!isNodeWindow || spent <= 0)
        {
            ShowAmount(value);
            return;
        }
        rolling = DOVirtual.Int(shownAmount, value, spendTime, ShowAmount).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(gameObject);
        PlaySpend(spent);
    }

    private void ShowAmount(int value)
    {
        shownAmount = value;
        nutrition.text = value.ToString();
    }

    /// <summary>숫자와 아이콘이 번쩍이며 튀고, 쓴 만큼이 아래로 떨어지고, 아이콘 모양의 빛이 퍼진다.</summary>
    private void PlaySpend(int spent)
    {
        flashing?.Complete();
        Transform number = nutrition.transform, icon = nutritionIcon.transform;
        flashing = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
            .Join(number.DOPunchScale(Vector3.one * 0.16f, 0.35f, 7, 0.6f))
            .Join(icon.DOPunchScale(Vector3.one * 0.25f, 0.35f, 7, 0.6f))
            .Join(icon.DOPunchRotation(Vector3.forward * 16f, 0.35f, 9))
            .Join(DOVirtual.Color(Color.white, nutritionColor, 0.4f, color => nutrition.color = nutritionIcon.color = color));

        Text drop = Instantiate(nutrition, nutrition.transform.parent);
        drop.name = "Spent";
        drop.raycastTarget = false;
        drop.transform.localScale = Vector3.one * 0.85f;
        drop.text = $"-{spent}";
        drop.color = spendColor;
        RectTransform dropRect = drop.rectTransform;
        dropRect.anchoredPosition += Vector2.down * 44f;
        DOTween.Sequence().SetUpdate(true).SetLink(drop.gameObject)
            .Join(dropRect.DOAnchorPosY(dropRect.anchoredPosition.y - 56f, 0.8f).SetEase(Ease.OutCubic))
            .Insert(0.35f, drop.DOFade(0f, 0.45f))
            .OnComplete(() => Destroy(drop.gameObject));

        Image wave = Instantiate(nutritionIcon, nutritionIcon.transform.parent);
        wave.name = "SpentLight";
        wave.raycastTarget = false;
        wave.transform.localScale = Vector3.one;
        wave.transform.localRotation = Quaternion.identity;
        wave.color = new Color(nutritionColor.r, nutritionColor.g, nutritionColor.b, 0.7f);
        DOTween.Sequence().SetUpdate(true).SetLink(wave.gameObject)
            .Join(wave.transform.DOScale(2.1f, 0.45f).SetEase(Ease.OutCubic))
            .Join(wave.DOFade(0f, 0.45f))
            .OnComplete(() => Destroy(wave.gameObject));
    }

    /// <summary>수분 막대를 채운다. 1이면 가득 차고, 줄면 오른쪽 칸부터 꺼진다.</summary>
    public void SetMoisture(float ratio)
    {
        // 머티리얼 에셋이 바뀌지 않도록 복사본에 값을 넣는다.
        if (moistureMaterial == null)
        {
            moistureMaterial = new Material(moistureBar.material);
            moistureBar.material = moistureMaterial;
        }
        moistureMaterial.SetFloat(FillId, Mathf.Clamp01(ratio));
    }

    private void OnDestroy() => Destroy(moistureMaterial);

    /// <summary>노드 창이 열려 있는 동안 도감, 설정, 수분 막대를 숨기고 영양을 가운데로 옮긴다.</summary>
    public void SetNodeWindow(bool open)
    {
        isNodeWindow = open;
        bookButton.gameObject.SetActive(!open);
        settingsButton.gameObject.SetActive(!open);
        moistureBar.CrossFadeAlpha(open ? 0f : 1f, 0.25f, true);
        moistureIcon.CrossFadeAlpha(open ? 0f : 1f, 0.25f, true);
        edgeShade.CrossFadeAlpha(open ? 1f : 0f, 0.25f, true);
        moving?.Kill();
        moving = DOTween.To(() => centered, value => centered = value, open ? 1f : 0f, centerTime)
            .SetEase(Ease.InOutCubic).SetUpdate(true).SetLink(gameObject);
    }

    private void LateUpdate()
    {
        // 아이콘과 숫자를 합친 폭의 가운데가 화면 가운데에 오게 한다. 자릿수가 바뀌면 부드럽게 따라간다.
        textWidth = Mathf.Lerp(nutrition.preferredWidth, textWidth, Mathf.Exp(-14f * Time.unscaledDeltaTime));
        RectTransform text = nutrition.rectTransform, icon = nutritionIcon.rectTransform;
        float iconWidth = icon.rect.width;
        float left = -(iconWidth + IconGap + textWidth) * 0.5f;
        var iconCenter = new Vector2(left + iconWidth * 0.5f, iconHome.y);
        var textCenter = new Vector2(left + iconWidth + IconGap + text.rect.width * 0.5f, textHome.y);
        icon.anchoredPosition = Vector2.Lerp(iconHome, iconCenter, centered);
        text.anchoredPosition = Vector2.Lerp(textHome, textCenter, centered);
    }
}
