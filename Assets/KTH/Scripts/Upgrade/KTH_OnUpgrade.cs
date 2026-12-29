using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>
/// 버튼 하나로 증강 창을 열고 닫는다.
/// 창이 꺼져 있어도 동작해야 하므로 창이 아니라 항상 켜져 있는 부모에 붙인다.
/// </summary>
public class KTH_OnUpgrade : MonoBehaviour
{
    [Tooltip("증강 창을 열고 닫는 버튼. 플레이하면 창 위에 보이도록 이 오브젝트 아래로 옮겨진다")]
    [FormerlySerializedAs("openButton")]
    [SerializeField] private Button toggleButton;
    [SerializeField] private KTH_AugmentPanel panel;

    private void Awake()
    {
        if (toggleButton == null) return;
        // 창이 화면을 덮어도 같은 버튼을 다시 누를 수 있도록 창보다 위에 둔다.
        toggleButton.transform.SetParent(transform, false);
        toggleButton.transform.SetAsLastSibling();
        toggleButton.onClick.AddListener(Toggle);
    }

    private void Start()
    {
        // 한 번 켰다 꺼서 창을 미리 준비한다. 처음부터 진화된 노드의 능력이 창을 열기 전에도 적용된다.
        panel.gameObject.SetActive(true);
        panel.gameObject.SetActive(false);
    }

    public void Toggle() => panel.Toggle();
    public void Open() => panel.Open();
    public void Close() => panel.Close();
}
