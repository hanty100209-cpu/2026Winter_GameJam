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
    [SerializeField] private Text survivorsLabel;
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

    [Header("영양을 얻을 때")]
    [Tooltip("숫자가 올라가는 시간 (초)")]
    [SerializeField, Min(0.01f)] private float gainTime = 0.45f;
    [Tooltip("숫자가 통 튀어 오르는 높이")]
    [SerializeField, Min(0f)] private float gainHop = 14f;

    [Header("승객이 죽을 때")]
    [Tooltip("남은 승객이 화면 가운데로 올 때의 크기 (배)")]
    [SerializeField, Min(1f)] private float killScale = 2.6f;
    [Tooltip("가운데로 오고 돌아가는 시간 (초)")]
    [SerializeField, Min(0.01f)] private float killMoveTime = 0.3f;
    [Tooltip("그동안 뒤가 어두워지는 정도")]
    [SerializeField, Range(0f, 1f)] private float killShade = 0.6f;

    // 묶음 안에서 "남은 승객", 숫자, 해골을 합친 것의 가운데
    private static readonly Vector2 SurvivorsCenter = new Vector2(130f, -72f);

    private const int LoadFrames = 5; // 저장한 영양이 들어오는 처음 몇 프레임은 얻은 것으로 치지 않는다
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
    private int bornFrame;
    private float hop;           // 숫자와 아이콘이 지금 떠 있는 높이
    private Text gainLabel;      // 떠 있는 '+N'. 연달아 얻으면 여기에 더한다
    private int gainSum;
    private Color moistureColor;
    private bool isDry;
    private Tween drying;
    private RectTransform survivorsGroup; // 글자, 숫자, 킬 표시를 함께 옮긴다
    private Image survivorsShade;
    private float survivorsFocus;         // 가운데로 온 정도 (0~1)

    /// <summary>남은 승객 옆에 뜨는 킬 표시.</summary>
    public KillMark_JCY KillMark => killMark != null ? killMark : killMark = KillMark_JCY.Create(survivors);

    /// <summary>승객이 죽는 연출이 나오거나 제자리로 돌아가는 중인지.</summary>
    public bool IsKilling => survivorsFocus > 0f || IsKillMarkShown;
    private bool IsKillMarkShown => killMark != null && killMark.gameObject.activeSelf;

    public Button BookButton => bookButton;
    public Button SettingsButton => settingsButton;
    public Button NextDayButton => nextDayButton;

    private void Awake()
    {
        textHome = nutrition.rectTransform.anchoredPosition;
        iconHome = nutritionIcon.rectTransform.anchoredPosition;
        nutritionColor = nutrition.color;
        moistureColor = moistureIcon.color;
        bornFrame = Time.frameCount;
        edgeShade.canvasRenderer.SetAlpha(0f);
        CreateSurvivorsGroup();
    }

    private void CreateSurvivorsGroup()
    {
        Transform parent = survivors.transform.parent;
        survivorsShade = new GameObject("SurvivorsShade", typeof(RectTransform)) { layer = gameObject.layer }.AddComponent<Image>();
        survivorsShade.raycastTarget = false;
        survivorsShade.enabled = false;
        RectTransform shade = survivorsShade.rectTransform;
        shade.SetParent(parent, false);
        shade.anchorMin = Vector2.zero;
        shade.anchorMax = Vector2.one;
        shade.sizeDelta = Vector2.zero;

        // 크기가 0이고 왼쪽 위에 있어서, 넣은 글자들의 자리는 그대로다.
        survivorsGroup = (RectTransform)new GameObject("SurvivorsGroup", typeof(RectTransform)) { layer = gameObject.layer }.transform;
        survivorsGroup.SetParent(parent, false);
        survivorsGroup.anchorMin = survivorsGroup.anchorMax = new Vector2(0f, 1f);
        survivorsGroup.sizeDelta = Vector2.zero;
        survivorsGroup.anchoredPosition = Vector2.zero;
        survivorsLabel.transform.SetParent(survivorsGroup, false);
        survivors.transform.SetParent(survivorsGroup, false);
    }

    // 킬 표시가 떠 있는 동안 남은 승객을 화면 가운데에 크게 보이고, 끝나면 제자리로 돌린다.
    private void MoveSurvivors()
    {
        float target = IsKillMarkShown ? 1f : 0f;
        if (survivorsFocus == target) return;
        survivorsFocus = Mathf.MoveTowards(survivorsFocus, target, Mathf.Min(Time.unscaledDeltaTime, 0.05f) / killMoveTime);
        float amount = Mathf.SmoothStep(0f, 1f, survivorsFocus);
        Vector2 size = ((RectTransform)survivorsGroup.parent).rect.size;
        var center = new Vector2(size.x * 0.5f, -size.y * 0.5f);
        survivorsGroup.anchoredPosition = (center - SurvivorsCenter * killScale) * amount;
        survivorsGroup.localScale = Vector3.one * Mathf.Lerp(1f, killScale, amount);
        survivorsShade.color = new Color(0f, 0f, 0f, killShade * amount);
        survivorsShade.enabled = amount > 0f;
    }

    public void SetSurvivors(int value) => survivors.text = value.ToString();

    /// <summary>영양을 보여 준다. 늘어나면 얻는 연출을, 노드 창에서 줄어들면 쓰는 연출을 한다.</summary>
    public void SetNutrition(int value)
    {
        int spent = amount - value;
        amount = value;
        rolling?.Kill();
        if (spent < 0 && Time.frameCount - bornFrame > LoadFrames)
        {
            rolling = DOVirtual.Int(shownAmount, value, gainTime, ShowAmount).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(gameObject);
            PlayGain(-spent);
            return;
        }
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

    /// <summary>띠링. 숫자와 아이콘이 작게 한 번, 크게 한 번 튀며 반짝이고, 얻은 만큼이 아래에서 숫자로 올라간다.</summary>
    private void PlayGain(int gained)
    {
        // 연달아 얻을 때 덜덜거리지 않도록 막 튀기 시작했으면 그대로 둔다.
        if (!flashing.IsActive() || flashing.Elapsed() > 0.15f)
        {
            flashing?.Complete();
            flashing = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Append(DOVirtual.Float(0f, gainHop * 0.45f, 0.06f, SetHop).SetEase(Ease.OutQuad))
                .Append(DOVirtual.Float(gainHop * 0.45f, 0f, 0.06f, SetHop).SetEase(Ease.InQuad))
                .Append(DOVirtual.Float(0f, gainHop, 0.1f, SetHop).SetEase(Ease.OutQuad))
                .Append(DOVirtual.Float(gainHop, 0f, 0.28f, SetHop).SetEase(Ease.OutBounce))
                .Insert(0.12f, nutrition.transform.DOPunchScale(Vector3.one * 0.1f, 0.35f, 5, 0.6f))
                .Insert(0.12f, nutritionIcon.transform.DOPunchScale(Vector3.one * 0.2f, 0.35f, 5, 0.6f))
                .Insert(0f, DOVirtual.Color(Color.white, nutritionColor, 0.5f, color => nutrition.color = nutritionIcon.color = color));
        }

        if (gainLabel == null)
        {
            gainSum = 0;
            gainLabel = Instantiate(nutrition, nutrition.transform.parent);
            gainLabel.name = "Gained";
            gainLabel.transform.localScale = Vector3.one * 0.7f;
        }
        gainSum += gained;
        Text label = gainLabel;
        label.DOKill();
        label.text = $"+{gainSum}";
        label.color = nutritionColor;
        RectTransform rect = label.rectTransform;
        // 0.7배로 줄인 만큼 왼쪽 끝을 숫자에 맞춘다.
        Vector2 home = nutrition.rectTransform.anchoredPosition + new Vector2(-rect.rect.width * 0.15f, -hop);
        rect.anchoredPosition = home + Vector2.down * 62f;
        DOTween.Sequence().SetTarget(label).SetUpdate(true).SetLink(label.gameObject)
            .Join(rect.DOAnchorPosY(home.y - 40f, 0.7f).SetEase(Ease.OutCubic))
            .Insert(0.4f, label.DOFade(0f, 0.3f))
            .OnComplete(() => Destroy(label.gameObject));
    }

    private void SetHop(float value) => hop = value;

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
        if (ratio <= 0f != isDry) SetDry(!isDry);
    }

    /// <summary>수분이 바닥나면 물방울이 깜빡이다가 꺼지고, 다시 차면 켜진다.</summary>
    private void SetDry(bool dry)
    {
        isDry = dry;
        drying?.Kill();
        moistureIcon.color = moistureColor;
        if (!dry) return;
        Color off = moistureColor * 0.3f;
        off.a = moistureColor.a * 0.6f;
        drying = moistureIcon.DOColor(off, 0.11f).SetLoops(5, LoopType.Yoyo).SetUpdate(true).SetLink(gameObject);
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
        MoveSurvivors();
        // 아이콘과 숫자를 합친 폭의 가운데가 화면 가운데에 오게 한다. 자릿수가 바뀌면 부드럽게 따라간다.
        textWidth = Mathf.Lerp(nutrition.preferredWidth, textWidth, Mathf.Exp(-14f * Time.unscaledDeltaTime));
        RectTransform text = nutrition.rectTransform, icon = nutritionIcon.rectTransform;
        float iconWidth = icon.rect.width;
        float left = -(iconWidth + IconGap + textWidth) * 0.5f;
        var iconCenter = new Vector2(left + iconWidth * 0.5f, iconHome.y);
        var textCenter = new Vector2(left + iconWidth + IconGap + text.rect.width * 0.5f, textHome.y);
        icon.anchoredPosition = Vector2.Lerp(iconHome, iconCenter, centered) + Vector2.up * hop;
        text.anchoredPosition = Vector2.Lerp(textHome, textCenter, centered) + Vector2.up * hop;
    }
}
