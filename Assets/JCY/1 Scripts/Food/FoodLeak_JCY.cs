using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JCY
{
    /// <summary>
    /// 균사나 포자가 음식을 뚫으면 액체가 나온다. 우유는 줄줄 흘러 고이고, 과일은 과즙이 터져 나온다.
    /// 튄 방울은 떨어진 자리에 얼룩을 남기고, 고인 액체는 시간이 지나면 썩는다. 보이기만 하고 감염이나 재화에는 영향이 없다.
    /// 균사가 있는 씬이면 자동으로 붙으므로 씬에 없어도 된다. 수치를 바꾸고 싶을 때만 균사 오브젝트에 미리 붙인다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(KTH_MyceliumNetwork))]
    public class FoodLeak_JCY : MonoBehaviour
    {
        /// <summary>한 번이라도 뚫린 음식.</summary>
        private class Leak
        {
            public FoodLiquid_JCY liquid;
            public LiquidPool_JCY pool;
            public readonly List<Vector2> holes = new List<Vector2>();
        }

        /// <summary>날아가는 중인 방울. 떨어지면 얼룩이 된다.</summary>
        private struct Drop
        {
            public LiquidPool_JCY pool;
            public Vector2 landing;
            public float landTime;
            public float radius;
        }

        /// <summary>첫 물줄기 뒤에 이어서 울컥 나오는 물줄기.</summary>
        private struct Spurt
        {
            public Leak leak;
            public Vector2 hole;
            public Vector2 direction;
            public float time;
            public int count;
            public float power;
        }

        [Tooltip("액체가 나오는 음식들. 여기에 없는 음식은 뚫려도 아무것도 나오지 않는다.")]
        [SerializeField] private FoodLiquid_JCY[] liquids =
        {
            FoodLiquid_JCY.CreateMilk("Milk"),
            FoodLiquid_JCY.CreateJuice("Strawberry", new Color32(0xe0, 0x2f, 0x45, 0xe6), new Color32(0x9c, 0x17, 0x32, 0xf0), new Color32(0xff, 0x8a, 0x94, 0xff), 1f),
            FoodLiquid_JCY.CreateJuice("Watermelon", new Color32(0xf0, 0x4a, 0x4a, 0xe0), new Color32(0xb4, 0x26, 0x34, 0xf0), new Color32(0xff, 0xa8, 0x9c, 0xff), 2f),
            FoodLiquid_JCY.CreateJuice("Tomato", new Color32(0xe4, 0x4a, 0x26, 0xe6), new Color32(0xa4, 0x26, 0x18, 0xf0), new Color32(0xff, 0x9c, 0x70, 0xff), 1.2f)
        };
        [Tooltip("음식 하나에 뚫리는 구멍의 최대 개수.")]
        [SerializeField, Min(1)] private int maxHoles = 3;
        [Tooltip("이보다 가까운 곳을 또 뚫으면 새 구멍으로 치지 않는다.")]
        [SerializeField, Min(0f)] private float holeSpacing = 0.35f;

        private const float PixelSize = 1f / 32f; // 균사 캔버스의 도트 크기와 맞춘다.
        private const int SortingOrder = 14;      // 균사(10)보다 위.
        private const float DropGravity = 5f;
        private const float PoolMargin = 2.6f;    // 웅덩이가 음식 밖으로 퍼질 수 있는 거리
        private const float SprayAngle = 38f;
        private const float BubbleInterval = 0.22f;

        private readonly Dictionary<KTH_Food, Leak> leaks = new Dictionary<KTH_Food, Leak>();
        private readonly List<Drop> drops = new List<Drop>();
        private readonly List<Spurt> spurts = new List<Spurt>();
        private KTH_MyceliumNetwork network;
        private ParticleSystem particles;
        private Material particleMaterial;
        private float bubbleTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AttachToEveryScene()
        {
            SceneManager.sceneLoaded -= Attach;
            SceneManager.sceneLoaded += Attach;
        }

        private static void Attach(Scene scene, LoadSceneMode mode)
        {
            foreach (KTH_MyceliumNetwork target in FindObjectsByType<KTH_MyceliumNetwork>(FindObjectsSortMode.None))
            {
                if (!target.TryGetComponent(out FoodLeak_JCY _)) target.gameObject.AddComponent<FoodLeak_JCY>();
            }
        }

        private void Awake()
        {
            network = GetComponent<KTH_MyceliumNetwork>();
            CreateParticles();
            network.FoodTouched += Pierce;
        }

        private void OnDestroy()
        {
            network.FoodTouched -= Pierce;
            foreach (Leak leak in leaks.Values)
            {
                if (leak.pool != null) Destroy(leak.pool.gameObject);
            }
            if (particles != null) Destroy(particles.gameObject);
            Destroy(particleMaterial);
        }

        private void Update()
        {
            for (int i = spurts.Count - 1; i >= 0; i--)
            {
                Spurt spurt = spurts[i];
                if (Time.time < spurt.time) continue;
                spurts.RemoveAt(i);
                Spray(spurt.leak, spurt.hole, spurt.direction, SprayAngle, spurt.count, spurt.power);
            }

            for (int i = drops.Count - 1; i >= 0; i--)
            {
                if (Time.time < drops[i].landTime) continue;
                drops[i].pool.Splat(drops[i].landing, drops[i].radius);
                drops.RemoveAt(i);
            }

            bubbleTimer -= Time.deltaTime;
            if (bubbleTimer > 0f) return;
            bubbleTimer = BubbleInterval;
            foreach (Leak leak in leaks.Values)
            {
                if (leak.pool.IsRotting) Bubble(leak);
            }
        }

        // ---------- 뚫리기 ----------

        private void Pierce(KTH_Food food, Vector2 point)
        {
            if (food.IsFullyInfected) return;
            if (!leaks.TryGetValue(food, out Leak leak))
            {
                FoodLiquid_JCY liquid = System.Array.Find(liquids, item => item.FoodId == food.FoodId);
                if (liquid == null) return;
                leak = new Leak { liquid = liquid };
                leak.pool = LiquidPool_JCY.Create(food, liquid, point, PoolMargin, network.Settings.WallLayers);
                leaks.Add(food, leak);
                if (liquid.BurstWhenRotten) food.OnFullyInfected.AddListener(() => BurstAll(food, leak));
            }
            if (leak.holes.Count >= maxHoles || leak.holes.Exists(other => Vector2.Distance(other, point) < holeSpacing)) return;
            leak.holes.Add(point);
            MyceliumSound_JCY.Play(MyceliumSfx_JCY.Leak);

            Vector2 outward = (point - GetCenter(food)).normalized;
            if (outward == Vector2.zero) outward = Vector2.down;

            // 구멍이 음식 겉면에 보이도록 살짝 안쪽에서 흘러나온다.
            leak.pool.Pour(point - outward * 0.1f, leak.liquid.PourArea);

            Spray(leak, point, outward, SprayAngle, leak.liquid.DropCount, 1f);
            spurts.Add(new Spurt { leak = leak, hole = point, direction = outward, time = Time.time + 0.16f, count = leak.liquid.DropCount / 2, power = 0.75f });
            spurts.Add(new Spurt { leak = leak, hole = point, direction = outward, time = Time.time + 0.34f, count = leak.liquid.DropCount / 3, power = 0.5f });
        }

        /// <summary>속이 다 썩어 물러지면 남은 과즙이 사방으로 터진다.</summary>
        private void BurstAll(KTH_Food food, Leak leak)
        {
            if (this == null) return;
            Spray(leak, GetCenter(food), Vector2.up, 180f, leak.liquid.DropCount * 2, 1f, food.Radius * 0.7f);
        }

        private static Vector2 GetCenter(KTH_Food food) => food.GetComponent<SpriteRenderer>().bounds.center;

        // ---------- 방울 ----------

        /// <summary>direction을 중심으로 spread도 안쪽에 방울을 뿌린다. 벽을 넘어가지 않고 그 앞에 떨어진다.</summary>
        private void Spray(Leak leak, Vector2 center, Vector2 direction, float spread, int count, float power, float startRadius = 0f)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 heading = Quaternion.Euler(0f, 0f, Random.Range(-spread, spread)) * direction;
                Vector2 start = center + heading * startRadius;
                if (startRadius > 0f && network.IsBlocked(center, start, out _)) continue;

                // 대부분은 가까이, 몇 개만 멀리 튄다.
                float far = Random.value * Random.value;
                float distance = Mathf.Lerp(leak.liquid.DropDistance.x, leak.liquid.DropDistance.y, far) * power;
                network.IsBlocked(start, start + heading * distance, out Vector2 landing);

                float flight = Random.Range(0.22f, 0.4f);
                float size = Random.Range(2, 5) * PixelSize;
                // 떨어질 자리와 시간이 정해져 있으므로 그에 맞는 처음 속도를 구한다.
                Vector2 velocity = (landing - start) / flight + Vector2.up * (DropGravity * flight * 0.5f);
                Emit(start, velocity, size, flight, Random.value < 0.25f ? leak.liquid.Highlight : leak.liquid.Color);
                drops.Add(new Drop { pool = leak.pool, landing = landing, landTime = Time.time + flight, radius = size * Random.Range(0.5f, 1.1f) });
            }
        }

        /// <summary>썩는 웅덩이에서 거품이 톡 터진다.</summary>
        private void Bubble(Leak leak)
        {
            Vector2 position = leak.pool.GetRandomPoint();
            for (int i = 0; i < 3; i++)
            {
                var velocity = new Vector2(Random.Range(-0.4f, 0.4f), Random.Range(0.8f, 1.5f));
                Emit(position, velocity, Random.Range(1, 3) * PixelSize, Random.Range(0.25f, 0.45f), leak.liquid.Sour);
            }
        }

        private void Emit(Vector2 position, Vector2 velocity, float size, float lifetime, Color color)
        {
            particles.Emit(new ParticleSystem.EmitParams
            {
                position = new Vector3(position.x, position.y, transform.position.z),
                velocity = velocity,
                startSize = size,
                startLifetime = lifetime,
                startColor = color
            }, 1);
        }

        private void CreateParticles()
        {
            var particleObject = new GameObject("FoodLeakDrops_JCY") { layer = gameObject.layer };
            particles = particleObject.AddComponent<ParticleSystem>();
            particles.Stop();

            ParticleSystem.MainModule main = particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1500;
            ParticleSystem.EmissionModule emission = particles.emission;
            emission.enabled = false; // 필요할 때 Emit으로만 내보낸다.
            ParticleSystem.ShapeModule shape = particles.shape;
            shape.enabled = false;
            ParticleSystem.ForceOverLifetimeModule force = particles.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            force.y = -DropGravity;

            // 텍스처가 없으면 네모난 점으로 그려져서 도트와 어울린다.
            particleMaterial = new Material(Shader.Find("Sprites/Default"));
            var particleRenderer = particleObject.GetComponent<ParticleSystemRenderer>();
            particleRenderer.sharedMaterial = particleMaterial;
            particleRenderer.sortingOrder = SortingOrder;
        }
    }
}
