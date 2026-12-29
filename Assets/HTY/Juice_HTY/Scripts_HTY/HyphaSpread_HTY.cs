using System;
using System.Collections.Generic;
using HTY.Food;
using UnityEngine;
using Random = UnityEngine.Random;

namespace HTY.Juice
{
    /// <summary>
    /// 다 썩은 음식 둘레로 균사가 가지를 치며 퍼졌다가 음식 속으로 빨려 드는 이펙트.
    /// 그림일 뿐이라 진짜 균사(KTH_MyceliumNetwork)에는 마디도 가지도 생기지 않고, 다른 음식을 감염시키지도 않는다.
    /// </summary>
    [RequireComponent(typeof(StreakFx_HTY))]
    public class HyphaSpread_HTY : MonoBehaviour
    {
        [Tooltip("퍼지기 시작해서 빨려 들기까지의 시간(초)")]
        [SerializeField, Min(0.05f)] float spreadTime = 0.8f;
        [Tooltip("빨려 드는 데 걸리는 시간(초)")]
        [SerializeField, Min(0.05f)] float absorbTime = 0.28f;
        [Tooltip("뻗어 나가는 길이. 최소, 최대")]
        [SerializeField] Vector2 length = new Vector2(0.7f, 1.4f);
        [Tooltip("음식 하나에서 나오는 가닥 수")]
        [SerializeField, Range(0, 60)] int strandCount = 16;
        [SerializeField, Range(0f, 0.2f)] float thickness = 0.018f;
        [SerializeField] Color growColor = new Color(0.56f, 0.86f, 0.4f);
        [Tooltip("빨려 들 때의 색")]
        [SerializeField] Color absorbColor = new Color(0.82f, 1f, 0.55f);

        const float StepLength = 0.11f;
        const int MaxSpreads = 4; // 한꺼번에 여럿이 썩으면 나머지는 퍼지는 과정 없이 바로 터진다

        /// <summary>구불구불한 선 하나. 곁가지는 줄기의 start 지점까지 자란 뒤에 나온다.</summary>
        class Strand
        {
            public Vector2[] points; // 음식 위치를 기준으로 한 좌표
            public float start, thickness;
        }

        class Spread
        {
            public KTH_Food food;
            public float age;
            public Vector2 center; // 음식 위치를 기준으로 한 그림의 가운데
            public readonly List<Strand> strands = new List<Strand>();
        }

        readonly List<Spread> spreads = new List<Spread>();
        StreakFx_HTY fx;

        /// <summary>균사가 모두 빨려 든 순간.</summary>
        public event Action<KTH_Food> Absorbed;

        public int Count => spreads.Count;

        void Awake() => fx = GetComponent<StreakFx_HTY>();

        /// <summary>음식 둘레 전체에서 퍼진다. network는 벽을 알아보는 데에만 쓴다.</summary>
        public void Play(KTH_Food food, KTH_MyceliumNetwork network)
        {
            if (spreads.Count >= MaxSpreads)
            {
                Absorbed?.Invoke(food);
                return;
            }
            Vector2 origin = food.transform.position;
            Vector2 center = food.GetComponent<SpriteRenderer>().bounds.center;
            var spread = new Spread { food = food, center = center - origin };
            for (int i = 0; i < strandCount; i++)
            {
                float angle = (i + Random.Range(-0.35f, 0.35f)) * 360f / strandCount;
                Vector2 direction = Direction(angle);
                Vector2 root = Vector2.Lerp(center, food.ClosestPoint(center + direction * (food.Radius * 1.5f)), 0.92f);
                float wanted = Random.Range(length.x, length.y);
                // 선반을 뚫고 나가지 않게 막힌 곳까지만 뻗는다.
                if (network.IsBlocked(root, root + direction * wanted, out Vector2 end)) wanted = Vector2.Distance(root, end);
                if (wanted < StepLength * 2f) continue;

                float start = Random.Range(0f, 0.25f); // 한꺼번에 나오지 않고 조금씩 어긋난다
                Strand stem = Grow(root - origin, angle, wanted, start, thickness, 9f);
                spread.strands.Add(stem);

                int branches = Random.Range(1, 3);
                for (int k = 0; k < branches; k++)
                {
                    int at = Random.Range(1, Mathf.Max(2, Mathf.CeilToInt(stem.points.Length * 0.7f)));
                    Vector2 along = stem.points[at] - stem.points[at - 1];
                    float side = k % 2 == 0 ? 1f : -1f;
                    float branchAngle = Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg + side * Random.Range(28f, 55f);
                    float branchLength = wanted * Random.Range(0.25f, 0.5f);
                    Vector2 from = origin + stem.points[at];
                    if (network.IsBlocked(from, from + Direction(branchAngle) * branchLength, out Vector2 branchEnd)) branchLength = Vector2.Distance(from, branchEnd);
                    if (branchLength < StepLength) continue;
                    spread.strands.Add(Grow(stem.points[at], branchAngle, branchLength, Mathf.Lerp(start, 1f, at / (float)stem.points.Length * 0.6f), thickness * 0.5f, 14f));
                }
            }
            spreads.Add(spread);
        }

