using System.Collections.Generic;
using UnityEngine;

namespace JCY
{
    /// <summary>
    /// 음식 하나가 썩을 때의 특별한 규칙. 음식마다 아래 클래스 중 하나가 붙는다.
    /// FoodTraits_JCY가 만들고 매 프레임 불러 준다. 설명 글은 레시피 북의 재료 SO(IngredientSO_HTY)에 있다.
    /// </summary>
    public abstract class FoodTrait_JCY
    {
        protected FoodTraits_JCY Owner { get; private set; }
        protected KTH_Food Food { get; private set; }
        protected Bounds Bounds => Food.GetComponent<SpriteRenderer>().bounds;

        public void Init(FoodTraits_JCY owner, KTH_Food food)
        {
            Owner = owner;
            Food = food;
            food.InfectRule = OnHit;
        }

        /// <summary>균사가 닿았을 때. 감염 범위의 배율을 돌려준다. 0이면 감염되지 않는다.</summary>
        protected virtual float OnHit(Vector2 point) => 1f;

        /// <summary>완전히 감염되기 전까지 매 프레임.</summary>
        public virtual void Tick() { }

        /// <summary>완전히 감염됐거나 음식이 사라졌을 때. 만들어 둔 것을 치운다.</summary>
        public virtual void End() { }

        public static FoodTrait_JCY Create(string foodId)
        {
            switch (foodId)
            {
                case "Bread": return new BreadTrait_JCY();
                case "Strawberry": return new StrawberryTrait_JCY();
                case "Tomato": return new TomatoTrait_JCY();
                case "Egg": return new EggTrait_JCY();
                case "Milk": return new MilkTrait_JCY();
                case "Cheese": return new CheeseTrait_JCY();
                case "Meat": return new MeatTrait_JCY();
                case "Watermelon": return new WatermelonTrait_JCY();
                case "Kimchi": return new KimchiTrait_JCY();
                default: return null;
            }
        }
    }

    /// <summary>식빵: 많이 찌를수록 빨라지는 효과가 두 배.</summary>
    public class BreadTrait_JCY : FoodTrait_JCY
    {
        public override void Tick()
        {
            if (!Food.IsInfected) return;
            float normal = Owner.Foods.GetSpreadSpeed(Food.ContactCount) / Mathf.Max(0.001f, Owner.Foods.GetSpreadSpeed(1));
            Food.SpeedScale = (normal * 2f - 1f) / normal;
        }
    }

    /// <summary>딸기: 한 발이면 끝까지 빠르게 번진다. 더 쏴도 소용없다.</summary>
    public class StrawberryTrait_JCY : FoodTrait_JCY
    {
        private const float RushSpeed = 0.9f;

        protected override float OnHit(Vector2 point)
        {
            if (Food.IsInfected) return 0f;
            Food.Rush(RushSpeed);
            return 1f;
        }
    }

    /// <summary>토마토: 멀리서 날아온 균사만 껍질을 뚫는다. 뚫리면 단번에 썩는다.</summary>
    public class TomatoTrait_JCY : FoodTrait_JCY
    {
        private const float PierceDistance = 2f;
        private const float RushSpeed = 4f;

        protected override float OnHit(Vector2 point)
        {
            if (Food.IsInfected) return 1f;
            if (Vector2.Distance(Owner.LastShot, point) < PierceDistance)
            {
                Owner.ShowBlocked(point);
                return 0f;
            }
            Food.Rush(RushSpeed);
            Owner.ShowTriggered(point, FoodTraits_JCY.JuiceColor);
            MyceliumSound_JCY.Play(MyceliumSfx_JCY.Leak);
            return 1f;
        }
    }

    /// <summary>달걀: 맞을 때마다 금이 간다. 금이 아물기 전에 세 번 맞히면 껍데기가 갈라져 속이 나오고, 잠시 뒤 단번에 썩는다.</summary>
    public class EggTrait_JCY : FoodTrait_JCY
    {
        private const int HitsToBreak = 3;
        private const float HealTime = 8f;
        private const float RushSpeed = 3f;
        private const float RotDelay = 0.9f; // 갈라진 뒤 속이 보이다가 썩기 시작할 때까지

