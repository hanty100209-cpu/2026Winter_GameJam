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
    /// 사람들이 주문하는 요리. 무작위 요리를 책 모양 메뉴판으로 보여 주고, 책을 덮으면 왼쪽 위 패널에 요리와 남은 시간을 띄우고 재료를 빛나게 하고, 시간이 끝나면 사람이 냉장고에서 그 재료를 꺼내 간다.
    /// 꺼내 간 재료가 변이(완전 감염)되어 있으면 감염도만큼 생존 인간 수가 줄고, 기한 안에 0이 되면 해피 엔딩, 기한이 지나도 남아 있으면 배드 엔딩이다.
    /// 단, 완전히 감염된 치즈에는 확률로 푸른 곰팡이가 피고, 그것이 하나라도 들어간 요리는 맛있어져서 아무도 죽지 않는다.
    /// 재료의 자리는 하루가 시작할 때 난이도에 맞춰 무작위로 정해지고(FoodPlacement_HTY), 가져가거나 쥐가 먹은 재료는 다음 주문 전에 사람이 같은 자리에 다시 채운다.
    /// 주문을 정해진 수만큼 받으면 하루가 끝난다. 다음 날에는 균사와 음식이 처음으로 돌아가고 찍은 특성만 남는다.
    /// </summary>
    public class DishOrder_HTY : MonoBehaviour
    {
        const string HiddenClass = "hidden";
        const string AwayClass = "order--away"; // 자리는 잡고 있지만 보이지 않는다
        const string PopClass = "order--pop";
        const long PopTime = 120; // 패널이 커졌다가 돌아오기까지의 시간 (밀리초)
        const string UrgentClass = "order--urgent";
        const string LossClass = "order__result--loss";
        const string BlueClass = "order__result--blue";
        const string NoticeShownClass = "notice--shown";
        const string GlowPrefabName = "IngredientGlow_HTY";
        const string RatsPrefabName = "RatSpawner_HTY";
        const string DayShownClass = "day--shown";
        const float DayFadeTime = 0.5f; // DishOrder_HTY.uss의 .day transition과 같아야 한다
        const float HandDelay = 0.25f; // 여러 재료를 옮길 때 손 사이의 간격
        const float MaxRefillDelay = 1.5f; // 채울 재료가 많아도 마지막 손은 이 시간 안에 들어온다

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

        [Header("사람")]
        [Tooltip("게임을 시작할 때의 생존 인간 수. HUD의 Survivors 대신 이 값을 쓴다")]
        [SerializeField, Min(1)] int startSurvivors = 500;

        [Header("푸른 곰팡이")]
        [Tooltip("푸른 곰팡이가 피는 재료의 ID. 다른 재료에는 피지 않는다")]
        [SerializeField] string blueMoldFoodId = "Cheese";
        [Tooltip("위 재료가 완전히 감염될 때 푸른 곰팡이가 될 확률. 푸른 곰팡이가 든 요리로는 아무도 죽지 않는다")]
        [SerializeField, Range(0f, 1f)] float blueMoldChance = 0.1f;
        [Tooltip("푸른 곰팡이 알림을 보여 주는 시간 (초)")]
        [SerializeField, Min(0.5f)] float blueNoticeTime = 4f;

        [Header("일차")]
        [Tooltip("하루에 받는 주문 수. 다 받으면 다음 날로 넘어간다")]
        [SerializeField, Min(1)] int ordersPerDay = 5;
        [Tooltip("이 일차의 마지막 주문까지 사람을 모두 없애지 못하면 배드 엔딩이 된다")]
        [SerializeField, Min(1)] int lastDay = 10;
        [Tooltip("하루가 끝났다는 화면과 다음 날 화면을 각각 보여 주는 시간 (초)")]
        [SerializeField, Min(0.5f)] float dayScreenTime = 2.5f;

        [Tooltip("일차별 요리 등급. 위에서부터 1일차, 2일차이고 마지막 줄은 그 뒤로 계속 쓴다")]
        [SerializeField] List<DayGrade> dayGrades = new List<DayGrade>
        {
            new DayGrade { min = 1, max = 2 },
            new DayGrade { min = 2, max = 3 },
            new DayGrade { min = 3, max = 4 },
            new DayGrade { min = 4, max = 5 }
        };

        [Header("화면")]
        [Tooltip("주문이 들어오면 책 모양 메뉴판을 띄운다. 책이 떠 있는 동안 게임이 멈추고, 책을 덮은 뒤에 제한 시간이 흐른다")]
        [SerializeField] bool showMenu = true;

        [Header("시간 (초)")]
        [Tooltip("요리 하나의 제한 시간")]
        [SerializeField, Min(1f)] float timeLimit = 60f;
        [Tooltip("이만큼 남으면 빨갛게 표시한다")]
        [SerializeField, Min(0f)] float urgentTime = 10f;
        [Tooltip("결과를 보여 주고 사람이 재료를 다시 채우러 올 때까지의 시간")]
        [SerializeField, Min(0f)] float restTime = 4f;

        [Header("재료")]
        [Tooltip("켜면 다음 주문 전에 가져갔거나 쥐가 먹은 재료를 같은 자리에 새것으로 채운다")]
        [SerializeField] bool refill = true;
        [SerializeField] FridgeHand_HTY hand = new FridgeHand_HTY();

        readonly List<Slot> slots = new List<Slot>();
        FoodBook_HTY book;
        MenuBoard_HTY menuBoard;
        Button skipButton;
        VisualElement card, image, ingredients, timer, fill, dayScreen, blueNotice, blueImage;
        Label captionLabel, nameLabel, timeLabel, resultLabel, nextDayLabel, dayTitle, dayText, blueTitle, blueText;
        Coroutine taking;
        FoodPlacement_HTY placement;
        JunFoodLayout shelfLayout;
        EndingView_HTY ending;
        KTH_FoodManager foodManager;
        IVisualElementScheduledItem noticeHiding;
        bool isPaused; // 메뉴판이나 엔딩 때문에 게임을 멈춘 동안 true

        /// <summary>며칠째인지. 1부터 시작한다.</summary>
        public int Day { get; private set; } = 1;
        /// <summary>오늘 받은 주문 수.</summary>
        public int OrderCount { get; private set; }
        /// <summary>지금 주문된 요리. 주문이 없으면 null.</summary>
        public DishSO_HTY Current { get; private set; }
        public float TimeLeft { get; private set; }
        public bool IsEnded { get; private set; }

        /// <summary>true인 동안 새 주문을 받지 않는다. 튜토리얼에서 쓴다.</summary>
        public bool OrdersPaused { get; set; }
        /// <summary>true인 동안 주문의 제한 시간이 흐르지 않는다. 튜토리얼에서 쓴다.</summary>
        public bool TimerPaused { get; set; }
        /// <summary>true인 동안 주문이 들어와도 메뉴판이 저절로 뜨지 않고 주문 카드만 나온다. 카드를 눌러 여는 것은 된다. 튜토리얼에서 쓴다.</summary>
        public bool AutoMenuPaused { get; set; }

        /// <summary>엔딩이 나올 때. 해피 엔딩이면 true.</summary>
        public event Action<bool> Ended;

        void Awake()
        {
            hud.Survivors = startSurvivors;
            if (glow == null) glow = Instantiate(Resources.Load<IngredientGlow_HTY>(GlowPrefabName));
            if (rats == null) rats = Instantiate(Resources.Load<RatSpawner_HTY>(RatsPrefabName));
            MoveStart();
            ArrangeFoods();
        }

        // KTH_MyceliumNetwork는 Start에서 자기 위치에 첫 마디를 만든다. 균사를 그리는 자식 캔버스는 냉장고에 맞춰져 있으므로 제자리에 둔다.
        void MoveStart()
        {
            Transform start = FindFirstObjectByType<KTH_MyceliumNetwork>().transform;
            Transform canvas = start.GetComponentInChildren<KTH_MyceliumCanvas>().transform;
            Vector3 canvasPosition = canvas.position;
            start.position = new Vector3(start.position.x, startHeight, start.position.z);
            canvas.position = canvasPosition;
            if (Camera.main.TryGetComponent(out FridgeCamera_HTY fridgeCamera)) fridgeCamera.SetStartHeight(startViewHeight);
        }

        // KTH_Food가 Start에서 감염 면적을 재기 전에 자리를 옮겨야 하므로 Awake에서 부른다.
        void ArrangeFoods()
        {
            placement = FoodPlacement_HTY.Load();
            if (placement == null) return;
            List<KTH_Food> foods = FindFoods();
            placement.AddMissing(foods);
            var shelves = FindFirstObjectByType<JunShelfSystem>();
            if (shelves != null) shelfLayout = new JunFoodLayout(shelves, placement, foods);
            else placement.Arrange(foods.Select(placement.Measure).ToList());
        }

        /// <summary>오늘 끝까지 마친 주문 수. 진행 중인 주문은 세지 않는다.</summary>
        public int CompletedOrders => Current != null ? OrderCount - 1 : OrderCount;

        /// <summary>
        /// 저장한 일차와 주문 수에서 이어서 시작한다. Start보다 먼저 불러야 한다.
        /// 그날 주문을 다 마친 기록이면 다음 날로 넘기고 true를 돌려준다.
        /// </summary>
        public bool Restore(int day, int completedOrders)
        {
            bool isDayOver = completedOrders >= ordersPerDay;
            Day = Mathf.Max(1, day) + (isDayOver ? 1 : 0);
            OrderCount = isDayOver ? 0 : Mathf.Max(0, completedOrders);
            return isDayOver;
        }

        IEnumerator Start()
        {
            book = hud.GetComponent<FoodBook_HTY>();
            menuBoard = hud.GetComponent<MenuBoard_HTY>();
            BindUI();
            CreateSlots();
            book.KnownFoodsChanged += RefreshIngredients;
            foodManager = KTH_FoodManager.Instance;
            foodManager.FullyInfected += TryBlueMold;

            DishSO_HTY last = null;
            while (true)
            {
                while (OrdersPaused) yield return null;
                Current = PickDish(last);
                if (Current == null)
                {
                    card.AddToClassList(HiddenClass);
                    yield return new WaitForSeconds(1f); // 냉장고에 재료가 생길 때까지 기다린다.
                    continue;
                }
                last = Current;
                OrderCount++;
                ShowOrder();

                if (showMenu && !AutoMenuPaused) menuBoard.Show(Current);
                while (menuBoard.IsShowing)
                {
                    SetPaused(true);
                    yield return null;
                }
                SetPaused(false);
                RevealCard();
                glow.Show(Current, book);
                WarnBlueMoldInOrder();

                for (; TimeLeft > 0f; TimeLeft -= TimerPaused ? 0f : Time.deltaTime)
                {
                    RefreshTimer();
                    yield return null;
                }
                TimeLeft = 0f;
                glow.Hide();

                Serve(Current);
                Current = null;
                yield return new WaitForSeconds(restTime); // 엔딩 전에도 줄어든 결과를 볼 시간을 준다.
                yield return taking;
                if (hud.Survivors == 0 || (Day >= lastDay && OrderCount >= ordersPerDay))
                {
                    End();
                    break;
                }
                yield return OrderCount < ordersPerDay ? Refill() : StartNextDay();
            }
        }

        // 메뉴판을 읽는 동안 영양과 수분이 오르거나 균사와 쥐가 움직이지 않게 한다.
        void SetPaused(bool paused)
        {
            if (!paused && !isPaused) return; // 증강 창이 멈춰 둔 시간을 풀지 않는다
            isPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
        }

        void OnDestroy()
        {
            SetPaused(false); // 책을 보던 중에 씬을 떠나도 다음 씬이 멈춰 있지 않게 한다.
            if (book != null) book.KnownFoodsChanged -= RefreshIngredients;
            if (foodManager != null) foodManager.FullyInfected -= TryBlueMold;
        }

        void BindUI()
        {
            VisualElement root = hud.GetComponent<UIDocument>().rootVisualElement;
            card = root.Q("order-card");
            image = root.Q("order-image");
            ingredients = root.Q("order-ingredients");
            timer = root.Q("order-timer");
            fill = root.Q("order-fill");
            ending = new EndingView_HTY(root);
            blueNotice = root.Q("blue-notice");
            blueImage = root.Q("blue-image");
            blueTitle = root.Q<Label>("blue-title");
            blueText = root.Q<Label>("blue-text");
            noticeHiding = blueNotice.schedule.Execute(() => blueNotice.RemoveFromClassList(NoticeShownClass));
            dayScreen = root.Q("day-screen");
            dayTitle = root.Q<Label>("day-title");
            dayText = root.Q<Label>("day-text");
            captionLabel = root.Q<Label>("order-caption");
            nameLabel = root.Q<Label>("order-name");
            timeLabel = root.Q<Label>("order-time");
            resultLabel = root.Q<Label>("order-result");
            nextDayLabel = root.Q<Label>("order-next-day");
            card.RegisterCallback<ClickEvent>(e => ReopenMenu());
            skipButton = root.Q<Button>("order-skip");
            skipButton.RegisterCallback<ClickEvent>(e =>
            {
                e.StopPropagation(); // 카드를 누른 것으로 보고 메뉴판이 열리지 않게 한다
                SkipWait();
            });
        }

        /// <summary>남은 제한 시간을 건너뛰고 사람이 바로 재료를 가져가게 한다. 기다리는 중이 아니면 아무 일도 없다.</summary>
        public void SkipWait()
        {
            if (Current == null || TimerPaused || menuBoard.IsShowing) return;
            TimeLeft = 0f;
        }

        // 주문 카드를 누르면 메뉴판을 다시 보여 준다. 보는 동안에도 제한 시간은 흐른다.
        void ReopenMenu()
        {
            if (Current == null || !showMenu || menuBoard.IsShowing) return;
            menuBoard.Show(Current);
        }

        // 오늘 등급에 맞는 요리 중에서 고른다. 맞는 것이 없으면 등급이 가장 가까운 요리를 낸다.
        // 같은 요리가 연달아 나오지 않게 하되, 만들 수 있는 요리가 하나뿐이면 다시 낸다.
        DishSO_HTY PickDish(DishSO_HTY last)
        {
            List<KTH_Food> foods = FindFoods();
            List<DishSO_HTY> dishes = menuList.dishes.FindAll(dish => dish != null
                && dish.Ingredients.Any(i => i != null && foods.Exists(food => IsSame(food, i))));
            if (dishes.Count > 0)
            {
                int nearest = dishes.Min(GetGradeGap);
                dishes.RemoveAll(dish => GetGradeGap(dish) > nearest);
            }
            if (dishes.Count > 1) dishes.Remove(last);
            return dishes.Count > 0 ? dishes[Random.Range(0, dishes.Count)] : null;
        }

        // 오늘 나와야 할 등급에서 벗어난 정도. 범위 안이면 0이다.
        int GetGradeGap(DishSO_HTY dish)
        {
            if (dayGrades.Count == 0) return 0;
            DayGrade today = dayGrades[Mathf.Min(Day, dayGrades.Count) - 1];
            return Mathf.Max(0, today.min - dish.Grade, dish.Grade - today.max);
        }

        // 다 썩은 치즈에 확률로 푸른 곰팡이가 핀다. 지금 주문을 망치게 되면 미리 알려 준다.
        void TryBlueMold(KTH_Food food)
        {
            if (!string.Equals(food.FoodId, blueMoldFoodId, StringComparison.OrdinalIgnoreCase)) return;
            if (Random.value >= blueMoldChance) return;
            food.gameObject.AddComponent<BlueMold_HTY>();
            if (Current != null) WarnBlueMold(Current.Ingredients.Where(i => i != null && IsSame(food, i)), "에 푸른 곰팡이가 피었습니다");
        }

        // 전에 핀 푸른 곰팡이가 새 주문의 재료에 있으면 알려 준다.
        void WarnBlueMoldInOrder()
        {
            List<KTH_Food> blueFoods = FindFoods().FindAll(BlueMold_HTY.IsOn);
            WarnBlueMold(Current.Ingredients.Where(i => i != null && blueFoods.Exists(food => IsSame(food, i))), "에 푸른 곰팡이가 피어 있습니다");
        }

        void WarnBlueMold(IEnumerable<IngredientSO_HTY> ingredients, string state)
        {
            List<IngredientSO_HTY> blue = ingredients.Distinct().ToList();
            if (blue.Count == 0) return;
            ShowBlueNotice(blue[0], string.Join(", ", blue.Select(i => i.DisplayName)) + state,
                "사람은 푸른 곰팡이가 핀 재료부터 가져갑니다\n이대로면 요리가 맛있어져서 아무도 죽지 않습니다");
        }

        void ShowBlueNotice(IngredientSO_HTY ingredient, string title, string text)
        {
            blueImage.style.backgroundImage = new StyleBackground(ingredient.Image);
            blueTitle.text = title;
            blueText.text = text;
            blueNotice.AddToClassList(NoticeShownClass);
            noticeHiding.ExecuteLater((long)(blueNoticeTime * 1000f));
        }

        /// <summary>
        /// 냉장고에서 재료를 가져가고, 변이된 재료의 감염도만큼 생존 인간 수를 줄인다.
        /// 푸른 곰팡이가 핀 재료가 하나라도 있으면 아무도 죽지 않는다.
        /// </summary>
        void Serve(DishSO_HTY dish)
        {
            List<KTH_Food> foods = FindFoods();
            var mutated = new List<string>();
            IngredientSO_HTY blue = null;
            int infection = 0;
            var taken = new List<KTH_Food>();
            foreach (IngredientSO_HTY ingredient in dish.Ingredients)
            {
                if (ingredient == null) continue;
                // 같은 재료가 여러 개면 푸른 곰팡이가 핀 것을 먼저, 없으면 가장 많이 감염된 것을 가져간다.
                KTH_Food food = foods.Where(f => IsSame(f, ingredient)).OrderByDescending(BlueMold_HTY.IsOn).ThenByDescending(f => f.InfectionRatio).FirstOrDefault();
                if (food == null) continue;
                foods.Remove(food);
                if (BlueMold_HTY.IsOn(food)) blue = ingredient;
                else if (food.IsFullyInfected)
                {
                    mutated.Add(ingredient.DisplayName);
                    infection += ingredient.Infection;
                }
                taken.Add(food);
            }
            taking = StartCoroutine(TakeAway(taken));

            int lost = Mathf.Min(infection, hud.Survivors);
            if (blue != null)
            {
                ShowSaved(blue, lost);
                return;
            }
            hud.Survivors -= lost;
            ShowResult(mutated, lost);
        }

        IEnumerator TakeAway(List<KTH_Food> foods)
        {
            foreach (KTH_Food food in foods) KeepFromRats(food);
            var hands = new List<Coroutine>();
            foreach (KTH_Food food in foods)
            {
                hands.Add(StartCoroutine(hand.Take(food)));
                yield return new WaitForSeconds(HandDelay);
            }
            foreach (Coroutine take in hands) yield return take;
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

        IEnumerator Refill()
        {
            List<Slot> empty = slots.FindAll(slot => slot.food == null && slot.spare.gameObject.activeSelf);
            if (!refill || empty.Count == 0) yield break;
            resultLabel.RemoveFromClassList(LossClass);
            resultLabel.RemoveFromClassList(BlueClass);
            resultLabel.text = "사람이 냉장고를 다시 채우는 중…";

            var placing = new List<Coroutine>();
            float delay = Mathf.Min(HandDelay, MaxRefillDelay / empty.Count);
            foreach (Slot slot in empty)
            {
                Fill(slot);
                placing.Add(StartCoroutine(hand.Place(slot.food)));
                yield return new WaitForSeconds(delay);
            }
            foreach (Coroutine place in placing) yield return place;
        }

        /// <summary>화면을 덮은 동안 냉장고를 처음 상태로 돌리고 다음 날로 넘어간다.</summary>
        IEnumerator StartNextDay()
        {
            dayTitle.text = $"{Day}일차 끝";
            dayText.text = shelfLayout == null
                ? "사람이 냉장고를 청소합니다\n균사는 사라지고 찍은 특성만 남습니다"
                : "사람이 냉장고를 청소합니다\n찍은 특성과 선반의 손상은 그대로 남습니다";
            dayScreen.pickingMode = PickingMode.Position; // 덮여 있는 동안 뒤쪽이 눌리지 않게 한다.
            dayScreen.AddToClassList(DayShownClass);
            yield return new WaitForSeconds(DayFadeTime);

            card.AddToClassList(HiddenClass);
            ResetFoods();
            link.StartNewDay();
            JuiceFx_HTY.Clear();
            rats.Respawn();
            if (Camera.main.TryGetComponent(out FridgeCamera_HTY fridgeCamera)) fridgeCamera.ResetView();
            yield return new WaitForSeconds(dayScreenTime);

            Day++;
            OrderCount = 0;
            dayTitle.text = $"{Day}일차";
            dayText.text = $"생존 인간 {hud.Survivors}명\n" + (Day < lastDay ? $"{lastDay}일차가 끝나기 전에 모두 없애야 합니다" : "오늘이 마지막 날입니다");
            yield return new WaitForSeconds(dayScreenTime);

            dayScreen.RemoveFromClassList(DayShownClass);
            yield return new WaitForSeconds(DayFadeTime);
            dayScreen.pickingMode = PickingMode.Ignore;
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
            SetPaused(true); // 씬을 떠날 때 OnDestroy가 푼다.
            bool isHappy = hud.Survivors == 0;
            if (isHappy) ending.ShowHappy(Day);
            else ending.ShowBad(Day, hud.Survivors);
            Ended?.Invoke(isHappy);
        }

        void ShowOrder()
        {
            TimeLeft = timeLimit;
            RefreshTimer();
            captionLabel.text = $"{Day}/{lastDay}일차 · 주문 {OrderCount}/{ordersPerDay}";
            int left = ordersPerDay - OrderCount;
            nextDayLabel.text = left == 0 ? "오늘의 마지막 주문입니다" : Day < lastDay ? $"다음 날까지 남은 주문 {left}개" : $"마지막 날 · 남은 주문 {left}개";
            nameLabel.text = Current.DisplayName;
            image.style.backgroundImage = new StyleBackground(Current.Image);
            timer.RemoveFromClassList(HiddenClass);
            resultLabel.AddToClassList(HiddenClass);
            card.AddToClassList(AwayClass); // 책이 사라지면 나타난다.
            card.RemoveFromClassList(HiddenClass);
            RefreshIngredients();
        }

        void RevealCard()
        {
            card.RemoveFromClassList(AwayClass);
            card.AddToClassList(PopClass);
            card.schedule.Execute(() => card.RemoveFromClassList(PopClass)).ExecuteLater(PopTime);
        }

        // 레시피 북에 아직 없는 재료는 메뉴판처럼 물음표로 보여 준다.
        void RefreshIngredients()
        {
            if (Current == null) return;
            ingredients.Clear();
            foreach (IngredientSO_HTY ingredient in Current.Ingredients)
            {
                if (ingredient == null) continue;
                var icon = new VisualElement();
                icon.AddToClassList("order__ingredient");
                icon.style.backgroundImage = book.IsInfected(ingredient.Id)
                    ? new StyleBackground(ingredient.Image)
                    : new StyleBackground(book.UnknownImage);
                ingredients.Add(icon);
            }
        }

        void RefreshTimer()
        {
            fill.style.scale = new Scale(new Vector2(Mathf.Clamp01(TimeLeft / timeLimit), 1f));
            timeLabel.text = $"{Mathf.CeilToInt(TimeLeft)}초";
            card.EnableInClassList(UrgentClass, TimeLeft <= urgentTime);
            skipButton.EnableInClassList(HiddenClass, TimerPaused);
        }

        // 재료를 감염시켰는데도 사람이 줄지 않은 까닭을 알려 준다.
        void ShowSaved(IngredientSO_HTY blue, int saved)
        {
            ShowResult(new List<string>(), 0);
            resultLabel.AddToClassList(BlueClass);
            resultLabel.text = $"생존 인간 -0\n원인: {blue.DisplayName}에 핀 푸른 곰팡이";
            string reason = $"{blue.DisplayName}에 핀 푸른 곰팡이가 요리를 맛있게 만들었습니다";
            if (saved > 0) reason += $"\n다른 재료의 감염도 소용없어져 {saved}명이 살아남았습니다";
            StartCoroutine(ShowSavedNotice(blue, reason));
        }

        // 음식을 가져가는 컷신 동안에는 UI가 숨으므로, 컷신이 끝난 뒤에 보여 준다. 컷신은 이 프레임의 끝에서 시작한다.
        IEnumerator ShowSavedNotice(IngredientSO_HTY blue, string reason)
        {
            yield return null;
            while (KTH_ShadowCutscene.IsPlaying) yield return null;
            ShowBlueNotice(blue, "푸른 곰팡이 때문에 아무도 죽지 않았습니다", reason);
        }

        void ShowResult(List<string> mutated, int lost)
        {
            resultLabel.RemoveFromClassList(BlueClass);
            timer.AddToClassList(HiddenClass);
            resultLabel.RemoveFromClassList(HiddenClass);
            resultLabel.EnableInClassList(LossClass, lost > 0);
            resultLabel.text = mutated.Count > 0
                ? $"생존 인간 -{lost}\n변이된 재료: {string.Join(", ", mutated)}"
                : "변이된 재료가 없어 모두 무사합니다";
        }

        static List<KTH_Food> FindFoods() => FindObjectsByType<KTH_Food>(FindObjectsSortMode.None).ToList();

        static bool IsSame(KTH_Food food, IngredientSO_HTY ingredient) =>
            string.Equals(food.FoodId, ingredient.Id, StringComparison.OrdinalIgnoreCase);
    }
}
