using System.Collections.Generic;
using UnityEngine;

namespace JCY
{
    /// <summary>
    /// 균사 마디에서 포자를 날린다. 포자는 둥실둥실 떠다니다가 다른 가지에 닿으면 터지며 새 가지들을 퍼뜨린다.
    /// 음식에 닿아도 터지며 그 음식을 감염시킨다. 이미 다 썩은 음식에는 반응하지 않는다.
    /// 터져 나온 가지도 떠 있던 다른 포자를 터뜨려 연쇄가 일어난다. 갓 나온 포자는 자리를 잡을 때까지 터지지 않는다.
    /// 포자 노드(NodeUpGrade_Spore_JCY)를 진화시키기 전에는 확률이 0이라 포자가 나오지 않는다.
    /// 노드가 자동으로 붙여 주므로 씬에 없어도 된다. 수치를 바꾸고 싶을 때만 균사 오브젝트에 미리 붙인다.
    /// </summary>
    [RequireComponent(typeof(BranchBurst_JCY), typeof(BurstEffect_JCY))]
    public class MyceliumGrowth_JCY : MonoBehaviour
    {
        private const int LandingTries = 16;
        private const float TouchCheckInterval = 0.08f;

        [Header("포자")]
        [Tooltip("동시에 떠 있을 수 있는 포자의 최대 개수.")]
        [SerializeField, Min(0)] private int maxSpores = 24;
        [Tooltip("마디에서 날아가는 거리. 최소, 최대.")]
        [SerializeField] private Vector2 sporeDistance = new Vector2(0.9f, 2f);
        [Tooltip("마디에서 나와 자리를 잡을 때까지 걸리는 시간(초). 그 전에는 닿아도 반응하지 않는다.")]
        [SerializeField, Min(0.01f)] private float flightTime = 1.8f;
        [Tooltip("자리를 잡은 뒤 둥실둥실 떠다니는 폭.")]
        [SerializeField, Min(0f)] private float floatRange = 0.22f;
        [Tooltip("가지나 음식이 이 거리 안에 들어오면 닿은 것으로 본다.")]
        [SerializeField, Min(0.01f)] private float touchRadius = 0.24f;

        [Header("터질 때")]
        [Tooltip("닿은 뒤 부풀어 오르는 시간(초). 이 시간이 지나면 터진다.")]
        [SerializeField, Min(0.01f)] private float swellTime = 0.16f;
        [SerializeField, Min(1)] private int burstCount = 6;
        [Tooltip("퍼지는 가지의 길이. 최소, 최대.")]
        [SerializeField] private Vector2 burstLength = new Vector2(0.8f, 1.6f);
        [SerializeField] private Color dustColor = new Color32(0xf0, 0xd5, 0x8a, 0xff);

        [Header("그리는 순서")]
        [Tooltip("균사(10)보다 커야 균사 위에 보인다.")]
        [SerializeField] private int sortingOrder = 14;

        private class Spore
        {
            public SpriteRenderer Body;
            public SpriteRenderer Glow;
            public Vector2 Start;
            public Vector2 Home;     // 떠다니는 중심
            public Vector2 Position;
            public Vector2 TouchPoint;
            public KTH_Food Food;    // 닿아서 터지게 한 음식. 가지에 닿았으면 null
            public float Age;
            public float Phase;
            public float Size;
            public float NextCheck;
            public float SwellAge = -1f; // 0 이상이면 터지는 중
        }

        private readonly List<Spore> spores = new List<Spore>();
        private KTH_MyceliumNetwork network;
        private BranchBurst_JCY burst;
        private BurstEffect_JCY effect;
        private float sporeChance;
        private float burstLengthPercent;

        /// <summary>지금 떠 있는 포자의 개수. 날아가는 중인 것도 센다.</summary>
        public int SporeCount => spores.Count;

        /// <summary>마디에서 포자가 나올 확률을 올린다. 포자 노드가 부른다.</summary>
        public void AddSporeChance(float amount) => sporeChance = Mathf.Clamp01(sporeChance + amount);

