using System.Collections;
using System.Collections.Generic;
using JCY;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HTY.Hud
{
    /// <summary>
    /// KTH의 균사 시스템과 HUD, 레시피 북을 이어 준다.
    /// - 영양, 수분: KTH_CurrencyManager의 값을 HUD에 보여 준다.
    /// - 음식: 완전히 감염되면 도감에 기록된다.
    /// - 노드 창: 하루가 끝날 때 열린다. 테스트 키를 누르면 아무 때나 열리고 영양 없이 찍을 수 있다.
    /// - 일차가 바뀌면 균사와 수분을 처음으로 되돌린다. 영양과 찍은 노드는 그대로 남는다.
    /// </summary>
    public class KthLink_HTY : MonoBehaviour
    {
        [SerializeField] GameHud_HTY hud;
        [SerializeField] FoodBook_HTY book;

        [Header("KTH")]
        [SerializeField] KTH_CurrencyManager currency;
        [SerializeField] KTH_MyceliumNetwork network;
        [SerializeField] KTH_OnUpgrade augmentUI;
        [SerializeField] KTH_AugmentPanel augmentPanel;

        [Header("테스트")]
        [Tooltip("누르면 노드 창을 열고 닫는다. 이렇게 연 동안은 영양이 들지 않는다. None이면 쓰지 않는다")]
        [SerializeField] Key freeNodeKey = Key.None;

        readonly HashSet<KTH_Food> linkedFoods = new HashSet<KTH_Food>();
        bool augmentOpen, choosingNodes, nextDayPressed;
        float fullMoisture; // 수분 막대가 가득 찬 것으로 보이는 양
        float shownMoistureGain; // 도감에 적어 둔 수분 배율

        /// <summary>노드 창.</summary>
        public KTH_AugmentPanel Panel => augmentPanel;

        void OnEnable()
        {
            currency.Changed += OnCurrencyChanged;
            network.FoodTouched += OnFoodTouched;
            hud.NextDayClicked += OnNextDayClicked;
        }

        void OnDisable()
        {
            currency.Changed -= OnCurrencyChanged;
            network.FoodTouched -= OnFoodTouched;
            hud.NextDayClicked -= OnNextDayClicked;
        }

        void Start()
        {
            hud.Nutrition = currency.Get(KTH_Currency.Nutrition);

            if (KTH_FoodManager.Instance != null) KTH_FoodManager.Instance.FoodSpeed = book.GetInfectSpeed; // 많이 썩혀 본 음식일수록 빨리 썩는다
            ShowGains();
        }

        // 도감의 수분은 수분 노드에 따라 달라지므로, 바뀔 때마다 다시 적는다.
        void ShowGains()
        {
            shownMoistureGain = network.Stats.Get(KTH_MyceliumStat.MoistureGain, 0f);
            foreach (JunBalance.Food food in JunBalance.Current.foods)
                book.SetGains(food.id, Mathf.RoundToInt(food.nutrition), Mathf.RoundToInt(food.moisture * shownMoistureGain), Mathf.RoundToInt(food.lost));
        }

        void Update()
        {
            ShowMoisture();
            if (shownMoistureGain != network.Stats.Get(KTH_MyceliumStat.MoistureGain, 0f)) ShowGains();
            if (freeNodeKey != Key.None && Keyboard.current != null && Keyboard.current[freeNodeKey].wasPressedThisFrame) ToggleFreeNodes();

            bool open = augmentPanel.gameObject.activeInHierarchy;
            if (open == augmentOpen) return;
            augmentOpen = open;
            hud.SetNodeWindow(open);
        }

        // 막대는 하루를 시작할 때 가득 차 있다. 시작보다 많이 모으면 그만큼을 새로 가득 찬 것으로 본다.
        void ShowMoisture()
        {
            float moisture = currency.GetExact(KTH_Currency.Moisture);
            fullMoisture = network.Day.IsRunning ? Mathf.Max(fullMoisture, moisture) : network.Day.StartMoisture;
            hud.SetMoisture(moisture / Mathf.Max(0.01f, fullMoisture));
        }

        void OnNextDayClicked() => nextDayPressed = true;

        // 하루가 끝나고 노드를 고르는 중에는 창을 닫지 않고 공짜인지만 바꾼다.
        void ToggleFreeNodes()
        {
            if (KTH_ShadowCutscene.IsPlaying) return;
            if (choosingNodes) augmentPanel.IsFree = !augmentPanel.IsFree;
            else if (augmentPanel.gameObject.activeInHierarchy) augmentUI.Close();
            else if (Time.timeScale > 0f) // 엔딩에서는 열지 않는다
            {
                augmentUI.Open();
                augmentPanel.IsFree = true;
            }
        }

        /// <summary>가장 싼 노드 하나를 찍을 만큼 영양이 없으면 모자란 만큼 채운다.</summary>
        public void EnsureOneNode()
        {
            float missing = augmentPanel.GetCheapestPrice() - currency.GetExact(KTH_Currency.Nutrition);
            if (missing > 0f) currency.Add(KTH_Currency.Nutrition, missing);
        }

        /// <summary>하루가 끝난 뒤 증강 창을 열고, '다음 날로' 버튼을 누를 때까지 기다린다. 창은 열어 둔 채로 끝나고, 닫는 것은 날이 바뀌는 연출이 맡는다.</summary>
        public IEnumerator ShowNodes()
        {
            choosingNodes = true;
            nextDayPressed = false;
            hud.SetNextDayButton(true);
            augmentUI.Open();
            while (!nextDayPressed && augmentPanel.gameObject.activeInHierarchy) yield return null;
            choosingNodes = false;
            hud.SetNextDayButton(false);
        }

        /// <summary>균사를 모두 지우고 시작점에서 다시 시작한다. 영양과 찍은 노드는 남고, 수분은 처음 양으로 돌아간다.</summary>
        public void StartNewDay()
        {
            ClearPuddles();
            network.Clear();
            network.Day.Prepare();
            linkedFoods.Clear();
        }

        // 음식에서 새어 나온 웅덩이는 FoodLeak_JCY가 사라질 때 함께 치워지므로, 같은 설정으로 새로 붙인다.
        void ClearPuddles()
        {
            if (!network.TryGetComponent(out FoodLeak_JCY leak)) return;
            GameObject owner = leak.gameObject;
            string settings = JsonUtility.ToJson(leak);
            DestroyImmediate(leak); // 하나만 붙일 수 있어서 바로 지워야 새로 붙는다.
            JsonUtility.FromJsonOverwrite(settings, owner.AddComponent<FoodLeak_JCY>());
        }

        void OnCurrencyChanged(KTH_Currency type, int value)
        {
            if (type == KTH_Currency.Nutrition) hud.Nutrition = value;
        }

        // 균사가 처음 닿을 때 연결하므로, 플레이 중에 새로 생긴 음식도 따로 등록할 필요가 없다.
        void OnFoodTouched(KTH_Food food, Vector2 point)
        {
            if (!food.IsFullyInfected && linkedFoods.Add(food))
                food.OnFullyInfected.AddListener(() => OnFoodInfected(food));
        }

        void OnFoodInfected(KTH_Food food)
        {
            // 도감에 없는 음식도 있다(예: Default).
            if (book.GetFood(food.FoodId) != null) book.Infect(food.FoodId);
        }
    }
}
