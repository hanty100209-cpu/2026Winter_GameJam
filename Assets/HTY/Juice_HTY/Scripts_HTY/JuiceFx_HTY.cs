using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HTY.Fridge;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HTY.Juice
{
    /// <summary>
    /// 균사를 당기고, 쏘고, 음식에 닿고, 다 썩게 할 때 쫀득한 손맛을 더한다. 보이기만 하고 게임 규칙에는 영향이 없다.
    /// 균사가 있는 씬이면 Resources/JuiceFx_HTY 프리팹이 자동으로 생기므로 씬에 놓지 않아도 된다. 색과 세기는 프리팹에서 바꾼다.
    /// </summary>
    [RequireComponent(typeof(GooFx_HTY), typeof(FoodJelly_HTY))]
    public class JuiceFx_HTY : MonoBehaviour
    {
        const string PrefabName = "JuiceFx_HTY";
        const float TouchInterval = 0.25f; // 같은 음식에 연달아 닿을 때 반응하는 간격
        const float WallInterval = 0.05f;

        [Header("색")]
        [SerializeField] Color hyphaColor = new Color(0.96f, 0.92f, 0.8f);
        [SerializeField] Color moldColor = new Color(0.52f, 0.68f, 0.44f);

        [Header("세기")]
        [Tooltip("끈적한 덩어리의 크기")]
        [SerializeField, Range(0f, 2f)] float gooSize = 1f;
        [Tooltip("튀는 포자의 양")]
        [SerializeField, Range(0f, 2f)] float amount = 1f;
        [Tooltip("음식이 눌리는 정도")]
        [SerializeField, Range(0f, 0.5f)] float squash = 0.16f;
        [Tooltip("음식이 흔들리는 각도")]
        [SerializeField, Range(0f, 20f)] float tilt = 6f;
        [Tooltip("음식이 완전히 감염될 때 화면이 흔들리는 거리")]
        [SerializeField, Range(0f, 0.5f)] float shake = 0.1f;

        // 자라는 줄기 끝에 매달린 덩어리. 꼬리가 늦게 따라와서 늘어난다.
        class Head
        {
            public Vector2 position, tail;
            public float age;
            public bool alive;
        }

        static JuiceFx_HTY instance;

        readonly Dictionary<object, Head> heads = new Dictionary<object, Head>();
        readonly List<object> finished = new List<object>();
        readonly Dictionary<KTH_Food, float> touchTimes = new Dictionary<KTH_Food, float>();
        GooFx_HTY goo;
        FoodJelly_HTY jelly;
        KTH_MyceliumNetwork network;
        KTH_MyceliumShooter shooter;
        KTH_MoldBurst moldBurst;
        KTH_FoodManager foods;
        IList tips;
        FieldInfo tipPosition, tipHeading, tipDepth;
        FieldInfo aimActive, aimOrigin, aimDirection, aimLength;
        float nextWallTime;

        // 잡아당긴 덩어리. 손을 따라 조금 늦게 늘어난다.
        bool pulling;
        Vector2 pullOrigin, pull, pullVelocity;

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
            instance.goo.Clear();
            instance.heads.Clear();
        }

        /// <summary>쥐가 균사에 감염된 순간.</summary>
        public static void ShowRatInfected(Vector2 position)
        {
            if (instance != null) instance.Burst(position, 0.35f, 6);
        }

        void Awake()
        {
            instance = this;
            goo = GetComponent<GooFx_HTY>();
            jelly = GetComponent<FoodJelly_HTY>();
        }

        void Start()
        {
            network = FindFirstObjectByType<KTH_MyceliumNetwork>();
            shooter = FindFirstObjectByType<KTH_MyceliumShooter>();
            FindFields();
            network.Shot += OnShot;
            network.FoodTouched += OnFoodTouched;
            network.WallHit += OnWallHit;
            if (network.TryGetComponent(out moldBurst))
            {
                moldBurst.SporeExploded += OnSporeExploded;
                moldBurst.Bloomed += OnSporeExploded;
            }
            foods = KTH_FoodManager.Instance;
            if (foods != null) foods.FullyInfected += OnFullyInfected;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            if (network != null)
            {
                network.Shot -= OnShot;
                network.FoodTouched -= OnFoodTouched;
                network.WallHit -= OnWallHit;
            }
            if (moldBurst != null)
            {
                moldBurst.SporeExploded -= OnSporeExploded;
                moldBurst.Bloomed -= OnSporeExploded;
            }
            if (foods != null) foods.FullyInfected -= OnFullyInfected;
        }

        // 자라는 끝과 조준은 KTH가 공개하지 않아 이름으로 찾는다. 이름이 바뀌면 그 이펙트만 나오지 않는다.
        void FindFields()
        {
            const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
            tips = typeof(KTH_MyceliumNetwork).GetField("tips", Private)?.GetValue(network) as IList;
            System.Type tip = typeof(KTH_MyceliumNetwork).GetNestedType("Tip", BindingFlags.NonPublic);
            tipPosition = tip?.GetField("position");
            tipHeading = tip?.GetField("heading");
            tipDepth = tip?.GetField("depth");
            if (tipPosition == null || tipHeading == null || tipDepth == null) tips = null;
            if (tips == null) Debug.LogWarning("KTH_MyceliumNetwork에서 자라는 끝(tips)을 찾지 못해 균사 머리 이펙트가 나오지 않습니다.", this);

            System.Type aim = typeof(KTH_MyceliumShooter);
            aimActive = aim.GetField("aiming", Private);
            aimOrigin = aim.GetField("origin", Private);
            aimDirection = aim.GetField("direction", Private);
            aimLength = aim.GetField("length", Private);
            if (aimActive != null && aimOrigin != null && aimDirection != null && aimLength != null) return;
            shooter = null;
            Debug.LogWarning("KTH_MyceliumShooter에서 조준 값을 찾지 못해 당기는 이펙트가 나오지 않습니다.", this);
        }

        void LateUpdate()
        {
            float deltaTime = Mathf.Min(Time.deltaTime, 0.05f);
            DrawPull(deltaTime);
            DrawHeads(deltaTime);
        }

        // ---------- 당기기 ----------

        void DrawPull(float deltaTime)
        {
            bool aiming = shooter != null && shooter.isActiveAndEnabled && (bool)aimActive.GetValue(shooter);
            Vector2 target = Vector2.zero;
            if (aiming)
            {
                if (!pulling) pull = pullVelocity = Vector2.zero;
                pullOrigin = (Vector2)aimOrigin.GetValue(shooter);
                // 많이 당길수록 뻑뻑해진다.
                float length = (float)aimLength.GetValue(shooter);
                target = (Vector2)aimDirection.GetValue(shooter) * (1.5f * (1f - Mathf.Exp(-length * 0.6f)));
            }
            pulling = aiming;
            if (!aiming && pull.sqrMagnitude < 0.0004f && pullVelocity.sqrMagnitude < 0.01f)
            {
                pull = pullVelocity = Vector2.zero;
                return;
            }

            // 용수철. 놓으면 원래 자리를 지나쳤다가 돌아온다.
            const float Stiffness = 520f, Damping = 17f;
            pullVelocity += ((target - pull) * Stiffness - pullVelocity * Damping) * deltaTime;
            pull += pullVelocity * deltaTime;

            float stretch = pull.magnitude;
            float size = aiming ? 1f : Mathf.Clamp01(stretch * 3f);
            float thin = 1f / (1f + stretch * 0.6f);
            goo.Draw(pullOrigin, pullOrigin + pull, 0.24f * gooSize * thin * size, 0.075f * gooSize * size, Mathf.Clamp(stretch * 0.55f, 0f, 0.6f), hyphaColor);
        }

        void OnShot(Vector2 position)
        {
            Vector2 direction = tips != null && tips.Count > 0 ? ToDirection((float)tipHeading.GetValue(tips[tips.Count - 1])) : Vector2.up;
            goo.AddBlob(position, direction, 0.24f * gooSize, 1.1f, 0.6f, hyphaColor);
            // 떨어지기 싫은 듯 가닥이 딸려 나갔다가 돌아온다.
            for (int i = -1; i <= 1; i++) goo.AddStrand(position, Rotate(direction, i * 26f), i == 0 ? 0.95f : 0.55f, 0.075f * gooSize, i == 0 ? 0.42f : 0.36f, hyphaColor);
            Spores(position, -direction, 60f, 6, 2.6f, hyphaColor);
        }

        // ---------- 자라는 끝 ----------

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
                head.age += deltaTime;
                head.tail = Vector2.Lerp(head.tail, position, 1f - Mathf.Exp(-9f * deltaTime));

                // 꿀렁꿀렁 부풀었다 줄었다 하며 나아간다.
                float pulse = 1f + 0.22f * Mathf.Sin(head.age * 26f);
                float grown = Mathf.Clamp01(head.age * 8f);
                goo.Draw(head.position, head.tail, 0.125f * gooSize * pulse * grown, 0.03f * gooSize, 0.15f, hyphaColor);
            }

            finished.Clear();
            foreach (KeyValuePair<object, Head> pair in heads) if (!pair.Value.alive) finished.Add(pair.Key);
            foreach (object tip in finished)
            {
                // 멈추면 관성으로 눌렸다가 출렁인다.
                Head head = heads[tip];
                heads.Remove(tip);
                Vector2 direction = (head.position - head.tail).normalized;
                if (direction != Vector2.zero) goo.AddBlob(head.position, direction, 0.15f * gooSize, -1f, 0.55f, hyphaColor);
            }
        }

        void OnWallHit(Vector2 position, Vector2 normal)
        {
            if (Time.time < nextWallTime) return;
            nextWallTime = Time.time + WallInterval;
            goo.AddBlob(position + normal * 0.05f, normal, 0.17f * gooSize, -1.5f, 0.5f, hyphaColor);
            Spores(position, normal, 65f, 4, 2f, hyphaColor);
        }

        void OnSporeExploded(Vector2 position) => Burst(position, 0.2f, 8);

        // ---------- 음식 ----------

        void OnFoodTouched(KTH_Food food, Vector2 position)
        {
            if (food.IsFullyInfected || (touchTimes.TryGetValue(food, out float next) && Time.time < next)) return;
            touchTimes[food] = Time.time + TouchInterval;

            Vector2 center = food.GetComponent<SpriteRenderer>().bounds.center;
            Vector2 outward = (position - center).normalized;
            Color color = Color.Lerp(hyphaColor, moldColor, 0.45f);
            // 철퍽 달라붙어 음식 겉을 따라 퍼진다.
            goo.AddBlob(position, outward, 0.24f * gooSize, -1.7f, 0.75f, color);
            for (int i = -2; i <= 2; i++)
            {
                float length = Random.Range(0.35f, 0.6f) * (i == 0 ? 0.6f : 1f);
                goo.AddStrand(position, Rotate(outward, i * 42f + Random.Range(-10f, 10f)), length, 0.07f * gooSize, Random.Range(0.4f, 0.55f), color);
            }
            Spores(position, outward, 70f, 6, 2.4f, color);
            jelly.Hit(food, -outward, squash, tilt);
        }

        void OnFullyInfected(KTH_Food food)
        {
            Vector2 center = food.GetComponent<SpriteRenderer>().bounds.center;
            touchTimes.Remove(food);
            Burst(center, food.Radius, 13, food);
            jelly.Hit(food, Vector2.down, squash * 1.7f, tilt * 1.3f);
            if (shake > 0f && IsOnScreen(center) && Camera.main.TryGetComponent(out FridgeCamera_HTY fridgeCamera)) fridgeCamera.Shake(shake);
        }

        // ---------- 모양 ----------

        /// <summary>둘레에서 가닥이 사방으로 늘어났다 돌아오고 포자가 터진다.</summary>
        void Burst(Vector2 center, float radius, int strandCount, KTH_Food food = null)
        {
            // 음식이면 납작하거나 네모난 모양이라도 겉에서 시작한다.
            Vector2 Edge(Vector2 direction) => food != null
                ? Vector2.Lerp(center, food.ClosestPoint(center + direction * (radius * 1.5f)), 0.9f)
                : center + direction * (radius * 0.8f);

            float offset = Random.Range(0f, 360f);
            for (int i = 0; i < strandCount; i++)
            {
                Vector2 direction = Rotate(Vector2.right, offset + (i + Random.Range(-0.25f, 0.25f)) * 360f / strandCount);
                Color color = Color.Lerp(moldColor, hyphaColor, Random.value * 0.35f);
                goo.AddStrand(Edge(direction), direction, Random.Range(0.55f, 1.05f), Random.Range(0.06f, 0.1f) * gooSize, Random.Range(0.5f, 0.75f), color, Random.Range(0f, 0.05f));
            }
            for (int i = Scale(10); i > 0; i--)
            {
                Vector2 direction = Random.insideUnitCircle.normalized;
                goo.AddPuff(Edge(direction), direction * Random.Range(1.2f, 4f), Random.Range(0.1f, 0.24f), Random.Range(0.35f, 0.7f), Color.Lerp(moldColor, hyphaColor, Random.value));
            }
            for (int i = Scale(18); i > 0; i--)
            {
                Vector2 direction = Random.insideUnitCircle.normalized;
                goo.AddSpeck(Edge(direction), direction * Random.Range(1.5f, 5f), Random.Range(0.025f, 0.055f), Random.Range(0.35f, 0.8f), Color.Lerp(moldColor, hyphaColor, Random.value));
            }
        }

        void Spores(Vector2 position, Vector2 direction, float spread, int count, float speed, Color color)
        {
            for (int i = Scale(count); i > 0; i--)
            {
                Vector2 velocity = Rotate(direction, Random.Range(-spread, spread)) * (speed * Random.Range(0.3f, 1f));
                if (i % 2 == 0) goo.AddPuff(position, velocity * 0.7f, Random.Range(0.06f, 0.12f), Random.Range(0.22f, 0.4f), color);
                else goo.AddSpeck(position, velocity, Random.Range(0.025f, 0.05f), Random.Range(0.25f, 0.5f), color);
            }
        }

        int Scale(int count) => Mathf.RoundToInt(count * amount);

        static bool IsOnScreen(Vector2 position)
        {
            Vector3 point = Camera.main.WorldToViewportPoint(position);
            return point.x > 0f && point.x < 1f && point.y > 0f && point.y < 1f;
        }

        static Vector2 ToDirection(float radians) => new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));

        static Vector2 Rotate(Vector2 vector, float degrees) => Quaternion.Euler(0f, 0f, degrees) * vector;
    }
}
