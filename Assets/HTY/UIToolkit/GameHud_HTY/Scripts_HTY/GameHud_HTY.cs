using System;
using HTY.Settings;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace HTY.Hud
{
    /// <summary>
    /// 게임 화면 HUD. 늘 보이는 위쪽 줄은 자식 캔버스(JunTopBar)가 그리고, 설정 창과 도감은 UIDocument가 그린다.
    /// 게임 쪽에서는 Nutrition, Survivors, SetMoisture에 값을 넣으면 된다.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class GameHud_HTY : MonoBehaviour
    {
        const string HiddenClass = "hidden";
        static readonly string[] FallbackFonts = { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR" };

        [SerializeField] JunTopBar bar;

        [Header("글꼴 (비워 두면 PC에 설치된 한글 글꼴을 쓴다. 웹 빌드에서는 꼭 넣어야 한다)")]
        [SerializeField] Font font;

        [Tooltip("남은 승객이 줄 때 숫자가 차르륵 내려가는 시간(초). 0이면 바로 바뀐다")]
        [SerializeField, Min(0f)] float survivorsRollTime = 2.6f;

        // 씬을 다시 불러와도 계속 쓴다. HUD가 꺼질 때 없애면 글자를 그리던 중에 오류가 난다.
        static FontAsset osFont;

        VisualElement settingsPanel;
        SettingsView_HTY settings;
        FoodBook_HTY book;
        int nutrition, survivors;
        bool isNodeWindow, isPaused;
        // 화면에 보이는 남은 승객. 실제 값(survivors)은 바로 바뀌고 이 숫자만 천천히 따라간다.
        int shownSurvivors, rollFrom, rollTo;
        float rollElapsed;

        /// <summary>'다음 날로' 버튼을 눌렀을 때.</summary>
        public event Action NextDayClicked;

        /// <summary>영양.</summary>
        public int Nutrition
        {
            get => nutrition;
            set
            {
                nutrition = Mathf.Max(0, value);
                bar.SetNutrition(nutrition);
            }
        }

        /// <summary>남은 승객 수.</summary>
        public int Survivors
        {
            get => survivors;
            set => survivors = Mathf.Max(0, value);
        }

        /// <summary>승객이 죽어 숫자가 줄어드는 연출이 나오는 중인지.</summary>
        public bool IsKilling => shownSurvivors > survivors || bar.IsKilling;

        /// <summary>숫자가 내려가는 연출 없이 남은 승객 수를 바로 바꾼다. 저장한 게임을 불러올 때 쓴다.</summary>
        public void SetSurvivorsNow(int value)
        {
            Survivors = shownSurvivors = rollTo = Mathf.Max(0, value);
            bar.SetSurvivors(shownSurvivors);
        }

        /// <summary>수분 막대를 채운다. 1이면 가득 찬다.</summary>
        public void SetMoisture(float ratio) => bar.SetMoisture(ratio);

        /// <summary>노드 창이 열려 있는지. 그동안 도감과 설정을 닫고 버튼을 숨긴다.</summary>
        public void SetNodeWindow(bool open)
        {
            bar.SetNodeWindow(open);
            isNodeWindow = open;
            if (open) isPaused = false; // 이제부터는 노드 창이 멈추고 푼다
            if (!open) return;
            settingsPanel.AddToClassList(HiddenClass);
            book.Close();
        }

        /// <summary>노드 창을 닫고 다음 날로 넘어가는 버튼을 보일지.</summary>
        public void SetNextDayButton(bool visible) => bar.NextDayButton.gameObject.SetActive(visible);

        void Awake()
        {
            book = GetComponent<FoodBook_HTY>();
            bar.BookButton.onClick.AddListener(ToggleBook);
            bar.SettingsButton.onClick.AddListener(ToggleSettings);
            bar.NextDayButton.onClick.AddListener(() => NextDayClicked?.Invoke());
            SetNextDayButton(false);
            bar.SetNutrition(nutrition);
        }

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            ApplyFont(root, font);
            settingsPanel = root.Q("settings-panel");
            settings = new SettingsView_HTY(settingsPanel, () => settingsPanel.AddToClassList(HiddenClass));
            JunPanelCrt.Cover(settingsPanel, transform);
            JunPanelCrt.Cover(root.Q(className: "book"), transform);
            JunPanelCrt.Cover(root.Q("ending"), transform);
        }

        void OnDisable()
        {
            if (isPaused) Time.timeScale = 1f;
            isPaused = false;
            PlayerPrefs.Save();
        }

        void ToggleBook()
        {
            settingsPanel.AddToClassList(HiddenClass);
            if (book.IsOpen) book.Close();
            else book.Open();
        }

        void ToggleSettings()
        {
            book.Close();
            settingsPanel.ToggleInClassList(HiddenClass);
        }

        void Update()
        {
            settings.Refresh();
            PauseWhileReading();
            RollSurvivors();
        }

        // 설정이나 도감을 보는 동안에는 수분이 마르지 않게 게임을 멈춘다.
        void PauseWhileReading()
        {
            bool isReading = !isNodeWindow && (book.IsOpen || !settingsPanel.ClassListContains(HiddenClass));
            if (isReading == isPaused || (isReading && Time.timeScale == 0f)) return; // 다른 곳에서 멈춘 것은 건드리지 않는다
            isPaused = isReading;
            Time.timeScale = isReading ? 0f : 1f;
        }

        // 줄어들 때만 숫자를 하나씩 훑으며 내려간다. 처음엔 빠르고 끝으로 갈수록 느려진다.
        void RollSurvivors()
        {
            if (shownSurvivors == survivors) return;
            if (KTH_ShadowCutscene.IsPlaying) return; // 컷신에 가려진 동안에는 기다린다
            if (rollTo != survivors)
            {
                rollFrom = shownSurvivors;
                rollTo = survivors;
                rollElapsed = 0f;
                if (rollTo < rollFrom) bar.KillMark.Play(rollFrom, rollTo);
            }
            rollElapsed += Time.unscaledDeltaTime;
            if (survivors > shownSurvivors || rollElapsed >= survivorsRollTime)
            {
                shownSurvivors = survivors;
            }
            else
            {
                float left = 1f - rollElapsed / survivorsRollTime;
                shownSurvivors = rollTo + Mathf.CeilToInt((rollFrom - rollTo) * left * left);
            }
            bar.SetSurvivors(shownSurvivors);
            if (rollTo >= rollFrom) return;
            bar.KillMark.Roll(rollElapsed / survivorsRollTime);
        }

        /// <summary>글꼴을 넣지 않았으면 PC에 설치된 한글 글꼴을 쓴다.</summary>
        public static void ApplyFont(VisualElement root, Font font)
        {
            if (font != null)
            {
                root.style.unityFontDefinition = FontDefinition.FromFont(font);
                return;
            }
            foreach (string family in FallbackFonts)
            {
                if (osFont != null) break;
                osFont = FontAsset.CreateFontAsset(family, "Regular");
            }
            if (osFont != null) root.style.unityFontDefinition = FontDefinition.FromSDFFont(osFont);
        }
    }
}