        /// <summary>포자가 터질 때 퍼지는 가지를 늘린다. 20이면 +20%. 포자 폭발 위력 노드가 부른다.</summary>
        public void AddBurstLengthPercent(float amount) => burstLengthPercent = Mathf.Max(0f, burstLengthPercent + amount);

        /// <summary>노드가 더한 값을 모두 지운다.</summary>
        public void ClearNodeEffects()
        {
            sporeChance = 0f;
            burstLengthPercent = 0f;
        }

        private void Awake()
        {
            network = GetComponent<KTH_MyceliumNetwork>();
            burst = GetComponent<BranchBurst_JCY>();
            effect = GetComponent<BurstEffect_JCY>();
            network.NodeCreated += OnNodeCreated;
            burst.Grew += OnBurstBranchGrew;
        }

        private void OnDestroy()
        {
            network.NodeCreated -= OnNodeCreated;
            burst.Grew -= OnBurstBranchGrew;
        }

        private void Update()
        {
            for (int i = spores.Count - 1; i >= 0; i--)
            {
                Spore spore = spores[i];
                spore.Age += Time.deltaTime;

                if (spore.SwellAge >= 0f)
                {
                    spore.SwellAge += Time.deltaTime;
                    if (spore.SwellAge >= swellTime)
                    {
                        spores.RemoveAt(i);
                        Explode(spore);
                        continue;
                    }
                }
                else
                {
                    Float(spore);
                    CheckTouch(spore);
                    if (Random.value < Time.deltaTime * 1.5f) effect.Shed(spore.Position, dustColor);
                }
                Draw(spore);
            }
        }

        // 터지며 생긴 마디는 이 이벤트를 부르지 않으므로 거기서는 포자가 나오지 않는다.
        private void OnNodeCreated(KTH_MyceliumNode node)
        {
            if (spores.Count >= maxSpores || Random.value >= sporeChance) return;
            if (!TryFindHome(node.Position, out Vector2 home)) return;

            SpriteRenderer body = effect.CreateSprite("Spore_JCY", effect.SporeSprite, sortingOrder);
            SpriteRenderer glow = effect.CreateSprite("Glow", effect.GlowSprite, sortingOrder - 1);
            glow.transform.SetParent(body.transform, false);

            spores.Add(new Spore
            {
                Body = body,
                Glow = glow,
                Start = node.Position,
                Position = node.Position,
                Home = home,
                Phase = Random.Range(0f, 100f),
                Size = Random.Range(0.75f, 1.1f)
            });
            effect.Puff(node.Position, 8, 1.6f, 0.05f, dustColor);
            MyceliumSound_JCY.Play(MyceliumSfx_JCY.SporeRelease);
        }

        // 떠다니다가 저절로 닿지 않도록, 벽과 이미 자란 가지에서 떨어진 곳을 고른다. 없으면 포자를 내지 않는다.
        private bool TryFindHome(Vector2 start, out Vector2 home)
        {
            float clearance = touchRadius + floatRange * 1.5f;
            for (int i = 0; i < LandingTries; i++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float distance = Random.Range(sporeDistance.x, sporeDistance.y);
                home = start + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;

                if (burst.IsBlocked(start, home)) continue;
                if (network.TryFindGrabPoint(home, clearance, out _)) continue;
                return true;
            }
            home = start;
            return false;
        }

        // 서로 다른 속도의 느린 흔들림을 겹쳐 바람에 실린 것처럼 불규칙하게 떠다닌다.
        private void Float(Spore spore)
        {
            float flight = Mathf.Clamp01(spore.Age / flightTime);
            float time = spore.Age + spore.Phase;
            var sway = new Vector2(
                Mathf.Sin(time * 0.7f) * 0.7f + Mathf.Sin(time * 1.63f) * 0.3f,
                Mathf.Sin(time * 0.93f + 1.7f) * 0.7f + Mathf.Sin(time * 2.1f) * 0.3f);

            float eased = 1f - (1f - flight) * (1f - flight) * (1f - flight);
            spore.Position = Vector2.Lerp(spore.Start, spore.Home, eased) + sway * (floatRange * flight);
        }