        private readonly List<(float time, GameObject line)> cracks = new List<(float, GameObject)>();
        private float breakTime = -1f;
        private bool isRotting;

        protected override float OnHit(Vector2 point)
        {
            if (isRotting) return 1f;
            if (breakTime >= 0f) return 0f; // 껍데기가 갈라지는 중
            cracks.Add((Time.time, Owner.DrawCrack(point, Bounds.center, Food.Radius * 0.7f)));
            if (cracks.Count < HitsToBreak)
            {
                Owner.ShowBlocked(point);
                return 0f;
            }
            breakTime = Time.time;
            End(); // 금은 갈라진 껍데기에 남지 않는다.
            Owner.ShowTriggered(Bounds.center, Color.white);
            if (Food.TryGetComponent(out KTH_FoodBreak shell)) shell.Break();
            return 0f;
        }

        public override void Tick()
        {
            if (breakTime >= 0f)
            {
                if (isRotting || Time.time - breakTime < RotDelay) return;
                isRotting = true;
                Food.Rush(RushSpeed);
                Food.Infect(Bounds.center);
                return;
            }
            if (cracks.Count == 0 || Time.time - cracks[0].time < HealTime) return;
            Object.Destroy(cracks[0].line);
            cracks.RemoveAt(0);
        }

        public override void End()
        {
            foreach ((float _, GameObject line) in cracks) Object.Destroy(line);
            cracks.Clear();
        }
    }

    /// <summary>우유: 낮은 곳을 뚫을수록 많이 쏟아져서 넓고 빠르게 썩는다.</summary>
    public class MilkTrait_JCY : FoodTrait_JCY
    {
        private static readonly Vector2 RangeScale = new Vector2(3f, 0.5f); // 바닥, 꼭대기

        protected override float OnHit(Vector2 point)
        {
            float height = Mathf.InverseLerp(Bounds.min.y, Bounds.max.y, point.y);
            Food.SpeedScale = Mathf.Max(Food.SpeedScale, Mathf.Lerp(2f, 1f, height));
            if (height < 0.4f) Owner.ShowTriggered(point, Color.white);
            return Mathf.Lerp(RangeScale.x, RangeScale.y, height);
        }
    }

    /// <summary>치즈: 겉은 아주 느리다. 균사가 구멍에 닿으면 안에서 사방으로 번진다.</summary>
    public class CheeseTrait_JCY : FoodTrait_JCY
    {
        private const float SurfaceSpeed = 0.3f;
        private const float RushSpeed = 1.5f;
        private const float CheckInterval = 0.15f;

        // 치즈 모델(Cheese_PS1)에 파인 구멍 (모델 기준 위치, 반지름). 모델을 바꾸면 같이 고친다.
        private static readonly Vector4[] Holes =
        {
            new Vector4(-0.0370f, 0.0485f, -0.0494f, 0.0120f),
            new Vector4(0.0400f, 0.0553f, -0.0383f, 0.0125f),
            new Vector4(0.0031f, 0.0250f, -0.0437f, 0.0144f),
            new Vector4(-0.0157f, 0.0678f, -0.0453f, 0.0058f),
            new Vector4(0.0209f, 0.0702f, -0.0406f, 0.0048f),
            new Vector4(-0.0617f, 0.0202f, -0.0528f, 0.0067f),
            new Vector4(0.0610f, 0.0192f, -0.0351f, 0.0072f)
        };

        private float nextCheck;
        private bool isOpened;

        protected override float OnHit(Vector2 point)
        {
            if (!isOpened) Food.SpeedScale = SurfaceSpeed;
            return 1f;
        }

        public override void Tick()
        {
            if (isOpened || !Food.IsInfected || Time.time < nextCheck) return;
            nextCheck = Time.time + CheckInterval;
            if (!Food.TryGetComponent(out KTH_FoodModel model)) return;
            foreach (Vector4 hole in Holes)
            {
                Vector2 center = model.ModelToWorld(hole);
                if (!Owner.Network.TryFindGrabPoint(center, hole.w * model.ModelScale, out _)) continue;

                isOpened = true;
                Food.SpeedScale = 1f;
                Food.Rush(RushSpeed);
                Food.Infect(center);
                Owner.ShowTriggered(center, FoodTraits_JCY.SporeColor);
                return;
            }
        }
    }

