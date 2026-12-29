using UnityEngine;

namespace JCY
{
    /// <summary>
    /// 정해진 범위를 돌아다니다가 음식(RatFood_JCY)이 있으면 달려가서 먹는 쥐.
    /// 범위는 플레이를 시작할 때의 위치가 중심이다. 쥐를 선택하면 Scene 창에 범위가 보인다.
    /// On Screen Plane을 켜면 균사 씬에서 위에서 내려다본 모습으로 화면을 돌아다니며 KTH_Food를 먹는다.
    /// KTH_InfectableNpc가 함께 붙어 있고 감염됐으면, 음식을 먹어 치우는 대신 다 썩을 때까지 감염시킨다.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class Rat_JCY : MonoBehaviour
    {
        private enum State { Rest, Wander, Chase, Eat }

        [Tooltip("균사 씬처럼 2D인 곳에서 켠다. 바닥 대신 화면(XY) 위를 다니고, 벽을 피하고, KTH_Food도 먹는다.")]
        [SerializeField] private bool onScreenPlane;

        [Header("돌아다니기")]
        [Tooltip("돌아다니는 범위. x는 좌우, y는 앞뒤(2D에서는 위아래) 길이이다. 돌 때 꼬리가 벽을 뚫지 않게 칸보다 작게 잡는다.")]
        [SerializeField] private Vector2 area = new Vector2(4f, 1f);
        [SerializeField, Min(0.01f)] private float walkSpeed = 0.9f;
        [SerializeField, Min(0.01f)] private float runSpeed = 2.8f;
        [Tooltip("1초에 도는 각도.")]
        [SerializeField, Min(1f)] private float turnSpeed = 360f;
        [Tooltip("멈춰서 두리번거리는 시간(초). 최소, 최대.")]
        [SerializeField] private Vector2 restTime = new Vector2(0.8f, 2.2f);

        [Header("먹기")]
        [Tooltip("이 안에 있는 음식만 먹으러 간다. x는 좌우, y는 앞뒤(2D에서는 위아래) 길이이다.")]
        [SerializeField] private Vector2 foodArea = new Vector2(7.6f, 4.6f);
        [Tooltip("한 입 먹는 데 걸리는 시간(초).")]
        [SerializeField, Min(0.05f)] private float biteInterval = 0.8f;
        [Tooltip("음식을 먹고 나서 다음 음식을 찾기까지 쉬는 시간(초). 최소, 최대.")]
        [SerializeField] private Vector2 fullTime = new Vector2(4f, 8f);

        // 크기가 1일 때 발이 미끄러지지 않는 속도. 걸음 애니메이션의 보폭에서 나온 값이다.
        private const float WalkStride = 0.34f;
        private const float RunStride = 1.27f;
        private const float MouthDistance = 0.62f; // 크기가 1일 때 몸 중심에서 입까지의 거리
        private const float ArriveDistance = 0.08f;
        private const float FadeTime = 0.15f;
        private const int WanderTries = 12;

        private static readonly int IdleId = Animator.StringToHash("Idle");
        private static readonly int WalkId = Animator.StringToHash("Walk");
        private static readonly int RunId = Animator.StringToHash("Run");
        private static readonly int EatId = Animator.StringToHash("Eat");

        private Animator animator;
        private State state;
        private RatFood_JCY food;
        private Vector3 home;
        private Vector3 target;
        private float timer;
        private float hungryTime;
        private KTH_MyceliumNetwork network; // 2D에서 벽을 확인할 때 쓴다
        private KTH_InfectableNpc infection;

        private Vector3 Up => onScreenPlane ? Vector3.back : Vector3.up;         // 등이 향하는 쪽
        private Vector3 Depth => onScreenPlane ? Vector3.up : Vector3.forward;   // 범위의 y가 뜻하는 쪽
        private float MouthReach => MouthDistance * transform.lossyScale.x;
        private bool IsInfected => infection != null && infection.IsInfected;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            home = transform.position;
            infection = GetComponent<KTH_InfectableNpc>();
            if (onScreenPlane)
            {
                network = FindFirstObjectByType<KTH_MyceliumNetwork>();
                transform.rotation = Quaternion.LookRotation(Vector3.right, Up);
                hungryTime = Time.time + Random.Range(fullTime.x, fullTime.y); // 시작하자마자 음식을 빼앗지 않는다
            }
            Rest();
        }

        private void OnDisable() => DropFood();

        private void Update()
        {
            switch (state)
            {
                case State.Rest:
                    if (TryFindFood()) break;
                    timer -= Time.deltaTime;
                    if (timer <= 0f) Wander();
                    break;

                case State.Wander:
                    if (TryFindFood()) break;
                    if (MoveTo(target, walkSpeed)) Rest();
                    break;

                case State.Chase:
                    if (food == null) Rest();
                    else if (MoveTo(target, runSpeed)) StartEating();
                    break;

                case State.Eat:
                    Eat();
                    break;
            }
        }

        private void Rest()
        {
            state = State.Rest;
            timer = Random.Range(restTime.x, restTime.y);
            Play(IdleId, 1f);
        }

        private void Wander()
        {
            if (!TryPickWanderPoint(out target))
            {
                Rest();
                return;
            }
            state = State.Wander;
            Play(WalkId, walkSpeed / (WalkStride * transform.lossyScale.x));
        }

