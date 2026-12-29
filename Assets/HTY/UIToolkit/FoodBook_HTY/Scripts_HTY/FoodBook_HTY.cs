using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace HTY.Hud
{
    /// <summary>
    /// 음식 레시피 북. 음식을 감염시킬 때마다 Infect("bread")처럼 부른다.
    /// 처음에는 그 쪽의 내용이 열리고, 부를 때마다 해석도가 1씩 최대치까지 오른다.
    /// 감염 기록은 저장되어 게임을 껐다 켜도 남는다.
    /// </summary>
    [RequireComponent(typeof(GameHud_HTY))]
    public class FoodBook_HTY : MonoBehaviour
    {
        const string HiddenClass = "hidden";
        const string UnknownImageClass = "photo__image--unknown";
        const string SaveKey = "HTY.FoodBook.Infected";
        const string FilledShapeClass = "shape--filled";
        /// <summary>아직 모르는 음식의 이름 대신 보여 주는 글자.</summary>
        public const string Unknown = "???";
        static readonly string[] LevelNames = { Unknown, "낮음", "보통", "높음" };

        [SerializeField] FoodList_HTY foodList;
        [SerializeField] Texture2D unknownImage;

        // 음식 id → 해석도(감염시킨 횟수). 들어 있으면 한 번 이상 감염시킨 음식이다.
        readonly Dictionary<string, int> analysis = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int page;
        VisualElement root, backdrop, alertDot, image, nutritionShapes, moistureShapes, infectionFill, analysisFill;
        Label nameLabel, gradeLabel, nutritionLabel, moistureLabel, infectionLabel, lossLabel, analysisLabel, speedLabel, descriptionLabel, effectLabel, mistakeLabel, progressLabel, pageLabel;
        Button prevButton, nextButton;

        /// <summary>아직 모르는 음식의 그림 대신 보여 주는 물음표.</summary>
        public Texture2D UnknownImage => unknownImage;

        /// <summary>새 음식을 알게 되거나 기록을 지워서, 아는 음식이 달라졌을 때.</summary>
        public event Action KnownFoodsChanged;

        /// <summary>책이 닫혔을 때.</summary>
        public event Action Closed;

        public bool IsOpen => root != null && !backdrop.ClassListContains(HiddenClass);

        public bool IsInfected(string id) => analysis.ContainsKey(id);

        /// <summary>해석도. 아직 감염시키지 않은 음식은 0.</summary>
        public int GetAnalysis(string id) => analysis.TryGetValue(id, out int value) ? value : 0;

        /// <summary>해석도에 따른 감염 속도 배율. 1이면 기본 속도, 1.5면 50% 빠르다.</summary>
        public float GetInfectSpeed(string id)
        {
            IngredientSO_HTY food = foodList.Find(id);
            return food == null ? 1f : 1f + SpeedBonus(food) / 100f;
        }

        int SpeedBonus(IngredientSO_HTY food) => GetAnalysis(food.Id) * food.SpeedPerAnalysis;

        /// <summary>별, 영양, 수분, 감염도 같은 재료 정보. 레시피 북에 없으면 null.</summary>
        public IngredientSO_HTY GetFood(string id) => foodList.Find(id);

        /// <summary>음식을 한 번 감염시킨 것으로 기록하고 해석도를 1 올린다. 처음 감염시킨 음식이면 true.</summary>
        public bool Infect(string id)
        {
            IngredientSO_HTY food = foodList.Find(id);
            if (food == null)
            {
                Debug.LogWarning($"음식 목록에 '{id}'가 없습니다.", this);
                return false;
            }

            bool isNew = !IsInfected(id);
            int next = Mathf.Min(GetAnalysis(id) + 1, food.MaxAnalysis);
            if (!isNew && next == GetAnalysis(id)) return false;
            analysis[food.Id] = next;
            Save();

            if (IsOpen)
            {
                Refresh();
            }
            else if (isNew)
            {
                // 다음에 책을 열면 새로 알게 된 음식이 바로 보이게 한다.
                page = foodList.foods.IndexOf(food);
                alertDot?.RemoveFromClassList(HiddenClass);
            }
            if (isNew) KnownFoodsChanged?.Invoke();
            return isNew;
        }

        /// <summary>얻는 양을 게임의 실제 값으로 바꾼다. 재료 SO 원본은 바뀌지 않는다.</summary>
        public void SetGains(string id, int nutrition, int moisture)
        {
            IngredientSO_HTY food = foodList.Find(id);
            if (food == null) return;
            food.SetGains(nutrition, moisture);
            if (root != null) Refresh();
        }

        public void Open()
        {
            alertDot.AddToClassList(HiddenClass);
            backdrop.RemoveFromClassList(HiddenClass);
            Refresh();
        }

        /// <summary>책을 열고 그 음식이 실린 쪽을 펼친다.</summary>
        public void Open(string id)
        {
            int index = foodList.foods.IndexOf(foodList.Find(id));
            if (index >= 0) page = index;
            Open();
        }

        public void Close()
        {
            if (!IsOpen) return;
            backdrop.AddToClassList(HiddenClass);
            Closed?.Invoke();
        }

        [ContextMenu("테스트: 다음 음식 감염시키기")]
        void InfectNext()
        {
            IngredientSO_HTY next = foodList.foods.Find(f => !IsInfected(f.Id));
            if (next != null) Infect(next.Id);
        }

        [ContextMenu("테스트: 펼친 쪽 음식 감염시키기")]
        void InfectPage() => Infect(foodList.foods[page].Id);

        [ContextMenu("감염 기록 지우기")]
        public void ResetRecord()
        {
            analysis.Clear();
            PlayerPrefs.DeleteKey(SaveKey);
            page = 0;
            if (root == null) return;
            alertDot.AddToClassList(HiddenClass);
            Refresh();
            KnownFoodsChanged?.Invoke();
        }

        // 플레이 중에 바꾼 값이 원본 파일에 저장되지 않게 복사본을 쓴다.
        void Awake()
        {
            foodList = Instantiate(foodList);
            foodList.foods.RemoveAll(food => food == null);
            for (int i = 0; i < foodList.foods.Count; i++) foodList.foods[i] = Instantiate(foodList.foods[i]);
        }

        void OnDestroy()
        {
            foreach (IngredientSO_HTY food in foodList.foods) Destroy(food);
            Destroy(foodList);
        }

        void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            backdrop = root.Q("book-backdrop");
            alertDot = root.Q("book-alert");
            image = root.Q("food-image");
            nutritionShapes = root.Q("nutrition-shapes");
            moistureShapes = root.Q("moisture-shapes");
            analysisFill = root.Q("analysis-fill");
            infectionFill = root.Q("infection-fill");
            nameLabel = root.Q<Label>("food-name");
            gradeLabel = root.Q<Label>("food-grade");
            nutritionLabel = root.Q<Label>("food-nutrition");
            moistureLabel = root.Q<Label>("food-moisture");
            infectionLabel = root.Q<Label>("food-infection");
            lossLabel = root.Q<Label>("food-loss");
            analysisLabel = root.Q<Label>("food-analysis");
            speedLabel = root.Q<Label>("food-speed");
            descriptionLabel = root.Q<Label>("food-description");
            effectLabel = root.Q<Label>("food-effect");
            mistakeLabel = root.Q<Label>("food-mistake");
            progressLabel = root.Q<Label>("book-progress");
            pageLabel = root.Q<Label>("book-page");
            prevButton = root.Q<Button>("book-prev");
            nextButton = root.Q<Button>("book-next");

            root.Q<Button>("book-button").clicked += Open;
            root.Q<Button>("book-close").clicked += Close;
            prevButton.clicked += () => Turn(-1);
            nextButton.clicked += () => Turn(1);
            backdrop.RegisterCallback<ClickEvent>(e => { if (e.target == backdrop) Close(); });

            Load();
            Refresh();
        }

        // 한 줄에 "id=해석도" 하나씩 저장한다.
        void Save()
        {
            var lines = new List<string>();
            foreach (KeyValuePair<string, int> entry in analysis) lines.Add($"{entry.Key}={entry.Value}");
            PlayerPrefs.SetString(SaveKey, string.Join("\n", lines));
            PlayerPrefs.Save();
        }

        void Load()
        {
            analysis.Clear();
            foreach (string line in PlayerPrefs.GetString(SaveKey, "").Split('\n'))
            {
                string[] parts = line.Split('=');
                IngredientSO_HTY food = foodList.Find(parts[0]);
                if (food == null) continue;
                // 해석도 없이 id만 저장하던 예전 기록은 1로 본다.
                int value = parts.Length > 1 && int.TryParse(parts[1], out int saved) ? saved : 1;
                analysis[food.Id] = Mathf.Clamp(value, 1, food.MaxAnalysis);
            }
        }

        void OnDisable() => root = null;

        void Turn(int step)
        {
            page += step;
            Refresh();
        }

        // level: 0 모름, 1 낮음, 2 보통, 3 높음
        static void ShowLevel(VisualElement shapes, Label label, int level)
        {
            for (int i = 0; i < shapes.childCount; i++) shapes[i].EnableInClassList(FilledShapeClass, i < level);
            label.text = LevelNames[level];
        }

        void Refresh()
        {
            List<IngredientSO_HTY> foods = foodList.foods;
            if (foods.Count == 0) return;
            page = Mathf.Clamp(page, 0, foods.Count - 1);

            IngredientSO_HTY food = foods[page];
            bool known = IsInfected(food.Id);

            image.style.backgroundImage = known ? new StyleBackground(food.Image) : new StyleBackground(unknownImage);
            image.EnableInClassList(UnknownImageClass, !known);
            nameLabel.text = known ? food.DisplayName : Unknown;
            gradeLabel.text = known ? new string('★', food.Stars) + new string('☆', IngredientSO_HTY.MaxStars - food.Stars) : "등급 " + Unknown;
            ShowLevel(nutritionShapes, nutritionLabel, known ? foodList.nutritionLevel.GetLevel(food.Nutrition) : 0);
            ShowLevel(moistureShapes, moistureLabel, known ? foodList.moistureLevel.GetLevel(food.Moisture) : 0);
            infectionLabel.text = known ? food.Infection.ToString("N0") : Unknown;
            lossLabel.text = known ? $"1분마다 사람 {food.Infection:N0}명 감소" : "사람이 얼마나 줄어들지 알 수 없습니다";
            descriptionLabel.text = known ? food.Description : "아직 감염시키지 않은 음식입니다. 한 번 감염시키면 내용을 볼 수 있습니다.";

            bool hasEffect = !string.IsNullOrEmpty(food.RotEffect);
            effectLabel.text = !known ? "감염시키면 어떻게 썩혀야 하는지 알 수 있습니다" : hasEffect ? food.RotEffect : "특별한 효과가 없습니다";
            mistakeLabel.text = known && !string.IsNullOrEmpty(food.RotMistake) ? "주의: " + food.RotMistake : "";

            // 막대는 목록에서 감염도가 가장 높은 음식을 가득 찬 것으로 본다.
            int highest = 1;
            int knownCount = 0;
            foreach (IngredientSO_HTY f in foods)
            {
                highest = Mathf.Max(highest, f.Infection);
                if (IsInfected(f.Id)) knownCount++;
            }
            infectionFill.style.width = Length.Percent(known ? 100f * food.Infection / highest : 0f);

            int level = GetAnalysis(food.Id);
            bool maxed = level >= food.MaxAnalysis;
            analysisLabel.text = known ? $"{level} / {food.MaxAnalysis}" : Unknown;
            speedLabel.text = known ? $"이 음식의 감염 속도 +{SpeedBonus(food)}%{(maxed ? " (최대)" : "")}" : "감염시킬수록 이 음식을 더 빨리 감염시킵니다";
            analysisFill.style.width = Length.Percent(100f * level / food.MaxAnalysis);

            progressLabel.text = $"알아낸 음식 {knownCount} / {foods.Count}";
            pageLabel.text = $"{page + 1} / {foods.Count} 쪽";
            prevButton.SetEnabled(page > 0);
            nextButton.SetEnabled(page < foods.Count - 1);
        }
    }
}
