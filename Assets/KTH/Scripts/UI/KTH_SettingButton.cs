using UnityEngine;

/// <summary>누르면 설정 창을 열고, 열려 있으면 닫는 버튼.</summary>
public class KTH_SettingButton : KTH_ButtonBase
{
    [Header("설정 버튼")]
    [Tooltip("열고 닫을 설정 창")]
    [SerializeField] private GameObject settingPanel;

    protected override void OnClick()
    {
        if (settingPanel == null)
        {
            Debug.LogWarning("KTH_SettingButton: 설정 창이 연결되지 않았습니다.", this);
            return;
        }
        settingPanel.SetActive(!settingPanel.activeSelf);
    }
}
