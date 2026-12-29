using System.Collections.Generic;
using HTY.Hud;
using UnityEngine;
using UnityEngine.UIElements;

namespace JCY
{
    /// <summary>
    /// 화면 위쪽 재화 표시의 연출. 터진 음식에서 영양과 수분 방울이 튀어나와 숫자로 빨려 들어가고, 연쇄 글자가 뜬다.
    /// 보이기만 하고 재화는 KTH_Food가 준다. HUD가 없는 씬에서는 아무 일도 하지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public class HudFeel_JCY : MonoBehaviour
    {
        private class Droplet
        {
            public VisualElement element;
            public Badge badge;
            public Vector2 start;
            public Vector2 velocity;
            public float scatterTime;
            public float age;
        }

        /// <summary>재화 숫자 하나. 방울이 들어오면 커지고, 모자라면 흔들린다.</summary>
        private class Badge
        {
            public VisualElement label;
            public float pulse;
            public float shake;
        }

        private class Popup
        {
            public Label label;
            public Vector2 position;
            public float age;
        }

        [Tooltip("보상 이만큼마다 방울이 하나 나온다.")]
        [SerializeField, Min(0.1f)] private float amountPerDroplet = 4f;
        [Tooltip("음식 하나에서 나오는 방울의 최대 개수. 영양과 수분을 따로 센다.")]
        [SerializeField, Min(1)] private int maxPerFood = 8;

        private const string CompactClass = "hud--compact"; // 강화 창이 열려 있는 동안 HUD에 붙는다 (GameHud_HTY.SetCompact)
        private const int MaxDroplets = 60;
        private const float Gravity = 620f;      // UI 픽셀 기준
        private const float FlyTime = 0.4f;
        private const float PopupTime = 1.2f;
        private const float CollectPitchReset = 0.4f;

        private static readonly Color NutritionColor = new Color32(236, 210, 104, 255);
        private static readonly Color MoistureColor = new Color32(111, 184, 214, 255);
        private static readonly Color OutlineColor = new Color32(11, 20, 24, 255);

        private static HudFeel_JCY instance;

        private readonly List<Droplet> droplets = new List<Droplet>();
        private readonly List<Popup> popups = new List<Popup>();
        private readonly Badge nutrition = new Badge();
        private readonly Badge moisture = new Badge();
        private VisualElement layer;
        private float nextSearchTime;
        private float lastCollectTime;
        private int collectStep;

        /// <summary>수분 숫자를 좌우로 흔든다. 수분이 모자라 쏘지 못했을 때 부른다.</summary>
        public static void ShakeMoisture()
        {
            if (instance != null && instance.TryPrepare()) instance.moisture.shake = 1f;
        }

        /// <summary>world 위치에 글자를 띄운다. size는 글자 크기이다.</summary>
        public static void ShowPopup(Vector3 world, string text, float size)
        {
            if (instance != null) instance.AddPopup(world, text, size);
        }

        private void Awake()
        {
            instance = this;
            FoodPop_JCY.Popped += OnPopped;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            FoodPop_JCY.Popped -= OnPopped;
            layer?.RemoveFromHierarchy();
        }

        /// <summary>HUD를 찾아 방울을 그릴 자리를 만든다. HUD가 없으면 false.</summary>
        private bool TryPrepare()
        {
            if (layer != null && layer.panel != null) return true;
            if (Time.unscaledTime < nextSearchTime) return false;
            nextSearchTime = Time.unscaledTime + 1f;

            var hud = FindFirstObjectByType<GameHud_HTY>();
            VisualElement root = hud != null ? hud.GetComponent<UIDocument>().rootVisualElement : null;
            VisualElement area = root?.Q("hud");
            nutrition.label = root?.Q("nutrition-value");
            moisture.label = root?.Q("moisture-value");
            if (area == null || nutrition.label == null || moisture.label == null) return false;

            droplets.Clear();
            popups.Clear();
            layer = new VisualElement { name = "feel-layer", pickingMode = PickingMode.Ignore };
            layer.style.position = Position.Absolute;
            layer.style.left = layer.style.top = layer.style.right = layer.style.bottom = 0f;
            area.Insert(0, layer); // 다른 창보다 뒤에 그린다
            return layer.panel != null;
        }

        private bool TryGetPoint(Vector3 world, out Vector2 point)
        {
            point = default;
            Camera view = Camera.main;
            if (view == null || !TryPrepare()) return false;
            point = layer.WorldToLocal(RuntimePanelUtils.CameraTransformWorldToPanel(layer.panel, world, view));
            return true;
        }

        // ---------- 방울 ----------

        private void OnPopped(KTH_Food food, float power)
        {
            KTH_FoodManager foods = KTH_FoodManager.Instance;
            if (foods == null || !TryGetPoint(food.GetComponent<SpriteRenderer>().bounds.center, out Vector2 point)) return;
            KTH_FoodReward reward = foods.GetReward(food.FoodId, food);
            AddDroplets(point, reward.nutrition * foods.GetGain(KTH_Currency.Nutrition), nutrition, NutritionColor, power);
            AddDroplets(point, reward.moisture * foods.GetGain(KTH_Currency.Moisture), moisture, MoistureColor, power);
        }

        private void AddDroplets(Vector2 point, float amount, Badge badge, Color color, float power)
        {
            int count = Mathf.Min(Mathf.CeilToInt(amount / amountPerDroplet), maxPerFood, MaxDroplets - droplets.Count);
            for (int i = 0; i < count; i++)
            {
                float size = Random.Range(9f, 14f);
                var element = new VisualElement { pickingMode = PickingMode.Ignore };
                IStyle style = element.style;
                style.position = Position.Absolute;
                style.left = style.top = -size * 0.5f;
                style.width = style.height = size;
                style.backgroundColor = color;
                style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = size * 0.5f;
                style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = 1.5f;
                style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = OutlineColor;
                style.translate = new Translate(point.x, point.y);
                layer.Add(element);

                float angle = Random.Range(0f, Mathf.PI * 2f);
                float speed = Random.Range(90f, 230f) * Mathf.Lerp(0.8f, 1.3f, power);
                droplets.Add(new Droplet
                {
                    element = element,
                    badge = badge,
                    start = point,
                    velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed + Vector2.down * 110f, // UI는 아래쪽이 +y
                    scatterTime = 0.3f + 0.04f * i + Random.Range(0f, 0.06f)
                });
            }
        }

        private void Update()
        {
            if (layer == null || layer.panel == null) return;
            // HUD는 강화 창보다 위에 그려지고 창이 열리면 시간이 멈추므로, 숨기지 않으면 글자와 방울이 노드를 가린 채 남는다.
            layer.style.visibility = layer.parent.ClassListContains(CompactClass) ? Visibility.Hidden : Visibility.Visible;
            float deltaTime = Time.deltaTime;
            for (int i = droplets.Count - 1; i >= 0; i--)
            {
                if (Move(droplets[i], deltaTime)) continue;
                droplets[i].element.RemoveFromHierarchy();
                droplets.RemoveAt(i);
            }
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                if (Show(popups[i], deltaTime)) continue;
                popups[i].label.RemoveFromHierarchy();
                popups.RemoveAt(i);
            }
            Animate(nutrition);
            Animate(moisture);
        }

