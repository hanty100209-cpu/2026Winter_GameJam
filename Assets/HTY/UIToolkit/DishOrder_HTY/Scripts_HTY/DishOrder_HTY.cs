using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HTY.Fridge;
using UnityEngine;
using UnityEngine.UIElements;
using Random = UnityEngine.Random;

namespace HTY.Hud
{
    /// <summary>
    /// 사람들이 주문하는 요리. 무작위 요리를 메뉴판으로 잠깐 보여 준 뒤 제한 시간을 재고, 시간이 끝나면 사람이 냉장고에서 그 재료를 꺼내 간다.
    /// 꺼내 간 재료가 변이(완전 감염)되어 있으면 감염도만큼 생존 인간 수가 줄고, 0이 되면 끝난다.
    /// 재료의 자리는 고정이고, 다음 주문 전에 사람이 새 재료를 같은 자리에 다시 채운다.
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
        const string DayShownClass = "day--shown";
        const float DayFadeTime = 0.5f; // DishOrder_HTY.uss의 .day transition과 같아야 한다
        const float HandDelay = 0.25f; // 여러 재료를 옮길 때 손 사이의 간격

        [SerializeField] GameHud_HTY hud;
        [Tooltip("이 목록에서 무작위로 고른다. 냉장고에 재료가 하나도 없는 요리는 나오지 않는다")]
        [SerializeField] MenuList_HTY menuList;
        [SerializeField] KthLink_HTY link;

        [Header("일차")]
        [Tooltip("하루에 받는 주문 수. 다 받으면 다음 날로 넘어간다")]
        [SerializeField, Min(1)] int ordersPerDay = 5;
        [Tooltip("하루가 끝났다는 화면과 다음 날 화면을 각각 보여 주는 시간 (초)")]
        [SerializeField, Min(0.5f)] float dayScreenTime = 2.5f;

        [Header("시간 (초)")]
        [Tooltip("주문이 들어왔을 때 메뉴판을 보여 주는 시간. 메뉴판이 닫힌 뒤에 제한 시간이 흐른다. 0이면 메뉴판을 띄우지 않는다")]
        [SerializeField, Min(0f)] float menuTime = 5f;
        [Tooltip("요리 하나의 제한 시간")]
        [SerializeField, Min(1f)] float timeLimit = 60f;
        [Tooltip("이만큼 남으면 빨갛게 표시한다")]
        [SerializeField, Min(0f)] float urgentTime = 10f;
        [Tooltip("결과를 보여 주고 사람이 재료를 다시 채우러 올 때까지의 시간")]
        [SerializeField, Min(0f)] float restTime = 4f;

        [Header("재료")]
        [Tooltip("켜면 다음 주문 전에 사람이 가져간 재료를 같은 자리에 새것으로 채운다")]
        [SerializeField] bool refill = true;
        [SerializeField] FridgeHand_HTY hand = new FridgeHand_HTY();

        readonly List<KTH_Food> refills = new List<KTH_Food>(); // 꺼 둔 새 재료. 다음 주문 전에 채운다.
        FoodBook_HTY book;
        MenuBoard_HTY menuBoard;
        VisualElement card, image, ingredients, timer, fill, endPanel, dayScreen;
        Label captionLabel, nameLabel, timeLabel, resultLabel, dayTitle, dayText;
        Coroutine taking;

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

        /// <summary>생존 인간 수가 0이 되었을 때.</summary>
        public event Action Ended;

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
            book.KnownFoodsChanged += RefreshIngredients;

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

                if (menuTime > 0f) menuBoard.Show(Current, menuTime, image);
                while (menuBoard.IsShowing) yield return null;
                RevealCard();

                for (; TimeLeft > 0f; TimeLeft -= TimerPaused ? 0f : Time.deltaTime)
                {
                    RefreshTimer();
                    yield return null;
                }
                TimeLeft = 0f;

