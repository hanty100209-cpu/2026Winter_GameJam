using HTY.Hud;
using UnityEngine;
using UnityEngine.UIElements;

namespace HTY.Settings
{
    /// <summary>
    /// 타이틀에서 여는 설정 창. 오브젝트를 켜면 열리고 끄면 닫히므로, KTH_SettingButton의 설정 창 칸에 넣으면 된다.
    /// 설정값은 메인 HUD의 설정 창과 같다.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class TitleSettings_HTY : MonoBehaviour
    {
        [Tooltip("비워 두면 PC에 설치된 한글 글꼴을 쓴다. 웹 빌드에서는 꼭 넣어야 한다")]
        [SerializeField] Font font;

        SettingsView_HTY view;

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            GameHud_HTY.ApplyFont(root, font);
            view = new SettingsView_HTY(root, Close);

            JunPanelCrt.Cover(root.Q(className: "settings--center"), transform);

            VisualElement backdrop = root.Q("settings-backdrop");
            backdrop.RegisterCallback<ClickEvent>(click =>
            {
                if (click.target == backdrop) Close(); // 창 바깥을 누르면 닫는다.
            });
        }

        void OnDisable()
        {
            PlayerPrefs.Save();
            foreach (JunPanelCrt cover in GetComponentsInChildren<JunPanelCrt>(true)) Destroy(cover.gameObject); // 다시 열 때 새로 덮는다
        }

        void Update() => view.Refresh();

        void Close() => gameObject.SetActive(false);
    }
}
