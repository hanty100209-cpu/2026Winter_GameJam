using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using HTY.Food;
using HTY.Fridge;
using HTY.Juice;
using HTY.Rat;
using JCY;
using UnityEngine;
using UnityEngine.UIElements;
using Random = UnityEngine.Random;

namespace HTY.Hud
{
    /// <summary>
    /// 사람들이 주문하는 요리. 하루가 시작되면 무작위 요리를 정하고 재료를 빛나게 한다. 수분이 다 마르면 사람이 냉장고에서 그 재료를 꺼내 간다.
    /// 꺼내 간 재료가 변이(완전 감염)되어 있으면 생존 인간 수가 줄고 영양을 더 얻는다. 0명이 되면 해피 엔딩이고, 마지막 날을 정해 두었다면 그날까지 남아 있을 때 배드 엔딩이다.
    /// 단, 완전히 감염된 치즈에는 확률로 푸른 곰팡이가 피고, 그것이 하나라도 들어간 요리는 맛있어져서 아무도 죽지 않는다.
    /// 재료의 자리는 하루가 시작할 때 난이도에 맞춰 무작위로 정해진다(FoodPlacement_HTY).
    /// 하루에 요리 하나를 받는다. 하루가 끝나면 노드를 찍고, 다음 날에는 균사와 음식이 처음으로 돌아간다. 영양, 노드, 선반의 손상은 남는다.
    /// 사람 수, 요리의 재료 수, 보너스 같은 수치는 JunBalance에 있다.
    /// </summary>
    public class DishOrder_HTY : MonoBehaviour
    {
        const string GlowPrefabName = "IngredientGlow_HTY";
        const string RatsPrefabName = "RatSpawner_HTY";
        const string VirusPrefabName = "JunVirus";
        const string TransitionPrefabName = "JunDayTransition";
        const float HandDelay = 0.25f; // 여러 재료를 옮길 때 손 사이의 간격
        const int MaxHands = 4; // 손이 꺼내 가는 재료 수. 나머지는 그동안 제자리에서 사라진다
        const float VanishTime = 0.4f;

        // 음식 한 자리. 사람이 가져가거나 쥐가 다 먹으면 food가 null이 된다.
        class Slot
        {
            public KTH_Food food;
            public KTH_Food spare; // 꺼 둔 깨끗한 원본
            public Transform parent;
            public FoodPlacement_HTY.Item item; // spare를 다른 자리로 옮길 때 쓴다
        }

        [SerializeField] GameHud_HTY hud;
        [Tooltip("이 목록에서 무작위로 고른다. 냉장고에 재료가 하나도 없는 요리는 나오지 않는다")]
        [SerializeField] MenuList_HTY menuList;
        [SerializeField] KthLink_HTY link;
        [Tooltip("재료를 테두리로 빛나게 한다. 비워 두면 Resources의 IngredientGlow_HTY 프리팹을 쓴다")]
        [SerializeField] IngredientGlow_HTY glow;
        [Tooltip("쥐를 풀어 놓고, 다음 날에 처음 자리로 돌린다. 비워 두면 Resources의 RatSpawner_HTY 프리팹을 쓴다")]
        [SerializeField] RatSpawner_HTY rats;

        /// <summary>하루 동안 주문되는 요리의 등급 범위. 등급은 그 요리에서 가장 어려운 재료의 별 개수다.</summary>
        [Serializable]
        class DayGrade
        {
            [Range(1, IngredientSO_HTY.MaxStars)] public int min = 1;
            [Range(1, IngredientSO_HTY.MaxStars)] public int max = IngredientSO_HTY.MaxStars;
        }

        [Header("시작 지점")]
        [Tooltip("균사가 시작하는 높이. 냉장고 맨 위 칸이다")]
        [SerializeField] float startHeight = 48.6f;
        [Tooltip("시작할 때 카메라가 보는 높이")]
        [SerializeField] float startViewHeight = 46.05f;

        [Header("푸른 곰팡이")]
        [Tooltip("푸른 곰팡이가 피는 재료의 ID. 다른 재료에는 피지 않는다")]
        [SerializeField] string blueMoldFoodId = "Cheese";
        [Tooltip("위 재료가 완전히 감염될 때 푸른 곰팡이가 될 확률. 푸른 곰팡이가 든 요리로는 아무도 죽지 않는다")]
        [SerializeField, Range(0f, 1f)] float blueMoldChance = 0.1f;