        /// <summary>튀어나와 흩어졌다가, 점점 빨라지며 숫자로 빨려 들어간다. 도착하면 false.</summary>
        private bool Move(Droplet droplet, float deltaTime)
        {
            droplet.age += deltaTime;
            float scatter = Mathf.Min(droplet.age, droplet.scatterTime);
            Vector2 position = droplet.start + droplet.velocity * scatter + Vector2.up * (0.5f * Gravity * scatter * scatter);

            float flying = (droplet.age - droplet.scatterTime) / FlyTime;
            if (flying >= 1f)
            {
                Collect(droplet.badge);
                return false;
            }
            if (flying > 0f)
            {
                Vector2 target = layer.WorldToLocal(droplet.badge.label.worldBound.center);
                position = Vector2.Lerp(position, target, flying * flying * flying);
            }
            droplet.element.style.translate = new Translate(position.x, position.y);
            return true;
        }

        private void Collect(Badge badge)
        {
            badge.pulse = 1f;
            // 이어서 들어올수록 소리가 높아진다.
            collectStep = Time.unscaledTime - lastCollectTime < CollectPitchReset ? Mathf.Min(collectStep + 1, 12) : 0;
            lastCollectTime = Time.unscaledTime;
            MyceliumSound_JCY.Play(ClickSound_JCY.Collect, 0.22f, MyceliumSound_JCY.ToPitch(collectStep));
        }

        private static void Animate(Badge badge)
        {
            if (badge.pulse <= 0f && badge.shake <= 0f) return;
            badge.pulse = Mathf.Max(0f, badge.pulse - Time.unscaledDeltaTime / 0.18f);
            badge.shake = Mathf.Max(0f, badge.shake - Time.unscaledDeltaTime / 0.35f);
            badge.label.style.scale = new Scale(Vector3.one * (1f + 0.3f * badge.pulse));
            badge.label.style.translate = new Translate(Mathf.Sin(badge.shake * 28f) * 7f * badge.shake, 0f);
        }

        // ---------- 글자 ----------

        private void AddPopup(Vector3 world, string text, float size)
        {
            if (!TryGetPoint(world, out Vector2 point)) return;
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            IStyle style = label.style;
            style.position = Position.Absolute;
            style.left = style.top = 0f;
            style.fontSize = size;
            style.color = NutritionColor;
            style.unityFontStyleAndWeight = FontStyle.Bold;
            style.unityTextAlign = TextAnchor.MiddleCenter;
            style.unityTextOutlineColor = OutlineColor;
            style.unityTextOutlineWidth = 1f;
            style.opacity = 0f; // 크기를 잰 다음 프레임부터 보인다
            layer.Add(label);
            popups.Add(new Popup { label = label, position = point });
        }

        private static bool Show(Popup popup, float deltaTime)
        {
            popup.age += deltaTime;
            float progress = popup.age / PopupTime;
            if (progress >= 1f) return false;

            Rect box = popup.label.layout;
            if (float.IsNaN(box.width)) return true;
            float rise = 45f * (1f - (1f - progress) * (1f - progress));
            float punch = 1f + 0.7f * Mathf.Exp(-14f * popup.age);
            popup.label.style.translate = new Translate(popup.position.x - box.width * 0.5f, popup.position.y - box.height - rise);
            popup.label.style.scale = new Scale(Vector3.one * punch);
            popup.label.style.opacity = Mathf.Clamp01((1f - progress) * 3f);
            return true;
        }
    }
}
