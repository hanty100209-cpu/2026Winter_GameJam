using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JCY
{
    /// <summary>
    /// 음식이 완전히 감염되는 순간 속이 터져 나온다. 우유는 줄줄 흐르고, 과일은 과즙이 튀고, 치즈와 빵은 부스러기가 흩어진다.
    /// 튄 것은 중력을 받아 아래 선반으로 떨어진다. 액체는 고이고 부스러기는 굴러 멈췄다가, 잠시 뒤 자연스럽게 사라진다.
    /// 보이기만 하고 감염이나 재화에는 영향이 없다.
    /// 균사가 있는 씬이면 자동으로 붙으므로 씬에 없어도 된다. 수치를 바꾸고 싶을 때만 균사 오브젝트에 미리 붙인다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(KTH_MyceliumNetwork))]
    public class FoodLeak_JCY : MonoBehaviour
    {
        /// <summary>떨어지는 방울이나 부스러기 한 개.</summary>
        private struct Drop
        {
            public FoodLiquid_JCY liquid;
            public Vector2 position;
            public Vector2 velocity;
            public Color color;
            public float size;
            public float rotation;  // 부스러기가 구른 각도
            public float flatness;  // 부스러기의 납작한 정도. 1이면 동그랗다
            public float age;       // 멈춘 뒤에는 멈춰 있던 시간
            public float linger;    // 부스러기가 멈춘 뒤 남아 있는 시간
            public int bounces;
            public bool isResting;
            public bool isSplash;   // 떨어지며 튄 잔방울. 또 튀지 않는다
        }

        /// <summary>시간을 두고 이어서 나오는 것. spout가 있으면 그 자리에서 흘러내리고, 없으면 음식 양옆으로 튄다.</summary>
        private struct Spurt
        {
            public KTH_Food food;
            public FoodLiquid_JCY liquid;
            public Vector2? spout;
            public float time;
            public int count;
            public float power;
        }

        [Tooltip("속이 터져 나오는 음식들. 여기에 없는 음식은 다 감염돼도 아무것도 나오지 않는다.")]
        [SerializeField] private FoodLiquid_JCY[] liquids =
        {
            FoodLiquid_JCY.CreateMilk("Milk"),
            FoodLiquid_JCY.CreateJuice("Strawberry", new Color32(0xe0, 0x2f, 0x45, 0xe6), new Color32(0x9c, 0x17, 0x32, 0xf0), new Color32(0xff, 0x8a, 0x94, 0xff), 1f),
            FoodLiquid_JCY.CreateJuice("Watermelon", new Color32(0xf0, 0x4a, 0x4a, 0xe0), new Color32(0xb4, 0x26, 0x34, 0xf0), new Color32(0xff, 0xa8, 0x9c, 0xff), 2f),
            FoodLiquid_JCY.CreateJuice("Tomato", new Color32(0xe4, 0x4a, 0x26, 0xe6), new Color32(0xa4, 0x26, 0x18, 0xf0), new Color32(0xff, 0x9c, 0x70, 0xff), 1.2f),
            FoodLiquid_JCY.CreateJuice("Kimchi", new Color32(0xd8, 0x3c, 0x1e, 0xe6), new Color32(0x96, 0x22, 0x14, 0xf0), new Color32(0xff, 0x90, 0x5c, 0xff), 1f),
            FoodLiquid_JCY.CreateJuice("Meat", new Color32(0xa8, 0x3a, 0x34, 0xe0), new Color32(0x6c, 0x1e, 0x20, 0xf0), new Color32(0xe0, 0x84, 0x74, 0xff), 0.9f),
            FoodLiquid_JCY.CreateJuice("Egg", new Color32(0xff, 0xb8, 0x2a, 0xf0), new Color32(0xd8, 0x80, 0x18, 0xf5), new Color32(0xff, 0xe6, 0x8c, 0xff), 0.9f),
            FoodLiquid_JCY.CreateCrumbs("Cheese", new Color32(0xf8, 0xcc, 0x4c, 0xff), new Color32(0xcc, 0x90, 0x28, 0xff), new Color32(0xff, 0xec, 0x9c, 0xff)),
            FoodLiquid_JCY.CreateCrumbs("Bread", new Color32(0xd8, 0xa0, 0x5c, 0xff), new Color32(0x9c, 0x64, 0x30, 0xff), new Color32(0xf6, 0xd8, 0xa0, 0xff))
        };
        [Tooltip("액체가 음식 옆으로 흘러내리는 자리의 개수.")]
        [SerializeField, Min(1)] private int spoutCount = 3;
        [Tooltip("떨어지는 빠르기.")]
        [SerializeField, Min(0.1f)] private float gravity = 9f;

        private const float PixelSize = 1f / 32f; // 균사 캔버스의 도트 크기와 맞춘다.
        private const int SortingOrder = 14;      // 균사(10)보다 위.
        private const int MaxDrops = 2500;
        private const float MaxFallTime = 6f;     // 받아 줄 선반이 없으면 이만큼 떨어지다 사라진다
        private const float MaxStretch = 0.6f;    // 빠르게 떨어지는 방울이 길쭉해지는 정도
        private const float VolumePerPixel = 0.35f; // 방울 넓이 중 웅덩이에 보태지는 비율
        private const int MaxBounces = 3;

        private readonly List<LiquidPool_JCY> pools = new List<LiquidPool_JCY>();
        private readonly List<Drop> drops = new List<Drop>();
        private readonly List<Spurt> spurts = new List<Spurt>();
        private readonly ParticleSystem.Particle[] drawn = new ParticleSystem.Particle[MaxDrops];
        private KTH_MyceliumNetwork network;
        private KTH_FoodManager foods;
        private ParticleSystem particles;
        private Material particleMaterial;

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
        }

        private void Start()
        {
            foods = KTH_FoodManager.Instance;
            if (foods != null) foods.FullyInfected += Erupt;
        }

        private void OnDestroy()
        {
            if (foods != null) foods.FullyInfected -= Erupt;
            foreach (LiquidPool_JCY pool in pools)
            {
                if (pool != null) Destroy(pool.gameObject);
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
                if (spurt.food == null) continue; // 그새 쥐가 먹어 치웠다
                if (spurt.spout.HasValue) Dribble(spurt);
                else Spray(spurt);
            }

            float deltaTime = Mathf.Min(Time.deltaTime, 0.05f);
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                Drop drop = drops[i];
                if (Move(ref drop, deltaTime))
                {
                    drops[i] = drop;
                    continue;
                }
                // 순서는 상관없으므로 맨 뒤의 것을 옮겨 와 빠르게 지운다.
                drops[i] = drops[drops.Count - 1];
                drops.RemoveAt(drops.Count - 1);
            }
            Draw();
        }

        // ---------- 터지기 ----------

        /// <summary>속까지 다 감염된 음식에서 내용물이 터져 나온다.</summary>
        private void Erupt(KTH_Food food)
        {
            FoodLiquid_JCY liquid = System.Array.Find(liquids, item => item.FoodId == food.FoodId);
            if (liquid == null) return;

            var burst = new Spurt { food = food, liquid = liquid, time = Time.time, count = liquid.DropCount, power = 1f };
            Spray(burst);
            spurts.Add(Later(burst, 0.16f, liquid.DropCount / 2, 0.75f));
            spurts.Add(Later(burst, 0.34f, liquid.DropCount / 3, 0.5f));

            if (liquid.IsCrumbs) return;
            MyceliumSound_JCY.Play(MyceliumSfx_JCY.Leak);
            AddDribbles(burst);
        }

        private static Spurt Later(Spurt spurt, float delay, int count, float power)
        {
            spurt.time += delay;
            spurt.count = count;
            spurt.power = power;
            return spurt;
        }

        /// <summary>음식 양옆 몇 군데에서 방울이 이어서 흘러내린다. 처음에는 콸콸, 갈수록 뜸해진다.</summary>
        private void AddDribbles(Spurt burst)
        {
            var spouts = new Vector2[spoutCount];
            for (int i = 0; i < spoutCount; i++)
            {
                spouts[i] = GetSidePoint(burst.food, i % 2 == 0 ? 1f : -1f);
            }

            for (int i = 0; i < burst.liquid.DribbleCount; i++)
            {
                float progress = Random.value;
                Spurt dribble = Later(burst, progress * progress * burst.liquid.DribbleTime, 1, 1f);
                dribble.spout = spouts[i % spoutCount];
                spurts.Add(dribble);
            }
        }

        /// <summary>음식 옆면에서 가운데보다 조금 아래의 한 점. side가 -1이면 왼쪽, 1이면 오른쪽이다.</summary>
        private static Vector2 GetSidePoint(KTH_Food food, float side)
        {
            Vector2 center = food.GetComponent<SpriteRenderer>().bounds.center;
            Vector2 outward = Quaternion.Euler(0f, 0f, side * Random.Range(55f, 95f)) * Vector2.down;
            // 음식 겉면에서 보이도록 가장자리보다 살짝 안쪽에서 나온다.
            return food.ClosestPoint(center + outward * (food.Radius * 2f)) - outward * 0.1f;
        }

        private void Spray(Spurt spurt)
        {
            for (int i = 0; i < spurt.count; i++)
            {
                float side = Random.value < 0.5f ? -1f : 1f;
                // 위로 솟지 않고 옆으로 비스듬히 튀어서 바로 떨어지기 시작한다.
                Vector2 heading = Quaternion.Euler(0f, 0f, side * Random.Range(60f, 130f)) * Vector2.down;
                // 대부분은 살짝, 몇 개만 세게 튄다.
                float speed = Mathf.Lerp(spurt.liquid.BurstSpeed.x, spurt.liquid.BurstSpeed.y, Random.value * Random.value) * spurt.power;
                float size = spurt.liquid.IsCrumbs ? Random.Range(2.5f, 6f) : Random.Range(2f, 5f);
                AddDrop(spurt.liquid, GetSidePoint(spurt.food, side), heading * speed, size, false);
            }
        }

        private void Dribble(Spurt spurt)
        {
            Vector2 spout = spurt.spout.Value;
            float side = Mathf.Sign(spout.x - spurt.food.transform.position.x);
            var velocity = new Vector2(side * Random.Range(0f, 0.35f), Random.Range(-0.3f, 0.1f));
            AddDrop(spurt.liquid, spout + Random.insideUnitCircle * PixelSize, velocity, Random.Range(2f, 3.8f), false);
        }

        // ---------- 떨어지기 ----------

        /// <summary>pixels는 도트로 잰 크기이다.</summary>
        private void AddDrop(FoodLiquid_JCY liquid, Vector2 position, Vector2 velocity, float pixels, bool isSplash)
        {
            if (drops.Count >= MaxDrops) return;
            float tone = Random.value;
            drops.Add(new Drop
            {
                liquid = liquid,
                position = position,
                velocity = velocity,
                size = pixels * PixelSize,
                rotation = Random.Range(0f, 360f),
                flatness = Random.Range(0.55f, 1f),
                color = tone < 0.25f ? liquid.Highlight : tone < 0.45f && liquid.IsCrumbs ? liquid.Shade : liquid.Color,
                linger = liquid.LingerTime * Random.Range(0.7f, 1.3f),
                isSplash = isSplash
            });
        }

        /// <summary>한 프레임 움직인다. 웅덩이에 합쳐졌거나 다 사라졌으면 false.</summary>
        private bool Move(ref Drop drop, float deltaTime)
        {
            drop.age += deltaTime;
            if (drop.isResting) return drop.age < drop.linger + drop.liquid.FadeTime;
            if (drop.age > MaxFallTime) return false;

            drop.velocity += Vector2.down * (gravity * deltaTime);
            Vector2 step = drop.velocity * deltaTime;
            RaycastHit2D hit = Physics2D.Raycast(drop.position, step.normalized, step.magnitude, network.Settings.WallLayers);
            if (!hit)
            {
                drop.position += step;
                drop.rotation += step.x * 400f;
                return true;
            }

            if (hit.normal.y < 0.5f)
            {
                // 옆면이나 밑면에 부딪치면 힘을 잃고 그대로 떨어진다.
                drop.position = hit.point + hit.normal * 0.01f;
                drop.velocity = Vector2.Reflect(drop.velocity, hit.normal) * 0.2f;
                return true;
            }
            if (drop.liquid.IsCrumbs)
            {
                Bounce(ref drop, hit);
                return true;
            }
            Land(drop, hit);
            return false;
        }

        /// <summary>부스러기는 몇 번 통통 튀다가 선반 위에 멈춘다.</summary>
        private static void Bounce(ref Drop drop, RaycastHit2D hit)
        {
            drop.position = hit.point + Vector2.up * 0.01f;
            drop.velocity = new Vector2(drop.velocity.x * 0.55f, -drop.velocity.y * Random.Range(0.2f, 0.4f));
            drop.bounces++;
            if (drop.bounces < MaxBounces && drop.velocity.y > 0.4f) return;

            drop.isResting = true;
            drop.age = 0f;
        }

        /// <summary>액체 방울은 선반 위 웅덩이에 합쳐지고, 큰 방울은 잔방울을 튀긴다.</summary>
        private void Land(Drop drop, RaycastHit2D hit)
        {
            pools.RemoveAll(item => item == null);
            LiquidPool_JCY pool = pools.Find(item => item.Accepts(drop.liquid, hit.collider, hit.point));
            if (pool == null)
            {
                pool = LiquidPool_JCY.Create(drop.liquid, hit.collider, hit.point, transform.position.z, gameObject.layer, network.Settings.WallLayers);
                pool.Spilled += OnSpilled;
                pools.Add(pool);
            }
            float pixels = drop.size / PixelSize;
            pool.Add(hit.point.x, pixels * pixels * VolumePerPixel);

            if (drop.isSplash || pixels < 3f || Random.value < 0.4f) return;
            var velocity = new Vector2(Random.Range(-0.9f, 0.9f), Random.Range(0.8f, 1.7f));
            AddDrop(drop.liquid, hit.point + Vector2.up * 0.02f, velocity, 1.6f, true);
        }

        private void OnSpilled(FoodLiquid_JCY liquid, Vector2 position, float side)
        {
            AddDrop(liquid, position, new Vector2(side * 0.15f, 0f), 3, false);
        }

        // ---------- 그리기 ----------

        private void Draw()
        {
            for (int i = 0; i < drops.Count; i++)
            {
                Drop drop = drops[i];
                Color color = drop.color;
                float size = drop.size;
                if (drop.isResting)
                {
                    // 남아 있다가 작아지며 흐려진다.
                    float fade = Mathf.Clamp01((drop.age - drop.linger) / drop.liquid.FadeTime);
                    color.a *= 1f - fade;
                    size *= 1f - fade * 0.5f;
                }
                GetShape(drop, out float stretch, out float rotation);
                // 선반에 박히지 않도록 position이 바닥에 오게 그린다.
                drawn[i] = new ParticleSystem.Particle
                {
                    position = new Vector3(drop.position.x, drop.position.y + size * (drop.isResting ? stretch : 1f) * 0.5f, transform.position.z),
                    startColor = color,
                    startSize3D = drop.liquid.IsCrumbs ? new Vector3(size, size * stretch, 1f) : new Vector3(size / stretch, size * stretch, 1f),
                    rotation = rotation,
                    startLifetime = 1f,
                    remainingLifetime = 1f
                };
            }
            particles.SetParticles(drawn, drops.Count);
        }

        /// <summary>액체는 떨어지는 방향으로 길쭉해지고, 부스러기는 울퉁불퉁하게 구른다.</summary>
        private static void GetShape(Drop drop, out float stretch, out float rotation)
        {
            if (drop.liquid.IsCrumbs)
            {
                stretch = drop.flatness;
                rotation = drop.isResting ? 0f : drop.rotation; // 멈추면 납작하게 눕는다
                return;
            }
            stretch = 1f + Mathf.Clamp01(drop.velocity.magnitude / 6f) * MaxStretch;
            rotation = Mathf.Atan2(drop.velocity.x, drop.velocity.y) * Mathf.Rad2Deg;
        }

        private void CreateParticles()
        {
            var particleObject = new GameObject("FoodLeakDrops_JCY") { layer = gameObject.layer };
            particles = particleObject.AddComponent<ParticleSystem>();

            // 움직임은 직접 계산하고 그리기만 맡긴다.
            ParticleSystem.MainModule main = particles.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.startSize3D = true;
            main.maxParticles = MaxDrops;
            ParticleSystem.EmissionModule emission = particles.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = particles.shape;
            shape.enabled = false;

            particleMaterial = RoundParticle_JCY.CreateMaterial();
            var particleRenderer = particleObject.GetComponent<ParticleSystemRenderer>();
            particleRenderer.sharedMaterial = particleMaterial;
            particleRenderer.sortingOrder = SortingOrder;
        }
    }
}
