using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using JCY;
using UnityEngine;

namespace HTY.Hud
{
    /// <summary>
    /// KTH의 균사 시스템과 HUD, 레시피 북을 이어 준다.
    /// - 영양, 수분: KTH_CurrencyManager의 값을 HUD에 보여 준다.
    /// - 음식: 완전히 감염되면 변이된 음식 수가 오르고 레시피 북에 기록된다.
    /// - 오른쪽 위 마디 버튼: KTH의 증강 창을 열고 닫는다.
    /// - 일차가 바뀌면 균사와 재화를 처음으로 되돌린다. 찍은 특성은 그대로 남는다.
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
        [Tooltip("증강 창과 같은 트리. 다음 날에 시작 수분 특성을 다시 준다. 비워 두면 증강 창의 것을 쓴다")]
        [SerializeField] KTH_AugmentTree augmentTree;
        [Tooltip("KTH_FoodRewards.csv. 레시피 북의 얻는 영양과 수분을 실제 보상과 맞춘다")]
        [SerializeField] TextAsset rewardCsv;

        [Header("일차가 바뀔 때")]
        [Tooltip("켜면 영양과 수분도 처음 양으로 되돌린다")]
        [SerializeField] bool resetCurrency = true;

        // 자란 균사를 담아 둔 KTH_MyceliumNetwork의 목록들.
        static readonly string[] GrownLists = { "nodes", "segments", "tips", "stemEnds" };

        readonly HashSet<KTH_Food> linkedFoods = new HashSet<KTH_Food>();
        int startNutrition, startMoisture;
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
            hud.Nutrition = startNutrition = currency.Get(KTH_Currency.Nutrition);
            hud.Moisture = startMoisture = currency.Get(KTH_Currency.Moisture);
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

        /// <summary>균사를 모두 지우고 시작점에서 다시 시작한다. 찍은 특성은 남는다.</summary>
        public void StartNewDay()
        {
            foreach (string listName in GrownLists)
            {
                FindPrivateList(network, listName)?.Clear();
            }
            ClearSpores();
            ClearPuddles();
            network.GetComponentInChildren<KTH_MyceliumCanvas>().Clear();
            network.SendMessage("Start"); // 시작점의 마디를 다시 만든다.
            linkedFoods.Clear();
            hud.MutatedFood = 0;

            // 균사를 당기던 중이었다면 취소한다.
            KTH_MyceliumShooter shooter = FindFirstObjectByType<KTH_MyceliumShooter>();
            if (shooter != null && shooter.enabled)
            {
                shooter.enabled = false;
                shooter.enabled = true;
            }

            if (!resetCurrency) return;
            SetCurrency(KTH_Currency.Nutrition, startNutrition);
            SetCurrency(KTH_Currency.Moisture, startMoisture);
            GiveStartMoisture();
        }

        // 날아가던 포자가 다음 날에 터지지 않게 치운다.
        void ClearSpores()
        {
            if (!network.TryGetComponent(out KTH_MoldBurst moldBurst)) return;
            IList spores = FindPrivateList(moldBurst, "spores");
            if (spores == null) return;
            foreach (object spore in spores)
            {
                if (spore.GetType().GetField("transform")?.GetValue(spore) is Transform sporeTransform) Destroy(sporeTransform.gameObject);
            }
            spores.Clear();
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

        // 시작 수분 특성은 찍은 순간 한 번만 주므로, 처음 양으로 되돌린 뒤 찍은 만큼 다시 준다.
        void GiveStartMoisture()
        {
            if (augmentTree == null) augmentTree = FindPanelTree();
            if (augmentTree == null) return;
            foreach (KTH_AugmentNode node in augmentTree.nodes)
            {
                if (node.ability is not KTH_NodeUpGrade_StartMoisture) continue;
                for (int i = augmentPanel.GetLevel(node); i > 0; i--) node.ability.Apply(network);
            }
        }

        // 이 칸을 연결하지 않은 씬에서도 날이 바뀌도록 증강 창이 쓰는 트리를 가져온다.
        KTH_AugmentTree FindPanelTree()
        {
            FieldInfo field = typeof(KTH_AugmentPanel).GetField("tree", BindingFlags.Instance | BindingFlags.NonPublic);
            var tree = field?.GetValue(augmentPanel) as KTH_AugmentTree;
            if (tree == null) Debug.LogError("증강 트리를 찾지 못해 시작 수분 특성을 다시 주지 못했습니다. KthLink_HTY의 Augment Tree를 연결하세요.", this);
            return tree;
        }

        // 팀원의 스크립트에 초기화 기능이 없어서 목록을 이름으로 찾는다. 이름이 바뀌면 알 수 있게 에러를 남긴다.
        IList FindPrivateList(Object owner, string listName)
        {
            FieldInfo field = owner.GetType().GetField(listName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field?.GetValue(owner) is IList list) return list;
            Debug.LogError($"{owner.GetType().Name}에서 '{listName}' 목록을 찾지 못해 다 지우지 못했습니다. 이름이 바뀌었는지 확인하세요.", this);
            return null;
        }

        void SetCurrency(KTH_Currency type, int amount)
        {
            int extra = currency.Get(type) - amount;
            if (extra > 0) currency.TrySpend(type, extra);
            else currency.Add(type, -extra);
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
