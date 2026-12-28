using System.Collections.Generic;
using UnityEngine;

namespace HTY.Hud
{
    /// <summary>
    /// KTH의 균사 시스템과 HUD, 레시피 북을 이어 준다.
    /// - 영양, 수분: KTH_CurrencyManager의 값을 HUD에 보여 준다.
    /// - 음식: 완전히 감염되면 변이된 음식 수가 오르고 레시피 북에 기록된다.
    /// - 오른쪽 위 마디 버튼: KTH의 증강 창을 열고 닫는다.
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
        [Tooltip("KTH_FoodRewards.csv. 레시피 북의 얻는 영양과 수분을 실제 보상과 맞춘다")]
        [SerializeField] TextAsset rewardCsv;

        readonly HashSet<KTH_Food> linkedFoods = new HashSet<KTH_Food>();
        bool augmentOpen;

        void OnEnable()
        {
            currency.Changed += OnCurrencyChanged;
            network.FoodTouched += OnFoodTouched;
            hud.onNodeButton.AddListener(augmentUI.Toggle);
        }

        void OnDisable()
        {
            currency.Changed -= OnCurrencyChanged;
            network.FoodTouched -= OnFoodTouched;
            hud.onNodeButton.RemoveListener(augmentUI.Toggle);
        }

        void Start()
        {
            hud.Nutrition = currency.Get(KTH_Currency.Nutrition);
            hud.Moisture = currency.Get(KTH_Currency.Moisture);
            hud.MutatedFood = 0;

            var rewards = new KTH_FoodRewardTable(rewardCsv);
            foreach (string id in rewards.Ids)
            {
                if (rewards.TryGet(id, out KTH_FoodReward reward))
                    book.SetGains(id, Mathf.RoundToInt(reward.nutrition), Mathf.RoundToInt(reward.moisture));
            }
        }

        void Update()
        {
            // 증강 창이 화면을 덮는 동안에는 겹치는 HUD를 숨긴다.
            bool open = augmentPanel.gameObject.activeInHierarchy;
            if (open == augmentOpen) return;
            augmentOpen = open;
            hud.SetCompact(open);
        }

        void OnCurrencyChanged(KTH_Currency type, int value)
        {
            if (type == KTH_Currency.Nutrition) hud.Nutrition = value;
            else hud.Moisture = value;
        }

        // 균사가 처음 닿을 때 연결하므로, 플레이 중에 새로 생긴 음식도 따로 등록할 필요가 없다.
        void OnFoodTouched(KTH_Food food, Vector2 point)
        {
            if (!food.IsFullyInfected && linkedFoods.Add(food))
                food.OnFullyInfected.AddListener(() => OnFoodInfected(food));
        }

        void OnFoodInfected(KTH_Food food)
        {
            hud.MutatedFood++;
            // 레시피 북에 없는 음식(예: Default)은 수만 센다.
            if (book.GetFood(food.FoodId) != null) book.Infect(food.FoodId);
        }
    }
}
