using JCY;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 화면 위쪽 한 줄. 왼쪽에 남은 승객, 가운데에 수분 막대와 영양, 오른쪽에 도감과 설정 버튼이 있다.
/// 값은 GameHud_HTY가 넣는다. 그림은 각 Image의 Source Image를 바꾸면 된다.
/// </summary>
public class JunTopBar : MonoBehaviour
{
    [SerializeField] private Text survivors;
    [Tooltip("MoistureGauge 머티리얼을 쓰는 막대. 모양과 색은 그 머티리얼에서 바꾼다")]
    [SerializeField] private Image moistureBar;
    [SerializeField] private Text nutrition;
    [SerializeField] private Button bookButton;
    [SerializeField] private Button settingsButton;
    [Tooltip("하루가 끝나고 노드 창이 열렸을 때만 보인다")]
    [SerializeField] private Button nextDayButton;

    private KillMark_JCY killMark;

    /// <summary>남은 승객 옆에 뜨는 킬 표시.</summary>
    public KillMark_JCY KillMark => killMark != null ? killMark : killMark = KillMark_JCY.Create(survivors);

    private static readonly int FillId = Shader.PropertyToID("_Fill");
    private Material moistureMaterial;

    public Button BookButton => bookButton;
    public Button SettingsButton => settingsButton;
    public Button NextDayButton => nextDayButton;

    public void SetSurvivors(int value) => survivors.text = value.ToString();
    public void SetNutrition(int value) => nutrition.text = value.ToString();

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

    /// <summary>노드 창이 열려 있는 동안 도감과 설정 버튼을 숨긴다.</summary>
    public void SetMenuButtons(bool visible)
    {
        bookButton.gameObject.SetActive(visible);
        settingsButton.gameObject.SetActive(visible);
    }
}