        private void CheckTouch(Spore spore)
        {
            if (spore.Age < flightTime || spore.Age < spore.NextCheck) return;
            spore.NextCheck = spore.Age + TouchCheckInterval;
            if (TryTouchFood(spore)) return;
            if (!network.TryFindGrabPoint(spore.Position, touchRadius, out Vector2 point)) return;

            if (burst.IsBurstNode(point))
            {
                // 터진 가지는 자라는 순간에만 포자를 터뜨린다. 이미 있던 마디에서는 슬며시 밀려난다.
                Vector2 away = spore.Position - point;
                away = away.sqrMagnitude > 1e-6f ? away.normalized : Vector2.up;
                Vector2 pushed = spore.Home + away * 0.05f;
                if (!burst.IsBlocked(spore.Home, pushed)) spore.Home = pushed;
                return;
            }
            StartSwelling(spore, point);
        }

        private bool TryTouchFood(Spore spore)
        {
            if (KTH_FoodManager.Instance == null) return false;
            foreach (KTH_Food food in KTH_FoodManager.Instance.Foods)
            {
                if (food.IsFullyInfected) continue;
                Vector2 point = food.ClosestPoint(spore.Position);
                if (Vector2.Distance(point, spore.Position) > touchRadius || burst.IsBlocked(spore.Position, point)) continue;
                spore.Food = food;
                StartSwelling(spore, point);
                return true;
            }
            return false;
        }

        // 포자나 음식이 터지며 나온 가지는 네트워크의 가지가 아니라서 따로 확인한다.
        private void OnBurstBranchGrew(Vector2 from, Vector2 to)
        {
            Vector2 line = to - from;
            foreach (Spore spore in spores)
            {
                if (spore.SwellAge >= 0f || spore.Age < flightTime) continue;
                float t = Mathf.Clamp01(Vector2.Dot(spore.Position - from, line) / Mathf.Max(line.sqrMagnitude, 1e-6f));
                Vector2 point = from + line * t;
                if (Vector2.Distance(spore.Position, point) <= touchRadius) StartSwelling(spore, point);
            }
        }

        private static void StartSwelling(Spore spore, Vector2 touchPoint)
        {
            spore.SwellAge = 0f;
            spore.TouchPoint = touchPoint;
        }

        private void Explode(Spore spore)
        {
            Vector2 center = spore.Position;
            Destroy(spore.Body.gameObject);

            // 부풀어 오르는 사이에 쥐가 먹어 치웠으면 null이다.
            if (spore.Food != null) network.InfectFood(spore.Food, spore.TouchPoint);
            burst.Connect(spore.TouchPoint, center);
            burst.AddNode(center);
            burst.Burst(center, burstCount, burstLength * (1f + burstLengthPercent / 100f), 0f);

            effect.Puff(center, 45, 6f, 0.1f, dustColor);
            effect.Ring(center, 1.1f, 0.35f, dustColor);
            effect.Ring(center, 0.55f, 0.2f, Color.white);
            MyceliumSound_JCY.Play(MyceliumSfx_JCY.SporePop);
        }

        private void Draw(Spore spore)
        {
            float appear = Mathf.Clamp01(spore.Age / 0.4f);
            float breath = 1f + Mathf.Sin((spore.Age + spore.Phase) * 2.2f) * 0.07f;
            float scale = spore.Size * breath * appear;
            Vector2 position = spore.Position;
            Color glowColor = dustColor;
            glowColor.a = 0.75f + 0.25f * breath;

            if (spore.SwellAge >= 0f)
            {
                // 부르르 떨며 빠르게 부풀어 오른다.
                float swell = Mathf.Clamp01(spore.SwellAge / swellTime);
                scale *= 1f + swell * swell * 1.2f;
                position += Random.insideUnitCircle * (0.05f * swell);
                glowColor = Color.Lerp(glowColor, Color.white, swell);
            }

            Transform body = spore.Body.transform;
            body.position = effect.ToWorld(position);
            body.localScale = Vector3.one * scale;
            body.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin((spore.Age + spore.Phase) * 0.6f) * 25f);
            spore.Glow.color = glowColor;
        }
    }
}