        [Header("일차")]
        [Tooltip("일차별 요리 등급. 위에서부터 1일차, 2일차이고 마지막 줄은 그 뒤로 계속 쓴다")]
        [SerializeField] List<DayGrade> dayGrades = new List<DayGrade>
        {
            new DayGrade { min = 1, max = 2 },
            new DayGrade { min = 2, max = 3 },
            new DayGrade { min = 3, max = 4 },
            new DayGrade { min = 4, max = 5 }
        };

        [Header("시간")]
        [Tooltip("하루가 끝나고 노드 창이 열릴 때까지의 시간 (초). 그림자 컷신이 나온 날에는 기다리지 않고 바로 열린다")]
        [SerializeField, Min(0f)] float restTime = 4f;

        [Header("재료")]
        [SerializeField] FridgeHand_HTY hand = new FridgeHand_HTY();

        readonly List<Slot> slots = new List<Slot>();
        FoodBook_HTY book;
        List<KTH_Food> taken; // 오늘 사람이 가져가는 재료
        FoodPlacement_HTY placement;
        JunFoodLayout shelfLayout;
        EndingView_HTY ending;
        KTH_FoodManager foodManager;
        KTH_MyceliumNetwork network;
        JunShelfSystem shelves;
        JunVirus virus;
        JunDayTransition transition;
        FridgeCamera_HTY fridgeCamera;

        /// <summary>며칠째인지. 1부터 시작한다.</summary>
        public int Day { get; private set; } = 1;
        /// <summary>지금 주문된 요리. 주문이 없으면 null.</summary>
        public DishSO_HTY Current { get; private set; }
        public bool IsEnded { get; private set; }
        /// <summary>RestartDay를 부른 뒤 냉장고가 처음으로 돌아갈 때까지 true.</summary>
        public bool IsRestarting { get; private set; }

        /// <summary>엔딩이 나올 때. 해피 엔딩이면 true.</summary>
        public event Action<bool> Ended;

        static JunBalance.DayRules Rules => JunBalance.Current.day;

        void Awake()
        {
            network = FindFirstObjectByType<KTH_MyceliumNetwork>();
            shelves = FindFirstObjectByType<JunShelfSystem>();
            hud.Survivors = Rules.survivors;
            if (glow == null) glow = Instantiate(Resources.Load<IngredientGlow_HTY>(GlowPrefabName));
            if (rats == null) rats = Instantiate(Resources.Load<RatSpawner_HTY>(RatsPrefabName));
            MoveStart();
            virus = Instantiate(Resources.Load<JunVirus>(VirusPrefabName), network.transform.position, Quaternion.identity, network.transform);
            transition = Instantiate(Resources.Load<JunDayTransition>(TransitionPrefabName));
            ArrangeFoods();
        }

        void Update()
        {
            // 캐릭터에서 첫 균사나 뿌리를 이을 때까지 시점을 묶어 둔다.
            if (fridgeCamera != null && fridgeCamera.IsLocked && network.IsGrowing) fridgeCamera.IsLocked = false;
        }

        void LockCamera()
        {
            if (fridgeCamera != null) fridgeCamera.IsLocked = true;
        }

        // KTH_MyceliumNetwork는 Start에서 자기 위치에 첫 마디를 만든다. 균사를 그리는 자식 캔버스는 냉장고에 맞춰져 있으므로 제자리에 둔다.
        void MoveStart()
        {
            Transform start = network.transform;
            Transform canvas = start.GetComponentInChildren<KTH_MyceliumCanvas>().transform;
            Vector3 canvasPosition = canvas.position;
            start.position = new Vector3(start.position.x, startHeight, start.position.z);
            canvas.position = canvasPosition;
            if (Camera.main.TryGetComponent(out fridgeCamera)) fridgeCamera.SetStartHeight(startViewHeight);
            LockCamera();
        }

        // KTH_Food가 Start에서 감염 면적을 재기 전에 자리를 옮겨야 하므로 Awake에서 부른다.
        void ArrangeFoods()
        {
            placement = FoodPlacement_HTY.Load();
            if (placement == null) return;
            List<KTH_Food> foods = FindFoods();
            placement.AddMissing(foods);
            if (shelves != null) shelfLayout = new JunFoodLayout(shelves, placement, foods);
            else placement.Arrange(foods.Select(placement.Measure).ToList());
        }