    /// <summary>고기: 얼어 있어서 거의 안 번진다. 가까이에 다 썩은 음식이 많을수록 녹아서 빨라진다.</summary>
    public class MeatTrait_JCY : FoodTrait_JCY
    {
        private const float FrozenSpeed = 0.2f;
        private const float SpeedPerNeighbour = 0.7f;
        private const float Reach = 6f;
        private const int NeighboursToThaw = 3; // 이만큼 있으면 성에가 다 사라진다
        private const float CheckInterval = 0.5f;

        private static readonly Color Frost = new Color(0.62f, 0.82f, 1f);

        private float nextCheck;
        private float thaw;

        public override void Tick()
        {
            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + CheckInterval;
                int neighbours = Owner.CountRotten(Bounds.center, Reach);
                Food.SpeedScale = FrozenSpeed + SpeedPerNeighbour * neighbours;
                thaw = Mathf.Clamp01((float)neighbours / NeighboursToThaw);
            }
            var renderer = Food.GetComponent<SpriteRenderer>();
            Color target = Color.Lerp(Frost, Color.white, thaw);
            renderer.color = Vector4.MoveTowards(renderer.color, target, Time.deltaTime * 0.5f);
        }

        public override void End()
        {
            if (Food != null) Food.GetComponent<SpriteRenderer>().color = Color.white;
        }
    }

    /// <summary>수박: 서로 떨어진 세 곳을 뚫으면 물이 빠지고 속이 썩는다. 뚫을 때마다 수분을 얻는다.</summary>
    public class WatermelonTrait_JCY : FoodTrait_JCY
    {
        private const int HolesToDrain = 3;
        private const float HoleSpacing = 0.7f;
        private const float FullSpeed = 0.3f;    // 물이 빠지기 전의 속도
        private const float RushSpeed = 2.5f;
        private const float MoisturePerHole = 5f;

        private readonly List<Vector2> holes = new List<Vector2>();

        protected override float OnHit(Vector2 point)
        {
            if (holes.Count >= HolesToDrain) return 1f;
            if (holes.Exists(hole => Vector2.Distance(hole, point) < HoleSpacing))
            {
                Owner.ShowBlocked(point); // 물살에 밀려난다
                return 0f;
            }

            holes.Add(point);
            Owner.GiveMoisture(MoisturePerHole);
            Owner.ShowTriggered(point, FoodTraits_JCY.WaterColor);
            MyceliumSound_JCY.Play(MyceliumSfx_JCY.Leak);
            Food.SpeedScale = FullSpeed;
            if (holes.Count == HolesToDrain) Food.Rush(RushSpeed);
            return 1f;
        }
    }

    /// <summary>김치: 유산균이 감염을 천천히 되돌린다. 짧은 시간에 네 번 맞히면 무너진다.</summary>
    public class KimchiTrait_JCY : FoodTrait_JCY
    {
        private const int HitsToCollapse = 4;
        private const float HitWindow = 10f;
        private const float RecoverDelay = 2.5f;  // 맞은 뒤 이만큼은 정상으로 번진다
        private const float RecoverSpeed = 0.1f;  // 1초에 줄어드는 감염 반지름
        private const float RushSpeed = 2.5f;

        private readonly List<float> hits = new List<float>();
        private bool isCollapsed;

        protected override float OnHit(Vector2 point)
        {
            if (isCollapsed) return 1f;
            hits.RemoveAll(time => Time.time - time > HitWindow);
            hits.Add(Time.time);
            Food.SpeedScale = 1f;
            if (hits.Count < HitsToCollapse) return 1f;

            isCollapsed = true;
            Food.Rush(RushSpeed);
            Owner.ShowTriggered(Bounds.center, FoodTraits_JCY.JuiceColor);
            return 1f;
        }

        public override void Tick()
        {
            if (isCollapsed || !Food.IsInfected || hits.Count == 0 || Time.time - hits[hits.Count - 1] < RecoverDelay) return;
            Food.SpeedScale = 0f;
            Food.Recover(RecoverSpeed * Time.deltaTime);
        }
    }
}