        private bool TryPickWanderPoint(out Vector3 point)
        {
            for (int i = 0; i < WanderTries; i++)
            {
                point = home + Vector3.right * (Random.Range(-0.5f, 0.5f) * area.x) + Depth * (Random.Range(-0.5f, 0.5f) * area.y);
                if (network == null) return true;

                // 몸이 벽에 파묻히지 않게, 가는 길뿐 아니라 도착한 자리 둘레도 비어 있어야 한다.
                Vector3 beyond = point + (point - transform.position).normalized * MouthReach;
                if (IsBlocked(beyond) || Physics2D.OverlapCircle(point, MouthReach, network.Settings.WallLayers)) continue;
                return true;
            }
            point = transform.position;
            return false;
        }

        private bool IsBlocked(Vector3 point) => network != null && network.IsBlocked(transform.position, point, out _);

        // KTH 음식은 프리팹마다 붙이지 않아도, 플레이 중에 새로 생겨도 먹을 수 있게 한다.
        private static void PrepareKthFoods()
        {
            if (KTH_FoodManager.Instance == null) return;
            foreach (KTH_Food kthFood in KTH_FoodManager.Instance.Foods)
            {
                if (!kthFood.TryGetComponent(out RatFood_JCY _)) kthFood.gameObject.AddComponent<RatFood_JCY>();
            }
        }

        private bool CanEat(RatFood_JCY candidate)
        {
            return IsInFoodArea(candidate.Center) && !IsFullyRotten(candidate) && !IsBlocked(candidate.Center);
        }

        // 감염된 쥐는 이미 다 썩은 음식에는 할 일이 없다.
        private bool IsFullyRotten(RatFood_JCY meal) => IsInfected && meal.Infection != null && meal.Infection.IsFullyInfected;

        // 배가 고플 때 범위 안에서 가장 가까운 음식을 골라 달려간다.
        private bool TryFindFood()
        {
            if (Time.time < hungryTime) return false;
            if (onScreenPlane) PrepareKthFoods();

            RatFood_JCY nearest = null;
            float nearestDistance = float.MaxValue;
            foreach (RatFood_JCY candidate in RatFood_JCY.Foods)
            {
                if (!CanEat(candidate)) continue;
                float distance = (candidate.Center - transform.position).sqrMagnitude;
                if (distance >= nearestDistance || !candidate.TryReserve(this)) continue;
                if (nearest != null) nearest.Release(this);
                nearest = candidate;
                nearestDistance = distance;
            }
            if (nearest == null) return false;

            food = nearest;
            state = State.Chase;
            target = GetEatingPoint(food);
            Play(RunId, runSpeed / (RunStride * transform.lossyScale.x));
            return true;
        }

        // 입이 음식에 닿는 자리. 벽과 음식 사이에 끼지 않게 범위 가운데 쪽에서 다가간다.
        private Vector3 GetEatingPoint(RatFood_JCY meal)
        {
            Vector3 center = meal.Center;
            if (onScreenPlane)
            {
                // 벽이 없는 것을 확인한 길 위에 서도록, 지금 있는 쪽에서 곧장 다가간다.
                Vector3 away = Flatten(transform.position - center);
                away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.left;
                return new Vector3(center.x, center.y, home.z) + away * (meal.GetScreenRadius(away) + MouthReach);
            }
            float side = home.x < center.x ? -1f : 1f;
            float distance = meal.HalfWidth + MouthReach;
            return new Vector3(center.x + side * distance, home.y, center.z);
        }

        private void StartEating()
        {
            state = State.Eat;
            timer = biteInterval;
            Play(EatId, 1f);
        }

        private void Eat()
        {
            if (food == null || food.IsFinished || IsFullyRotten(food))
            {
                DropFood();
                hungryTime = Time.time + Random.Range(fullTime.x, fullTime.y);
                Rest();
                return;
            }

            // 음식이 작아져도 입이 계속 닿게 조금씩 다가간다.
            Vector3 point = GetEatingPoint(food);
            transform.position = Vector3.MoveTowards(transform.position, point, walkSpeed * Time.deltaTime);
            Turn(food.Center - transform.position);

            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer += biteInterval;
            if (IsInfected && food.Infection != null) infection.SpreadTo(food.Infection, transform.position + transform.forward * MouthReach);
            else food.Bite();
        }

        // 목적지에 닿으면 true.
        private bool MoveTo(Vector3 point, float speed)
        {
            Vector3 offset = Flatten(point - transform.position);
            float distance = offset.magnitude;
            if (distance <= ArriveDistance) return true;

            Turn(offset);
            // 몸이 덜 돌았으면 천천히 가서 옆으로 미끄러지지 않게 한다.
            float facing = Mathf.Clamp01(Vector3.Dot(transform.forward, offset / distance));
            transform.position += offset / distance * Mathf.Min(speed * facing * Time.deltaTime, distance);
            return false;
        }

        private void Turn(Vector3 direction)
        {
            direction = Flatten(direction);
            if (direction.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction, Up), turnSpeed * Time.deltaTime);
        }

        private bool IsInFoodArea(Vector3 point)
        {
            Vector3 offset = point - home;
            return Mathf.Abs(offset.x) <= foodArea.x * 0.5f && Mathf.Abs(Vector3.Dot(offset, Depth)) <= foodArea.y * 0.5f;
        }

        // 다니는 면에서 벗어난 높이 차이를 없앤다.
        private Vector3 Flatten(Vector3 offset) => Vector3.ProjectOnPlane(offset, Up);

        private void DropFood()
        {
            if (food != null) food.Release(this);
            food = null;
        }

        private void Play(int stateId, float speed)
        {
            animator.speed = speed;
            animator.CrossFadeInFixedTime(stateId, FadeTime);
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 center = Application.isPlaying ? home : transform.position;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(center, Vector3.right * area.x + Depth * area.y);
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(center, Vector3.right * foodArea.x + Depth * foodArea.y);
        }
    }
}