                Serve(Current);
                Current = null;
                if (hud.Survivors == 0)
                {
                    End();
                    break;
                }
                yield return new WaitForSeconds(restTime);
                yield return taking;
                yield return OrderCount < ordersPerDay ? Refill() : StartNextDay();
            }
        }

        void OnDestroy()
        {
            if (book != null) book.KnownFoodsChanged -= RefreshIngredients;
        }

        void BindUI()
        {
            VisualElement root = hud.GetComponent<UIDocument>().rootVisualElement;
            card = root.Q("order-card");
            image = root.Q("order-image");
            ingredients = root.Q("order-ingredients");
            timer = root.Q("order-timer");
            fill = root.Q("order-fill");
            endPanel = root.Q("order-end");
            dayScreen = root.Q("day-screen");
            dayTitle = root.Q<Label>("day-title");
            dayText = root.Q<Label>("day-text");
            captionLabel = root.Q<Label>("order-caption");
            nameLabel = root.Q<Label>("order-name");
            timeLabel = root.Q<Label>("order-time");
            resultLabel = root.Q<Label>("order-result");
            card.RegisterCallback<ClickEvent>(e => ReopenMenu());
        }

        // 주문 카드를 누르면 메뉴판을 다시 보여 준다. 보는 동안에도 제한 시간은 흐른다.
        void ReopenMenu()
        {
            if (Current == null || menuTime <= 0f || menuBoard.IsShowing) return;
            menuBoard.Show(Current, menuTime, image);
        }

        // 같은 요리가 연달아 나오지 않게 하되, 만들 수 있는 요리가 하나뿐이면 다시 낸다.
        DishSO_HTY PickDish(DishSO_HTY last)
        {
            List<KTH_Food> foods = FindFoods();
            List<DishSO_HTY> dishes = menuList.dishes.FindAll(dish => dish != null
                && dish.Ingredients.Any(i => i != null && foods.Exists(food => IsSame(food, i))));
            if (dishes.Count > 1) dishes.Remove(last);
            return dishes.Count > 0 ? dishes[Random.Range(0, dishes.Count)] : null;
        }

        /// <summary>냉장고에서 재료를 가져가고, 변이된 재료의 감염도만큼 생존 인간 수를 줄인다.</summary>
        void Serve(DishSO_HTY dish)
        {
            List<KTH_Food> foods = FindFoods();
            var mutated = new List<string>();
            int infection = 0;
            var taken = new List<KTH_Food>();
            foreach (IngredientSO_HTY ingredient in dish.Ingredients)
            {
                if (ingredient == null) continue;
                // 같은 재료가 여러 개면 가장 많이 감염된 것을 가져간다.
                KTH_Food food = foods.Where(f => IsSame(f, ingredient)).OrderByDescending(f => f.InfectionRatio).FirstOrDefault();
                if (food == null) continue;
                foods.Remove(food);
                if (food.IsFullyInfected)
                {
                    mutated.Add(ingredient.DisplayName);
                    infection += ingredient.Infection;
                }
                taken.Add(food);
            }
            taking = StartCoroutine(TakeAway(taken));

            int lost = Mathf.Min(infection, hud.Survivors);
            hud.Survivors -= lost;
            ShowResult(mutated, lost);
        }

        IEnumerator TakeAway(List<KTH_Food> foods)
        {
            if (refill)
            {
                foreach (KTH_Food food in foods) refills.Add(CreateFresh(food));
            }
            var hands = new List<Coroutine>();
            foreach (KTH_Food food in foods)
            {
                hands.Add(StartCoroutine(hand.Take(food)));
                yield return new WaitForSeconds(HandDelay);
            }
            foreach (Coroutine take in hands) yield return take;
        }

        // 감염 상태는 복사되지 않으므로 깨끗한 새 재료가 된다.
        static KTH_Food CreateFresh(KTH_Food food)
        {
            KTH_Food fresh = Instantiate(food, food.transform.parent);
            fresh.name = food.name;
            fresh.gameObject.SetActive(false);
            return fresh;
        }

        IEnumerator Refill()
        {
            if (refills.Count == 0) yield break;
            resultLabel.RemoveFromClassList(LossClass);
            resultLabel.text = "사람이 냉장고를 다시 채우는 중…";

            var placing = new List<Coroutine>();
            foreach (KTH_Food food in refills)
            {
                placing.Add(StartCoroutine(hand.Place(food)));
                yield return new WaitForSeconds(HandDelay);
            }
            refills.Clear();
            foreach (Coroutine place in placing) yield return place;
        }

        /// <summary>화면을 덮은 동안 냉장고를 처음 상태로 돌리고 다음 날로 넘어간다.</summary>
        IEnumerator StartNextDay()
        {
            dayTitle.text = $"{Day}일차 끝";
            dayText.text = "사람이 냉장고를 청소합니다\n균사는 사라지고 찍은 특성만 남습니다";
            dayScreen.pickingMode = PickingMode.Position; // 덮여 있는 동안 뒤쪽이 눌리지 않게 한다.
            dayScreen.AddToClassList(DayShownClass);
            yield return new WaitForSeconds(DayFadeTime);

            card.AddToClassList(HiddenClass);
            ResetFoods();
            link.StartNewDay();
            if (Camera.main.TryGetComponent(out FridgeCamera_HTY fridgeCamera)) fridgeCamera.ResetView();
            yield return new WaitForSeconds(dayScreenTime);

            Day++;
            OrderCount = 0;
            dayTitle.text = $"{Day}일차";
            dayText.text = $"생존 인간 {hud.Survivors}명";
            yield return new WaitForSeconds(dayScreenTime);

            dayScreen.RemoveFromClassList(DayShownClass);
            yield return new WaitForSeconds(DayFadeTime);
            dayScreen.pickingMode = PickingMode.Ignore;
        }

        // 가져간 재료를 채우고, 감염된 음식은 모두 새것으로 바꾼다.
        void ResetFoods()
        {
            foreach (KTH_Food food in FindFoods())
            {
                if (!food.IsInfected) continue;
                refills.Add(CreateFresh(food));
                Destroy(food.gameObject);
            }
            foreach (KTH_Food food in refills) food.gameObject.SetActive(true);
            refills.Clear();
        }

        void End()
        {
            IsEnded = true;
            endPanel.RemoveFromClassList(HiddenClass);
            Debug.Log("끝: 생존 인간 수가 0이 되었습니다.", this);
            Ended?.Invoke();
        }

        void ShowOrder()
        {
            TimeLeft = timeLimit;
            RefreshTimer();
            captionLabel.text = $"{Day}일차 · 주문 {OrderCount}/{ordersPerDay}";
            nameLabel.text = Current.DisplayName;
            image.style.backgroundImage = new StyleBackground(Current.Image);
            timer.RemoveFromClassList(HiddenClass);
            resultLabel.AddToClassList(HiddenClass);
            card.AddToClassList(AwayClass); // 메뉴판이 날아와 닿으면 나타난다.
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
            fill.style.width = Length.Percent(100f * TimeLeft / timeLimit);
            timeLabel.text = $"{Mathf.CeilToInt(TimeLeft)}초";
            card.EnableInClassList(UrgentClass, TimeLeft <= urgentTime);
        }

        void ShowResult(List<string> mutated, int lost)
        {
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
