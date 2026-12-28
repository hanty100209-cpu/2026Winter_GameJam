using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Random = UnityEngine.Random;

namespace HTY.Hud
{
    /// <summary>
    /// 사람들이 주문하는 요리. 무작위 요리를 메뉴판으로 잠깐 보여 준 뒤 제한 시간을 재고, 시간이 끝나면 냉장고에서 그 재료를 가져간다.
    /// 가져간 재료가 변이(완전 감염)되어 있으면 감염도만큼 생존 인간 수가 줄고, 0이 되면 끝난다.
    /// </summary>
    public class DishOrder_HTY : MonoBehaviour
    {
        const string HiddenClass = "hidden";
        const string UrgentClass = "order--urgent";
        const string LossClass = "order__result--loss";
        const float TakeSeconds = 0.4f;

        [SerializeField] GameHud_HTY hud;
        [Tooltip("이 목록에서 무작위로 고른다. 냉장고에 재료가 하나도 없는 요리는 나오지 않는다")]
        [SerializeField] MenuList_HTY menuList;

        [Header("시간 (초)")]
        [Tooltip("주문이 들어왔을 때 메뉴판을 보여 주는 시간. 메뉴판이 닫힌 뒤에 제한 시간이 흐른다. 0이면 메뉴판을 띄우지 않는다")]
        [SerializeField, Min(0f)] float menuTime = 5f;
        [Tooltip("요리 하나의 제한 시간")]
        [SerializeField, Min(1f)] float timeLimit = 60f;
        [Tooltip("이만큼 남으면 빨갛게 표시한다")]
        [SerializeField, Min(0f)] float urgentTime = 10f;
        [Tooltip("결과를 보여 주고 다음 요리가 나올 때까지의 시간")]
        [SerializeField, Min(0f)] float restTime = 4f;

        [Header("재료")]
        [Tooltip("켜면 가져간 재료가 다음 요리가 나올 때 같은 자리에 새것으로 채워진다")]
        [SerializeField] bool refill = true;

        readonly List<KTH_Food> refills = new List<KTH_Food>(); // 꺼 둔 새 재료. 다음 요리 때 켠다.
        FoodBook_HTY book;
        MenuBoard_HTY menuBoard;
        VisualElement card, image, ingredients, timer, fill, endPanel;
        Label nameLabel, timeLabel, resultLabel;

        /// <summary>지금 주문된 요리. 주문이 없으면 null.</summary>
        public DishSO_HTY Current { get; private set; }
        public float TimeLeft { get; private set; }
        public bool IsEnded { get; private set; }

        /// <summary>생존 인간 수가 0이 되었을 때.</summary>
        public event Action Ended;

        IEnumerator Start()
        {
            book = hud.GetComponent<FoodBook_HTY>();
            menuBoard = hud.GetComponent<MenuBoard_HTY>();
            BindUI();
            book.KnownFoodsChanged += RefreshIngredients;

            DishSO_HTY last = null;
            while (!IsEnded)
            {
                Refill();
                Current = PickDish(last);
                if (Current == null)
                {
                    card.AddToClassList(HiddenClass);
                    yield return new WaitForSeconds(1f); // 냉장고에 재료가 생길 때까지 기다린다.
                    continue;
                }
                last = Current;
                ShowOrder();

                if (menuTime > 0f) menuBoard.Show(Current, menuTime);
                while (menuBoard.IsShowing) yield return null;

                for (; TimeLeft > 0f; TimeLeft -= Time.deltaTime)
                {
                    RefreshTimer();
                    yield return null;
                }
                TimeLeft = 0f;

                Serve(Current);
                Current = null;
                if (hud.Survivors == 0) End();
                else yield return new WaitForSeconds(restTime);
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
            nameLabel = root.Q<Label>("order-name");
            timeLabel = root.Q<Label>("order-time");
            resultLabel = root.Q<Label>("order-result");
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
                StartCoroutine(TakeAway(food));
            }

            int lost = Mathf.Min(infection, hud.Survivors);
            hud.Survivors -= lost;
            ShowResult(mutated, lost);
        }

        IEnumerator TakeAway(KTH_Food food)
        {
            if (refill)
            {
                // 감염 상태는 복사되지 않으므로 깨끗한 새 재료가 된다.
                KTH_Food fresh = Instantiate(food, food.transform.parent);
                fresh.name = food.name;
                fresh.gameObject.SetActive(false);
                refills.Add(fresh);
            }

            foreach (Collider2D foodCollider in food.GetComponentsInChildren<Collider2D>()) foodCollider.enabled = false;
            Vector3 scale = food.transform.localScale;
            for (float t = 0f; t < 1f && food != null; t += Time.deltaTime / TakeSeconds)
            {
                food.transform.localScale = scale * (1f - t);
                yield return null;
            }
            if (food != null) Destroy(food.gameObject);
        }

        void Refill()
        {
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
            nameLabel.text = Current.DisplayName;
            image.style.backgroundImage = new StyleBackground(Current.Image);
            timer.RemoveFromClassList(HiddenClass);
            resultLabel.AddToClassList(HiddenClass);
            card.RemoveFromClassList(HiddenClass);
            RefreshIngredients();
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