        /// <summary>저장한 일차에서 이어서 시작한다. Start보다 먼저 불러야 한다.</summary>
        public void Restore(int day) => Day = Mathf.Max(1, day);

        /// <summary>날짜는 그대로 두고 균사, 음식, 수분을 처음으로 돌려 오늘을 다시 시작한다. 튜토리얼이 끝날 때 쓴다.</summary>
        public void RestartDay() => IsRestarting = true;

        IEnumerator Start()
        {
            book = hud.GetComponent<FoodBook_HTY>();
            VisualElement root = hud.GetComponent<UIDocument>().rootVisualElement;
            ending = new EndingView_HTY(root);
            CreateSlots();
            foodManager = KTH_FoodManager.Instance;
            foodManager.FullyInfected += TryBlueMold;

            yield return null; // 저장한 노드와 수분이 되돌아온 뒤에 시작한다
            DishSO_HTY last = null;
            while (true)
            {
                Current = PickDish(last);
                if (Current == null)
                {
                    yield return new WaitForSeconds(1f); // 냉장고에 재료가 생길 때까지 기다린다.
                    continue;
                }
                last = Current;
                glow.Show(Current, book);
                network.Day.Play();
                while (!network.Day.IsOver && !IsRestarting) yield return null;
                glow.Hide();
                if (IsRestarting)
                {
                    Current = null;
                    yield return ResetFridge(Day);
                    IsRestarting = false;
                    continue;
                }

                Serve(Current);
                Current = null;
                yield return ShowTaking();
                while (hud.IsKilling) yield return null; // 줄어드는 승객이 노드 창이나 엔딩에 겹치지 않게 한다
                int lastDay = Rules.lastDay;
                if (hud.Survivors == 0 || (lastDay > 0 && Day >= lastDay))
                {
                    End();
                    break;
                }
                if (Day <= Rules.sureNodeDays) link.EnsureOneNode();
                yield return link.ShowNodes(); // 노드는 하루가 끝난 뒤에만 찍는다
                yield return GoNextDay();
            }
        }

        void OnDestroy()
        {
            if (IsEnded) Time.timeScale = 1f; // 엔딩에서 씬을 떠나도 다음 씬이 멈춰 있지 않게 한다.
            if (foodManager != null) foodManager.FullyInfected -= TryBlueMold;
        }

        // 지금 닿을 수 있는 재료로 된 요리를 먼저, 그중 오늘 등급과 재료 수에 가까운 요리를 고른다.
        // 같은 요리가 연달아 나오지 않게 하되, 만들 수 있는 요리가 하나뿐이면 다시 낸다.
        DishSO_HTY PickDish(DishSO_HTY last)
        {
            List<KTH_Food> foods = FindFoods();
            List<KTH_Food> open = foods.FindAll(CanReach);
            List<DishSO_HTY> dishes = menuList.dishes.FindAll(dish => dish != null
                && dish.Ingredients.Any(i => i != null && foods.Exists(food => IsSame(food, i))));
            if (dishes.Count > 1) dishes.Remove(last);
            KeepNearest(dishes, dish => dish.Ingredients.Count(i => i != null && !open.Exists(food => IsSame(food, i))));
            // 새로 뚫은 깊은 층의 재료가 든 요리를 먼저 주문한다. 깊은 층일수록 승객이 많이 준다.
            KeepNearest(dishes, dish => -dish.Ingredients.Max(i => i == null ? 0 : open.Where(food => IsSame(food, i)).Select(food => food.Floor).DefaultIfEmpty(0).Max()));
            KeepNearest(dishes, GetGradeGap);
            int wanted = Rules.menuStart + (Day - 1) / Mathf.Max(1, Rules.menuEvery);
            KeepNearest(dishes, dish => Mathf.Abs(dish.Ingredients.Count(i => i != null) - wanted));
            return dishes.Count > 0 ? dishes[Random.Range(0, dishes.Count)] : null;
        }

        static void KeepNearest(List<DishSO_HTY> dishes, Func<DishSO_HTY, int> getGap)
        {
            if (dishes.Count == 0) return;
            int nearest = dishes.Min(getGap);
            dishes.RemoveAll(dish => getGap(dish) > nearest);
        }

