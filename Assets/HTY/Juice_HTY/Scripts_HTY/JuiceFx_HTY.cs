using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HTY.Food;
using HTY.Fridge;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HTY.Juice
{
    /// <summary>
    /// 균사를 당기고, 쏘고, 음식에 닿고, 다 썩게 할 때 빠르고 날렵한 손맛을 더한다. 보이기만 하고 게임 규칙에는 영향이 없다.
    /// 균사가 있는 씬이면 Resources/JuiceFx_HTY 프리팹이 자동으로 생기므로 씬에 놓지 않아도 된다. 색과 세기는 프리팹에서 바꾼다.
    /// </summary>
    [RequireComponent(typeof(StreakFx_HTY), typeof(FoodJelly_HTY), typeof(HyphaSpread_HTY))]
    public class JuiceFx_HTY : MonoBehaviour
    {
        const string PrefabName = "JuiceFx_HTY";
        const float TouchInterval = 0.25f; // 같은 음식에 연달아 닿을 때 반응하는 간격
        const float WallInterval = 0.05f;

        [Header("색")]
        [SerializeField] Color hyphaColor = new Color(1f, 0.97f, 0.86f);
        [SerializeField] Color moldColor = new Color(0.74f, 0.95f, 0.46f);

        [Header("세기")]
        [Tooltip("선의 두께")]
        [SerializeField, Range(0f, 2f)] float thickness = 1f;
        [Tooltip("선이 뻗는 길이")]
        [SerializeField, Range(0f, 2f)] float reach = 1f;
        [Tooltip("선과 포자의 양")]
        [SerializeField, Range(0f, 2f)] float amount = 1f;
        [Tooltip("음식이 눌리는 정도")]
        [SerializeField, Range(0f, 0.5f)] float squash = 0.1f;
        [Tooltip("음식이 흔들리는 각도")]
        [SerializeField, Range(0f, 20f)] float tilt = 4f;
        [Tooltip("음식이 완전히 감염될 때 화면이 흔들리는 거리")]
        [SerializeField, Range(0f, 0.5f)] float shake = 0.1f;

        [Header("렉 줄이기")]
        [SerializeField] FxBudget_HTY budget = new FxBudget_HTY();

        // 자라는 줄기 끝을 앞서가는 뾰족한 머리. 꼬리가 늦게 따라와서 빠를수록 길어진다.
        class Head
        {
            public Vector2 position, tail;
            public float untilSpark;
            public bool alive;
        }

        static JuiceFx_HTY instance;

        readonly Dictionary<object, Head> heads = new Dictionary<object, Head>();
        readonly List<object> finished = new List<object>();
        readonly Dictionary<KTH_Food, float> touchTimes = new Dictionary<KTH_Food, float>();
        readonly HashSet<KTH_Food> started = new HashSet<KTH_Food>(); // 첫 감염 조각을 이미 튀긴 음식
        StreakFx_HTY fx;
        FoodJelly_HTY jelly;
        HyphaSpread_HTY spread;
        FoodFx_HTY foodFx;
        KTH_MyceliumNetwork network;
        ShooterAim_HTY aim;
        JunSpores spores;
        KTH_FoodManager foods;
        Camera view;
        IList tips;
        FieldInfo tipPosition, tipHeading, tipDepth;
        float nextWallTime;
        float nextChargeTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void AttachToEveryScene()
        {
            SceneManager.sceneLoaded -= Attach;
            SceneManager.sceneLoaded += Attach;
        }

        static void Attach(Scene scene, LoadSceneMode mode)
        {
            if (instance != null || FindFirstObjectByType<KTH_MyceliumNetwork>() == null) return;
            var prefab = Resources.Load<JuiceFx_HTY>(PrefabName);
            if (prefab != null) Instantiate(prefab).name = PrefabName;
        }

        /// <summary>남아 있는 이펙트를 모두 치운다. 화면을 덮은 동안 새 날로 넘어갈 때 부른다.</summary>
        public static void Clear()
        {
            if (instance == null) return;
            instance.fx.Clear();
            instance.spread.Clear();
            instance.foodFx.Clear();
            instance.heads.Clear();
        }

        /// <summary>쥐가 균사에 감염된 순간.</summary>
        public static void ShowRatInfected(Vector2 position)
        {
            if (instance != null) instance.Burst(position, 0.3f, 8);
        }

        void Awake()
        {
            instance = this;
            fx = GetComponent<StreakFx_HTY>();
            jelly = GetComponent<FoodJelly_HTY>();
            spread = GetComponent<HyphaSpread_HTY>();
            spread.Absorbed += OnAbsorbed;
            gameObject.AddComponent<FoodFlash_HTY>();
            foodFx = new GameObject("FoodFx_HTY").AddComponent<FoodFx_HTY>(); // 음식보다 살짝 앞에 그리므로 이 오브젝트의 자식으로 두지 않는다
        }

        void Start()
        {
            network = FindFirstObjectByType<KTH_MyceliumNetwork>();
            view = Camera.main;
            budget.Apply(network);
            aim = new ShooterAim_HTY();
            FindTips();
            network.Shot += OnShot;
            network.FoodTouched += OnFoodTouched;
            network.WallHit += OnWallHit;
            if (network.TryGetComponent(out spores))
            {
                spores.SporeExploded += OnSporeExploded;
                spores.Bloomed += OnSporeExploded;
            }
            foods = KTH_FoodManager.Instance;
            if (foods != null) foods.FullyInfected += OnFullyInfected;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            if (foodFx != null) Destroy(foodFx.gameObject);
            if (network != null)
            {
                network.Shot -= OnShot;
                network.FoodTouched -= OnFoodTouched;
                network.WallHit -= OnWallHit;
            }
            if (spores != null)
            {
                spores.SporeExploded -= OnSporeExploded;
                spores.Bloomed -= OnSporeExploded;
            }
            if (foods != null) foods.FullyInfected -= OnFullyInfected;
        }

        // 자라는 끝은 KTH가 공개하지 않아 이름으로 찾는다. 이름이 바뀌면 머리 이펙트만 나오지 않는다.
        void FindTips()
        {
            const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
            tips = typeof(KTH_MyceliumNetwork).GetField("tips", Private)?.GetValue(network) as IList;
            System.Type tip = typeof(KTH_MyceliumNetwork).GetNestedType("Tip", BindingFlags.NonPublic);
            tipPosition = tip?.GetField("position");
            tipHeading = tip?.GetField("heading");
            tipDepth = tip?.GetField("depth");
            if (tipPosition == null || tipHeading == null || tipDepth == null) tips = null;
            if (tips == null) Debug.LogWarning("KTH_MyceliumNetwork에서 자라는 끝(tips)을 찾지 못해 균사 머리 이펙트가 나오지 않습니다.", this);
        }

        void LateUpdate()
        {
            if (aim.HasArrow) Charge();
            DrawHeads(Mathf.Min(Time.deltaTime, 0.05f));
        }

        // ---------- 균사 ----------

        // 당기는 동안 가는 선이 시작점으로 빨려 든다. 많이 당길수록 잦다.
        void Charge()
        {
            if (Time.time < nextChargeTime || amount <= 0f) return;
            nextChargeTime = Time.time + 0.09f / (amount * (0.6f + aim.Length * 0.4f));
            Vector2 direction = Random.insideUnitCircle.normalized;
            float distance = Random.Range(0.45f, 0.75f) * reach;
            fx.AddStreak(aim.Origin + direction * distance, -direction, distance * 0.85f, 0.03f * thickness, 0.2f, hyphaColor);
        }

        void OnShot(Vector2 position)
        {
            Vector2 direction = tips != null && tips.Count > 0 ? ToDirection((float)tipHeading.GetValue(tips[tips.Count - 1])) : Vector2.up;
            // 앞으로 길게 한 줄이 꿰뚫고, 뒤로는 짧은 선이 갈라져 튄다.
            fx.AddStreak(position, direction, 3f * reach, 0.1f * thickness, 0.32f, hyphaColor);
            for (int i = -1; i <= 1; i += 2) fx.AddStreak(position, Rotate(direction, i * 14f), 1.7f * reach, 0.055f * thickness, 0.26f, hyphaColor);
            Fan(position, -direction, 55f, 6, 0.9f, hyphaColor);
        }

        void DrawHeads(float deltaTime)
        {
            if (tips == null || (tips.Count == 0 && heads.Count == 0)) return;
            foreach (Head head in heads.Values) head.alive = false;
            foreach (object tip in tips)
            {
                if ((int)tipDepth.GetValue(tip) > 0) continue; // 곁가지에는 달지 않는다
                var position = (Vector2)tipPosition.GetValue(tip);
                if (!heads.TryGetValue(tip, out Head head)) heads[tip] = head = new Head { tail = position };
                head.alive = true;
                head.position = position;
                head.tail = Vector2.Lerp(head.tail, position, 1f - Mathf.Exp(-5.5f * deltaTime));
                Vector2 direction = ToDirection((float)tipHeading.GetValue(tip));
                fx.Draw(head.tail, position + direction * 0.22f, 0.075f * thickness, 0.8f, hyphaColor);

                // 지나간 자리 양옆으로 가는 선이 갈라져 나간다.
                head.untilSpark -= deltaTime * amount;
                if (head.untilSpark > 0f) continue;
                head.untilSpark = 0.1f;
                float side = Random.value < 0.5f ? -1f : 1f;
                fx.AddStreak(position, Rotate(-direction, side * Random.Range(18f, 40f)), Random.Range(0.35f, 0.7f) * reach, 0.03f * thickness, 0.24f, hyphaColor);
            }

            finished.Clear();
            foreach (KeyValuePair<object, Head> pair in heads) if (!pair.Value.alive) finished.Add(pair.Key);
            foreach (object tip in finished)
            {
                Head head = heads[tip];
                heads.Remove(tip);
                Vector2 direction = (head.position - head.tail).normalized;
                if (direction != Vector2.zero) Fan(head.position, direction, 50f, 4, 0.6f, hyphaColor);
            }
        }

        void OnWallHit(Vector2 position, Vector2 normal)
        {
            if (Time.time < nextWallTime || !IsOnScreen(position)) return;
            nextWallTime = Time.time + WallInterval;
            Fan(position, normal, 70f, 6, 0.8f, hyphaColor);
        }

        void OnSporeExploded(Vector2 position) => Burst(position, 0.15f, 12);

        // ---------- 음식 ----------

        void OnFoodTouched(KTH_Food food, Vector2 position)
        {
            if (!IsOnScreen(position)) return;
            if (food.IsFullyInfected) return; // 이미 다 썩은 음식을 지나가는 것뿐이다
            // 규칙에 막힌 접촉은 닿은 횟수가 늘지 않으므로, 횟수만 보면 첫 조각이 또 튄다.
            if (food.ContactCount == 1 && started.Add(food)) foodFx.ShowStart(food, position);
            if (touchTimes.TryGetValue(food, out float next) && Time.time < next) return;
            touchTimes[food] = Time.time + TouchInterval;

            Vector2 center = food.GetComponent<SpriteRenderer>().bounds.center;
            Vector2 outward = (position - center).normalized;
            // 안쪽으로 한 줄이 꿰뚫고 바깥으로 튄다.
            fx.AddStreak(position + outward * 0.3f, -outward, food.Radius * 1.5f + 0.3f, 0.085f * thickness, 0.3f, moldColor);
            Fan(position, outward, 75f, 6, 1.1f, moldColor);
            jelly.Hit(food, -outward, squash, tilt);
        }

        // 다 썩으면 균사가 둘레로 퍼졌다가 빨려 들고, 그때 크게 터진다.
        void OnFullyInfected(KTH_Food food)
        {
            touchTimes.Remove(food);
            started.Remove(food);
            if (!IsOnScreen(food.transform.position)) return;
            spread.Play(food, network);
            jelly.Hit(food, Vector2.down, squash, tilt);
        }

        void OnAbsorbed(KTH_Food food)
        {
            Vector2 center = food.GetComponent<SpriteRenderer>().bounds.center;
            Burst(center, food.Radius, 14, food);
            foodFx.ShowEnd(food);
            jelly.Hit(food, Vector2.right, -squash * 1.8f, tilt);
            if (shake > 0f && IsOnScreen(center) && view.TryGetComponent(out FridgeCamera_HTY fridgeCamera)) fridgeCamera.Shake(shake);
        }

        // ---------- 모양 ----------

        /// <summary>가는 선이 사방으로 시원하게 뻗어 나간다. 긴 선과 짧은 선이 번갈아 나온다.</summary>
        void Burst(Vector2 center, float radius, int count, KTH_Food food = null)
        {
            if (!IsOnScreen(center)) return;

            // 음식이면 납작하거나 네모난 모양이라도 겉에서 시작한다.
            FoodView_HTY look = food != null ? new FoodView_HTY(food) : default;
            Vector2 Edge(Vector2 direction) => food != null
                ? look.ToVisible(Vector2.Lerp(center, food.ClosestPoint(center + direction * (radius * 1.5f)), 0.9f))
                : center + direction * (radius * 0.8f);

            count = Scale(count);
            float offset = Random.Range(0f, 360f);
            for (int i = 0; i < count; i++)
            {
                bool isLong = i % 2 == 0;
                Vector2 direction = Rotate(Vector2.right, offset + (i + Random.Range(-0.3f, 0.3f)) * 360f / count);
                float length = (isLong ? Random.Range(1.6f, 2.6f) : Random.Range(0.7f, 1.2f)) * reach * (0.6f + radius * 0.5f);
                fx.AddStreak(Edge(direction), direction, length, (isLong ? 0.085f : 0.05f) * thickness, isLong ? Random.Range(0.34f, 0.46f) : Random.Range(0.24f, 0.34f),
                    isLong ? moldColor : hyphaColor, isLong ? 0f : 0.05f);
            }
            for (int i = count / 2; i > 0; i--)
            {
                Vector2 direction = Random.insideUnitCircle.normalized;
                fx.AddSpeck(Edge(direction), direction * Random.Range(3f, 9f), Random.Range(0.03f, 0.06f), Random.Range(0.35f, 0.7f), Color.Lerp(moldColor, hyphaColor, Random.value));
            }
        }

        /// <summary>direction을 중심으로 부채꼴로 튀는 짧은 선과 포자.</summary>
        void Fan(Vector2 position, Vector2 direction, float spread, int count, float length, Color color)
        {
            count = Scale(count);
            for (int i = 0; i < count; i++)
            {
                float angle = count > 1 ? Mathf.Lerp(-spread, spread, i / (count - 1f)) + Random.Range(-8f, 8f) : 0f;
                fx.AddStreak(position, Rotate(direction, angle), length * Random.Range(0.55f, 1.1f) * reach, 0.045f * thickness, Random.Range(0.18f, 0.28f), color);
                if (i % 2 == 0) fx.AddSpeck(position, Rotate(direction, Random.Range(-spread, spread)) * Random.Range(1.5f, 5f), Random.Range(0.025f, 0.045f), Random.Range(0.25f, 0.45f), color);
            }
        }

        int Scale(int count) => Mathf.RoundToInt(count * amount);

        // 보이지 않는 곳의 이펙트는 만들지 않는다. 화면 끝에 걸친 음식은 보이도록 조금 넉넉하게 잡는다.
        bool IsOnScreen(Vector2 position)
        {
            const float Margin = 0.1f;
            Vector3 point = view.WorldToViewportPoint(position);
            return point.x > -Margin && point.x < 1f + Margin && point.y > -Margin && point.y < 1f + Margin;
        }

        static Vector2 ToDirection(float radians) => new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));

        static Vector2 Rotate(Vector2 vector, float degrees) => Quaternion.Euler(0f, 0f, degrees) * vector;
    }
}
