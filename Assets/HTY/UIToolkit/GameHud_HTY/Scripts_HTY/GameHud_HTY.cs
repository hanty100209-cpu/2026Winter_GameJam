using System;
using System.Collections.Generic;
using HTY.Fridge;
using HTY.Sound;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace HTY.Hud
{
    [Serializable]
    public class Objective_HTY
    {
        public string title;
        public string hint;
        public bool achieved;
    }

    /// <summary>
    /// 게임 화면 HUD. 게임 쪽에서는 Nutrition, Moisture, Survivors, MutatedFood에 값을 넣고
    /// 목표를 이뤘을 때 CompleteCurrentObjective()를 부르면 된다.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class GameHud_HTY : MonoBehaviour
    {
        const string HiddenClass = "hidden";
        const string SoundKey = "HTY.Hud.SoundOn";
        const string VolumeKey = "HTY.Hud.Volume";
        static readonly string[] FallbackFonts = { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR" };

        [Header("글꼴 (비워 두면 PC에 설치된 한글 글꼴을 쓴다. 웹 빌드에서는 꼭 넣어야 한다)")]
        [SerializeField] Font font;

        [Header("상태")]
        [SerializeField, Min(0)] int nutrition;
        [SerializeField, Min(0)] int survivors;
        [SerializeField, Min(0)] int moisture;
        [SerializeField, Min(0)] int mutatedFood;
        [SerializeField] bool nodeAlert = true;
        [Tooltip("생존 인간 수가 줄 때 숫자가 차르륵 내려가는 시간(초). 0이면 바로 바뀐다")]
        [SerializeField, Min(0f)] float survivorsRollTime = 1f;

        [Header("목표 (위에서부터 차례로 진행)")]
        [SerializeField] List<Objective_HTY> objectives = new List<Objective_HTY>();

        [Header("버튼을 눌렀을 때")]
        public UnityEvent onNodeButton = new UnityEvent();

        // 씬을 다시 불러와도 계속 쓴다. HUD가 꺼질 때 없애면 글자를 그리던 중에 오류가 난다.
        static FontAsset osFont;

        VisualElement root, achievedPanel, settingsPanel, nodeAlertDot;
        Label nutritionLabel, survivorsLabel, moistureLabel, mutatedFoodLabel, objectiveTitle, objectiveHint, achievedCount, achievedEmpty;
        ScrollView achievedList;
        Button soundButton, fullscreenButton;
        bool soundOn;
        float masterVolume;
        // 화면에 보이는 생존 인간 수. 실제 값(survivors)은 바로 바뀌고 이 숫자만 천천히 따라간다.
        int shownSurvivors, rollFrom, rollTo;
        float rollElapsed;

        /// <summary>영양.</summary>
        public int Nutrition
        {
            get => nutrition;
            set { nutrition = Mathf.Max(0, value); RefreshStatus(); }
        }

        /// <summary>생존 인간 수.</summary>
        public int Survivors
        {
            get => survivors;
            set { survivors = Mathf.Max(0, value); RefreshStatus(); }
        }

        public int Moisture
        {
            get => moisture;
            set { moisture = Mathf.Max(0, value); RefreshStatus(); }
        }

        public int MutatedFood
        {
            get => mutatedFood;
            set { mutatedFood = Mathf.Max(0, value); RefreshStatus(); }
        }

        /// <summary>오른쪽 위 버튼의 초록 알림 점.</summary>
        public bool NodeAlert
        {
            get => nodeAlert;
            set { nodeAlert = value; RefreshStatus(); }
        }

        /// <summary>화면을 덮는 창이 열렸을 때 true로 하면 재화와 오른쪽 위 버튼만 남는다.</summary>
        public void SetCompact(bool compact) => root?.Q("hud").EnableInClassList("hud--compact", compact);

        public Objective_HTY CurrentObjective => objectives.Find(o => !o.achieved);

        public void AddObjective(string title, string hint)
        {
            objectives.Add(new Objective_HTY { title = title, hint = hint });
            RefreshObjectives();
        }

        [ContextMenu("현재 목표 달성")]
        public void CompleteCurrentObjective()
        {
            Objective_HTY current = CurrentObjective;
            if (current == null) return;
            current.achieved = true;
            RefreshObjectives();
        }

        void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            ApplyFont();

            nutritionLabel = root.Q<Label>("nutrition-value");
            survivorsLabel = root.Q<Label>("survivors-value");
            moistureLabel = root.Q<Label>("moisture-value");
            mutatedFoodLabel = root.Q<Label>("mutated-food-value");
            nodeAlertDot = root.Q("node-alert");
            objectiveTitle = root.Q<Label>("objective-title");
            objectiveHint = root.Q<Label>("objective-hint");
            achievedPanel = root.Q("achieved-panel");
            achievedCount = root.Q<Label>("achieved-count");
            achievedList = root.Q<ScrollView>("achieved-list");
            achievedEmpty = root.Q<Label>("achieved-empty");
            settingsPanel = root.Q("settings-panel");
            soundButton = root.Q<Button>("sound-button");
            fullscreenButton = root.Q<Button>("fullscreen-button");

            root.Q<Button>("objective-button").clicked += () => achievedPanel.ToggleInClassList(HiddenClass);
            root.Q<Button>("settings-button").clicked += () => settingsPanel.ToggleInClassList(HiddenClass);
            root.Q<Button>("settings-close").clicked += () => settingsPanel.AddToClassList(HiddenClass);
            root.Q<Button>("home-button").clicked += ReturnToStart;
            root.Q<Button>("node-button").clicked += () => onNodeButton.Invoke();

            soundOn = PlayerPrefs.GetInt(SoundKey, 1) == 1;
            masterVolume = PlayerPrefs.GetFloat(VolumeKey, 100f);
            // 전체 음량은 게임의 모든 소리에, 배경음악과 효과음 음량은 사운드 매니저가 내는 소리에 적용된다.
            BindVolume("master", masterVolume, value => { masterVolume = value; ApplySound(); });
            BindVolume("bgm", SoundManager_HTY.Instance.BgmVolume * 100f, value => SoundManager_HTY.Instance.BgmVolume = value / 100f);
            BindVolume("sfx", SoundManager_HTY.Instance.SfxVolume * 100f, value => SoundManager_HTY.Instance.SfxVolume = value / 100f);
            soundButton.clicked += () => { soundOn = !soundOn; ApplySound(); };
            // Screen.fullScreen은 다음 프레임에 바뀌므로 표시는 Update에서 맞춘다.
            fullscreenButton.clicked += () => Screen.fullScreen = !Screen.fullScreen;

            shownSurvivors = rollTo = survivors;
            ApplySound();
            RefreshStatus();
            RefreshObjectives();
        }

        // 균사체가 시작하는 곳이 보이던 처음 시점으로 돌아간다.
        static void ReturnToStart()
        {
            if (Camera.main.TryGetComponent(out FridgeCamera_HTY fridgeCamera)) fridgeCamera.ReturnToStart();
        }

        void OnDisable()
        {
            root = null;
            PlayerPrefs.Save();
        }

        void Update()
        {
            string text = Screen.fullScreen ? "켬" : "끔";
            if (fullscreenButton.text != text) fullscreenButton.text = text;
            RollSurvivors();
        }

        // 줄어들 때만 숫자를 하나씩 훑으며 내려간다. 처음엔 빠르고 끝으로 갈수록 느려진다.
        void RollSurvivors()
        {
            if (shownSurvivors == survivors) return;
            if (rollTo != survivors)
            {
                rollFrom = shownSurvivors;
                rollTo = survivors;
                rollElapsed = 0f;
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
            survivorsLabel.text = shownSurvivors.ToString();
        }

        // 플레이 중에 Inspector 값을 바꿔도 화면에 바로 보이게 한다.
        void OnValidate()
        {
            if (!Application.isPlaying || root == null) return;
            RefreshStatus();
            RefreshObjectives();
        }

        void ApplyFont()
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

        void BindVolume(string elementName, float current, Action<float> apply)
        {
            var slider = root.Q<Slider>(elementName + "-slider");
            var label = root.Q<Label>(elementName + "-value");
            slider.SetValueWithoutNotify(current);
            label.text = Mathf.RoundToInt(current).ToString();
            slider.RegisterValueChangedCallback(e =>
            {
                label.text = Mathf.RoundToInt(e.newValue).ToString();
                apply(e.newValue);
            });
        }

        void ApplySound()
        {
            AudioListener.volume = soundOn ? masterVolume / 100f : 0f;
            soundButton.text = soundOn ? "켬" : "끔";
            PlayerPrefs.SetInt(SoundKey, soundOn ? 1 : 0);
            PlayerPrefs.SetFloat(VolumeKey, masterVolume);
        }

        void RefreshStatus()
        {
            if (root == null) return;
            nutritionLabel.text = nutrition.ToString();
            survivorsLabel.text = shownSurvivors.ToString();
            moistureLabel.text = moisture.ToString();
            mutatedFoodLabel.text = mutatedFood.ToString();
            nodeAlertDot.EnableInClassList(HiddenClass, !nodeAlert);
        }

        void RefreshObjectives()
        {
            if (root == null) return;

            Objective_HTY current = CurrentObjective;
            objectiveTitle.text = current != null ? current.title : "모든 목표 달성";
            objectiveHint.text = current != null ? current.hint : "눌러서 달성한 목표 보기";

            achievedList.Clear();
            int count = 0;
            foreach (Objective_HTY objective in objectives)
            {
                if (!objective.achieved) continue;
                count++;
                var item = new VisualElement();
                item.AddToClassList("achieved__item");
                var check = new VisualElement();
                check.AddToClassList("achieved__check");
                var title = new Label(objective.title);
                title.AddToClassList("achieved__name");
                item.Add(check);
                item.Add(title);
                achievedList.Add(item);
            }

            achievedCount.text = $"{count} / {objectives.Count}";
            achievedList.EnableInClassList(HiddenClass, count == 0);
            achievedEmpty.EnableInClassList(HiddenClass, count > 0);
        }
    }
}