        // 뚫지 않은 층이나 뿌리 없이는 못 여는 껍질 속의 음식은 아직 썩힐 수 없다.
        bool CanReach(KTH_Food food) =>
            (shelves == null || food.Floor <= shelves.OpenFloor) && (food.Shell <= 0f || network.HasRoot);

        // 오늘 나와야 할 등급에서 벗어난 정도. 범위 안이면 0이다.
        int GetGradeGap(DishSO_HTY dish)
        {
            if (dayGrades.Count == 0) return 0;
            DayGrade today = dayGrades[Mathf.Min(Day, dayGrades.Count) - 1];
            return Mathf.Max(0, today.min - dish.Grade, dish.Grade - today.max);
        }

        // 다 썩은 치즈에 확률로 푸른 곰팡이가 핀다.
        void TryBlueMold(KTH_Food food)
        {
            if (!string.Equals(food.FoodId, blueMoldFoodId, StringComparison.OrdinalIgnoreCase)) return;
            if (Random.value >= blueMoldChance) return;
            food.gameObject.AddComponent<BlueMold_HTY>();
        }

        /// <summary>
        /// 빛나던 재료를 냉장고에서 모두 가져가고, 다 썩은 재료마다 생존 인간 수를 줄이고 영양을 더 준다.
        /// 푸른 곰팡이가 핀 재료가 하나라도 있으면 아무도 죽지 않는다.
        /// </summary>
        void Serve(DishSO_HTY dish)
        {
            List<KTH_Food> foods = FindFoods();
            bool isBlue = false;
            int infection = 0, count = 0, mutated = 0;
            float bonus = 0f;
            taken = new List<KTH_Food>();
            foreach (IngredientSO_HTY ingredient in dish.Ingredients.Where(i => i != null).Distinct())
            {
                count++;
                List<KTH_Food> same = foods.FindAll(f => IsSame(f, ingredient));
                // 레시피 북에 없어서 빛나지 않은 재료는 하나만 가져간다.
                if (!book.IsInfected(ingredient.Id) && same.Count > 1) same.RemoveRange(1, same.Count - 1);
                bool isMutated = false;
                foreach (KTH_Food food in same)
                {
                    taken.Add(food);
                    if (BlueMold_HTY.IsOn(food)) isBlue = true;
                    else if (food.IsFullyInfected)
                    {
                        isMutated = true;
                        infection += Mathf.RoundToInt(food.Row?.lost ?? 0f);
                        if (food.Row != null) bonus += food.Row.nutrition * food.Zone.reward * Rules.menuBonus;
                    }
                }
                if (isMutated) mutated++; // 재료마다 하나라도 다 썩었으면 메뉴를 모두 썩힌 것으로 친다
            }
            foreach (KTH_Food food in taken) KeepFromRats(food); // 컷신은 이렇게 꺼진 음식을 보고 시작한다

            if (isBlue) return;
            hud.Survivors -= Mathf.Min(infection, hud.Survivors);
            if (mutated == count) bonus *= Rules.perfectScale;
            if (bonus > 0f) network.Day.GiveNutrition(bonus);
        }

        // 그림자 컷신이 나오면 끝나자마자 넘어가고, 나오지 않으면 손이 재료를 꺼내 가는 모습을 보여 준다.
        IEnumerator ShowTaking()
        {
            yield return null; // 컷신은 주문이 사라진 프레임의 끝에 시작된다
            if (KTH_ShadowCutscene.IsPlaying)
            {
                while (KTH_ShadowCutscene.IsPlaying) yield return null;
                yield return null; // 컷신이 잠시 되돌려 둔 남은 승객 수가 제 값을 찾을 때까지
                foreach (KTH_Food food in taken)
                    if (food != null) Destroy(food.gameObject);
                yield break;
            }
            Coroutine taking = StartCoroutine(TakeAway(taken));
            yield return new WaitForSeconds(restTime); // 엔딩 전에도 줄어든 결과를 볼 시간을 준다.
            yield return taking;
        }

        IEnumerator TakeAway(List<KTH_Food> foods)
        {
            var hands = new List<Coroutine>();
            List<KTH_Food> pulled = KTH_ShadowCutscene.PickPulled(foods, MaxHands);
            foreach (KTH_Food food in foods.Except(pulled)) Vanish(food);
            foreach (KTH_Food food in pulled)
            {
                hands.Add(StartCoroutine(hand.Take(food)));
                yield return new WaitForSeconds(HandDelay);
            }
            foreach (Coroutine take in hands) yield return take;
        }