        public void Clear() => spreads.Clear();

        static Strand Grow(Vector2 from, float angle, float length, float start, float thickness, float wiggle)
        {
            var points = new Vector2[Mathf.Max(2, Mathf.CeilToInt(length / StepLength) + 1)];
            points[0] = from;
            float step = length / (points.Length - 1);
            float bend = 0f;
            for (int i = 1; i < points.Length; i++)
            {
                bend = bend * 0.75f + Random.Range(-wiggle, wiggle);
                points[i] = points[i - 1] + Direction(angle + bend) * step;
            }
            return new Strand { points = points, start = start, thickness = thickness };
        }

        void LateUpdate()
        {
            for (int i = spreads.Count - 1; i >= 0; i--)
            {
                Spread spread = spreads[i];
                spread.age += Time.deltaTime;
                if (spread.food == null)
                {
                    spreads.RemoveAt(i);
                    continue;
                }
                if (spread.age >= spreadTime + absorbTime)
                {
                    spreads.RemoveAt(i);
                    Absorbed?.Invoke(spread.food);
                    continue;
                }
                Draw(spread);
            }
        }

        void Draw(Spread spread)
        {
            float grown = Mathf.Clamp01(spread.age / spreadTime);
            float absorbed = Mathf.Clamp01((spread.age - spreadTime) / absorbTime);
            float left = 1f - absorbed * absorbed; // 천천히 떨어지다가 확 빨려 든다
            Color color = Color.Lerp(growColor, absorbColor, absorbed * 2f);
            Vector2 origin = spread.food.transform.position;
            var view = new FoodView_HTY(spread.food); // 눈에 보이는 음식의 겉에서 뻗도록 옮긴다

            foreach (Strand strand in spread.strands)
            {
                float progress = Mathf.Clamp01((grown - strand.start) / (1f - strand.start));
                progress = 1f - (1f - progress) * (1f - progress);
                float visible = progress * (strand.points.Length - 1);
                for (int i = 0; i < visible; i++)
                {
                    Vector2 from = strand.points[i];
                    Vector2 to = Vector2.Lerp(from, strand.points[i + 1], visible - i);
                    float along = (i + 0.5f) / strand.points.Length;
                    fx.DrawLine(view.ToVisible(origin + Pull(from, spread, left)), view.ToVisible(origin + Pull(to, spread, left)), strand.thickness * (1f - 0.6f * along), color);
                }
                // 자라는 끝은 밝은 점으로 보인다.
                if (progress <= 0f || progress >= 1f) continue;
                int last = Mathf.Min((int)visible, strand.points.Length - 2);
                Vector2 tip = view.ToVisible(origin + Vector2.Lerp(strand.points[last], strand.points[last + 1], visible - last));
                fx.DrawLine(tip, tip, strand.thickness * 1.5f, absorbColor);
            }
        }

        // 줄기와 곁가지가 떨어지지 않도록 모든 점이 함께 음식 가운데로 좁혀 들며 살짝 휘감긴다.
        static Vector2 Pull(Vector2 point, Spread spread, float left)
        {
            if (left >= 1f) return point;
            return spread.center + (Vector2)(Quaternion.Euler(0f, 0f, (1f - left) * 35f) * (point - spread.center)) * left;
        }

        static Vector2 Direction(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));
    }
}