        static void Vanish(KTH_Food food)
        {
            var renderer = food.GetComponent<SpriteRenderer>();
            DOTween.ToAlpha(() => renderer.color, color => renderer.color = color, 0f, VanishTime)
                .SetTarget(food.transform).SetLink(food.gameObject).OnComplete(() => Destroy(food.gameObject));
        }

        // 사람이 가져가는 동안 쥐가 먹어 없애지 못하게 한다. 꺼진 KTH_Food는 쥐가 찾지 않는다.
        static void KeepFromRats(KTH_Food food)
        {
            food.enabled = false;
            if (food.TryGetComponent(out RatFood_JCY ratFood)) Destroy(ratFood);
            food.transform.DOKill();
        }

        void CreateSlots()
        {
            var spares = new GameObject("FoodSpares_HTY").transform;
            spares.gameObject.SetActive(false); // 꺼진 곳에 복제하면 음식으로 등록되지 않는다.
            foreach (KTH_Food food in shelfLayout?.Candidates ?? FindFoods())
            {
                KTH_Food spare = Instantiate(food, spares, true);
                spare.name = food.name;
                var slot = new Slot { food = food, spare = spare, parent = food.transform.parent };
                if (placement != null)
                {
                    slot.item = shelfLayout?.GetItem(food) ?? placement.Measure(food);
                    slot.item.target = spare.transform;
                }
                slots.Add(slot);
            }
        }

        static void Fill(Slot slot)
        {
            slot.food = Instantiate(slot.spare, slot.parent, true);
            slot.food.name = slot.spare.name;
        }

        /// <summary>노드 창 가운데의 캐릭터만 남기고 화면을 닫은 뒤, 그 캐릭터가 시작 자리에 선 다음 날을 연다.</summary>
        IEnumerator GoNextDay()
        {
            yield return transition.Close(link.Panel);
            link.Panel.CloseNow();
            RestoreFridge(Day + 1);
            yield return null;
            yield return transition.Open(Day, virus, Camera.main);
        }

        /// <summary>화면을 서서히 어둡게 덮은 동안 냉장고를 처음 상태로 돌리고, 날짜를 띄우며 day일차를 연다.</summary>
        IEnumerator ResetFridge(int day)
        {
            yield return transition.Darken();
            RestoreFridge(day);
            yield return null;
            yield return transition.Brighten(day);
        }

        void RestoreFridge(int day)
        {
            ResetFoods();
            link.StartNewDay();
            JuiceFx_HTY.Clear();
            rats.Respawn();
            if (fridgeCamera != null) fridgeCamera.ResetView();
            LockCamera();
            Day = day;
        }

        // 자리를 다시 섞는 날에는 모두 새것으로 바꾸고, 아니면 빈자리와 감염되었거나 쥐가 갉아먹은 음식만 새것으로 바꾼다.
        void ResetFoods()
        {
            bool shuffle = placement != null && placement.ShuffleEveryDay;
            if (shuffle && shelfLayout != null) shelfLayout.Shuffle();
            else if (shuffle) placement.Arrange(slots.Select(slot => slot.item));
            foreach (Slot slot in slots)
            {
                if (slot.food != null)
                {
                    bool isFresh = !shuffle && !slot.food.IsInfected && slot.food.transform.localScale == slot.spare.transform.localScale;
                    if (isFresh) continue;
                    Destroy(slot.food.gameObject);
                }
                if (slot.spare.gameObject.activeSelf) Fill(slot);
            }
        }

        void End()
        {
            IsEnded = true;
            Time.timeScale = 0f; // 씬을 떠날 때 OnDestroy가 푼다.
            bool isHappy = hud.Survivors == 0;
            KTH_EndingVideo.Play(() =>
            {
                if (isHappy) ending.ShowHappy(Day);
                else ending.ShowBad(Day, hud.Survivors);
            });
            Ended?.Invoke(isHappy);
        }

        static List<KTH_Food> FindFoods() => FindObjectsByType<KTH_Food>(FindObjectsSortMode.None).ToList();

        static bool IsSame(KTH_Food food, IngredientSO_HTY ingredient) =>
            string.Equals(food.FoodId, ingredient.Id, StringComparison.OrdinalIgnoreCase);
    }
}
