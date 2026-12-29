using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace JCY
{
    /// <summary>
    /// 음식의 타격감. 균사가 닿으면 번쩍이며 찌그러지고, 다 썩어 갈수록 부들부들 떨다가, 멈칫한 뒤 부풀어 터진다.
    /// 음식이 클수록 세게 터진다. 보이는 모습만 잠깐 바꾸고, 매 프레임 다른 코드가 움직이기 전에 원래대로 돌려놓는다.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-1000)]
    [RequireComponent(typeof(KTH_MyceliumNetwork), typeof(BurstEffect_JCY))]
    public class FoodPop_JCY : MonoBehaviour
    {
        private class Body
        {
            public KTH_Food food;
            public SpriteRenderer renderer;
            public SpriteRenderer flash;
            public int contacts;
            public float flashLeft;
            public float hitAge = float.PositiveInfinity;
            public float hitPower;
            public Vector2 hitDirection;
            public float popAge = -1f; // 0보다 작으면 아직 다 썩지 않았다
            public float power;
            public bool isPopped;

            // 지금 음식에 더해 둔 모습
            public bool isPosed;
            public bool isMoldMoved;
            public Vector3 offset;
            public float angle;
            public Vector2 stretch = Vector2.one;
        }

        [Header("닿을 때")]
        [Tooltip("하얗게 번쩍이는 시간(초).")]
        [SerializeField, Min(0f)] private float flashTime = 0.06f;
        [Tooltip("찌그러지는 정도. 0.14면 14%.")]
        [SerializeField, Range(0f, 0.5f)] private float squash = 0.14f;

        [Header("썩어 갈 때")]
        [Tooltip("이만큼 감염되면 떨기 시작한다. 1이 완전 감염이다.")]
        [SerializeField, Range(0f, 1f)] private float trembleStart = 0.85f;
        [Tooltip("터지기 직전에 떨리는 폭(유닛).")]
        [SerializeField, Min(0f)] private float trembleSize = 0.03f;

        [Header("터질 때")]
        [Tooltip("멈칫하는 시간(초). 큰 음식 기준이며, 작을수록 짧다. 0이면 멈추지 않는다.")]
        [SerializeField, Min(0f)] private float stopTime = 0.06f;
        [Tooltip("부푸는 시간(초).")]
        [SerializeField, Min(0.01f)] private float swellTime = 0.1f;
        [Tooltip("부푸는 정도. 0.24면 24%.")]
        [SerializeField, Range(0f, 1f)] private float swell = 0.24f;
        [Tooltip("화면 흔들림. 화면 높이에 대한 비율이다.")]
        [SerializeField, Range(0f, 0.05f)] private float shake = 0.014f;
        [SerializeField] private Color dustColor = new Color32(0xa9, 0xd9, 0x8a, 0xff);

        private const float SlowTime = 0.05f;    // 멈칫하는 동안의 시간 배율. 0은 증강 창이 쓴다
        private const float StopInterval = 0.3f; // 연쇄로 터질 때 게임이 계속 끊기지 않게 한다
        private const float HitTime = 0.35f;
        private const float HitInterval = 0.08f;
        private const float SettleTime = 0.6f;
        private const float MinPower = 0.35f;

        private static readonly int WorldToFoodId = Shader.PropertyToID("_WorldToFood"); // KTH_FoodInfection.shader

        private readonly Dictionary<KTH_Food, Body> bodies = new Dictionary<KTH_Food, Body>();
        private readonly List<KTH_Food> removed = new List<KTH_Food>();
        private readonly List<Body> popping = new List<Body>();
        private KTH_MyceliumNetwork network;
        private KTH_FoodManager foods;
        private BurstEffect_JCY effect;
        private Material flashMaterial;
        private MaterialPropertyBlock block;
        private float stopLeft;
        private float nextStopTime;
        private bool isStopped;

        /// <summary>다 썩은 음식이 부풀었다가 터지는 순간 (음식, 세기 0~1). 즙, 폭발, 소리가 여기에 맞춰 나온다.</summary>
        public static event Action<KTH_Food, float> Popped;

        // 도메인 리로드를 꺼 두었을 때 지난 플레이의 연결이 남지 않게 한다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Popped = null;

        private void Awake()
        {
            network = GetComponent<KTH_MyceliumNetwork>();
            effect = GetComponent<BurstEffect_JCY>();
            block = new MaterialPropertyBlock();
            var shader = Resources.Load<Shader>("SolidSprite_JCY");
            if (shader != null) flashMaterial = new Material(shader);
            else Debug.LogWarning("Resources에 SolidSprite_JCY 셰이더가 없어 음식이 번쩍이지 않습니다.", this);
            network.FoodTouched += OnFoodTouched;
        }

        private void Start()
        {
            foods = KTH_FoodManager.Instance;
            if (foods != null) foods.FullyInfected += OnFullyInfected;
        }

        private void OnDisable()
        {
            foreach (Body body in bodies.Values) Restore(body);
            Resume();
        }

        private void OnDestroy()
        {
            network.FoodTouched -= OnFoodTouched;
            if (foods != null) foods.FullyInfected -= OnFullyInfected;
            foreach (Body body in bodies.Values)
            {
                if (body.flash != null) Destroy(body.flash.gameObject);
            }
            Destroy(flashMaterial);
        }

        // 다른 스크립트보다 먼저 돌아서(실행 순서 -1000) 원래 모습으로 돌려놓는다.
        private void Update()
        {
            foreach (Body body in bodies.Values) Restore(body);
            if (!isStopped) return;
            stopLeft -= Time.unscaledDeltaTime;
            // 컷신은 시작할 때의 배율을 기억했다가 되돌린다. 멈춘 사이에 끝난 것으로 치면 느린 배율이 되돌아와 그대로 남으므로, 풀릴 때까지 기다린다.
            if (stopLeft <= 0f && Time.timeScale != 0f) Resume();
        }

        private void LateUpdate()
        {
            if (foods == null) return;
            foreach (KTH_Food food in foods.Foods) GetBody(food);

            float deltaTime = Time.timeScale == 0f ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            foreach (KeyValuePair<KTH_Food, Body> entry in bodies)
            {
                if (entry.Key == null) removed.Add(entry.Key);
                else Animate(entry.Value, deltaTime);
            }
            foreach (KTH_Food food in removed)
            {
                if (bodies[food].flash != null) Destroy(bodies[food].flash.gameObject);
                bodies.Remove(food);
            }
            removed.Clear();

            foreach (Body body in popping) Pop(body);
            popping.Clear();
        }

        // ---------- 계기 ----------

        private void OnFoodTouched(KTH_Food food, Vector2 point)
        {
            if (food.IsFullyInfected) return;
            Body body = GetBody(food);
            bool isInfected = body.contacts != food.ContactCount; // 음식 규칙에 막히면 닿은 횟수가 늘지 않는다
            body.contacts = food.ContactCount;
            if (body.hitAge < HitInterval) return;

            Vector2 toCenter = (Vector2)body.renderer.bounds.center - point;
            body.hitDirection = toCenter.sqrMagnitude > 0.0001f ? toCenter.normalized : Vector2.down;
            body.hitAge = 0f;
            body.hitPower = isInfected ? 1f : 0.5f;
            if (isInfected) body.flashLeft = flashTime;
        }

        private void OnFullyInfected(KTH_Food food)
        {
            Body body = GetBody(food);
            if (body.popAge >= 0f) return;
            body.popAge = 0f;
            body.power = GetPower(food);
            Stop(stopTime * body.power);
        }

        /// <summary>지금 있는 음식 중 가장 큰 것을 1로 본 세기.</summary>
        private float GetPower(KTH_Food food)
        {
            float largest = 0.01f;
            foreach (KTH_Food other in foods.Foods) largest = Mathf.Max(largest, other.Radius);
            return Mathf.Lerp(MinPower, 1f, food.Radius / largest);
        }

        private void Pop(Body body)
        {
            body.flashLeft = flashTime;
            Bounds bounds = body.renderer.bounds;
            float radius = Mathf.Min(bounds.extents.x, bounds.extents.y);
            effect.Puff(bounds.center, Mathf.RoundToInt(45f * body.power), 4.5f * body.power + 1f, radius, dustColor);
            effect.Ring(bounds.center, radius * (1.3f + 0.9f * body.power), 0.3f, Color.white);
            ScreenShake_JCY.Shake(shake * body.power * body.power, 0.12f + 0.2f * body.power);
            Popped?.Invoke(body.food, body.power);
        }

        // ---------- 멈칫 ----------

        private void Stop(float duration)
        {
            // 증강 창이 멈춰 둔 시간은 건드리지 않는다.
            if (duration <= 0f || isStopped || Time.timeScale != 1f || Time.unscaledTime < nextStopTime) return;
            isStopped = true;
            stopLeft = duration;
            nextStopTime = Time.unscaledTime + StopInterval;
            Time.timeScale = SlowTime;
        }

        private void Resume()
        {
            if (!isStopped) return;
            isStopped = false;
            if (Mathf.Approximately(Time.timeScale, SlowTime)) Time.timeScale = 1f; // 그새 증강 창이 열렸으면 그대로 둔다
        }

        // ---------- 모습 ----------

        private Body GetBody(KTH_Food food)
        {
            if (bodies.TryGetValue(food, out Body body)) return body;
            body = new Body { food = food, renderer = food.GetComponent<SpriteRenderer>(), contacts = food.ContactCount };
            bodies.Add(food, body);
            return body;
        }

        private void Animate(Body body, float deltaTime)
        {
            if (!body.food.isActiveAndEnabled)
            {
                if (body.flash != null) body.flash.enabled = false;
                return;
            }

            Vector3 offset = Vector3.zero;
            float angle = 0f;
            Vector2 stretch = Vector2.one;

            body.hitAge += deltaTime;
            if (body.hitAge < HitTime)
            {
                float wave = squash * body.hitPower * Mathf.Exp(-9f * body.hitAge) * Mathf.Cos(26f * body.hitAge);
                Vector2 local = Quaternion.Inverse(body.food.transform.rotation) * body.hitDirection;
                float x = Mathf.Abs(local.x), y = Mathf.Abs(local.y);
                stretch = new Vector2(1f - wave * (x - y * 0.5f), 1f - wave * (y - x * 0.5f)); // 맞은 쪽은 눌리고 옆은 불룩해진다
                offset = body.hitDirection * (wave * 0.35f);
            }

            if (body.popAge < 0f)
            {
                float full = foods.FullInfectionRatio;
                float tremble = Mathf.InverseLerp(full * trembleStart, full, body.food.InfectionRatio);
                if (tremble > 0f && deltaTime > 0f)
                {
                    offset += (Vector3)(Random.insideUnitCircle * (trembleSize * Mathf.Lerp(0.2f, 1f, tremble)));
                    angle = Random.Range(-1.6f, 1.6f) * tremble;
                }
            }
            else if (body.popAge < stopTime + swellTime + SettleTime)
            {
                body.popAge += deltaTime;
                stretch *= GetPopScale(body);
                if (!body.isPopped && body.popAge >= stopTime * body.power + swellTime)
                {
                    body.isPopped = true;
                    popping.Add(body); // 터지면서 다른 음식을 건드릴 수 있으므로 다 돈 뒤에 터뜨린다
                }
            }

            if (offset != Vector3.zero || angle != 0f || stretch != Vector2.one) Pose(body, offset, angle, stretch);
            else if (body.isMoldMoved) MoveMold(body);
            ShowFlash(body, deltaTime);
        }

        private float GetPopScale(Body body)
        {
            float hold = stopTime * body.power;
            float size = swell * body.power;
            if (body.popAge < hold) return 1f - size * 0.25f; // 터지기 전에 움찔 움츠린다
            float growing = (body.popAge - hold) / swellTime;
            if (growing < 1f) return 1f + size * Mathf.Lerp(-0.25f, 1f, growing * growing);
            float settling = body.popAge - hold - swellTime;
            return 1f + size * Mathf.Exp(-7f * settling) * Mathf.Cos(24f * settling);
        }

        private void Pose(Body body, Vector3 offset, float angle, Vector2 stretch)
        {
            body.isPosed = body.isMoldMoved = true;
            body.offset = offset;
            body.angle = angle;
            body.stretch = stretch;

            Transform target = body.food.transform;
            target.position += offset;
            target.rotation *= Quaternion.Euler(0f, 0f, angle);
            Vector3 scale = target.localScale;
            target.localScale = new Vector3(scale.x * stretch.x, scale.y * stretch.y, scale.z);
            MoveMold(body);
        }

        private static void Restore(Body body)
        {
            if (!body.isPosed) return;
            body.isPosed = false;
            if (body.food == null) return;

            Transform target = body.food.transform;
            Vector3 scale = target.localScale;
            target.localScale = new Vector3(scale.x / body.stretch.x, scale.y / body.stretch.y, scale.z);
            target.rotation *= Quaternion.Euler(0f, 0f, -body.angle);
            target.position -= body.offset;
            body.stretch = Vector2.one;
        }

        /// <summary>곰팡이 무늬가 음식과 함께 찌그러지고 떨리게 한다.</summary>
        private void MoveMold(Body body)
        {
            Transform target = body.food.transform;
            Vector2 stretch = body.isPosed ? body.stretch : Vector2.one;
            if (!body.isPosed) body.isMoldMoved = false;
            body.renderer.GetPropertyBlock(block);
            block.SetMatrix(WorldToFoodId, Matrix4x4.TRS(target.position, target.rotation, new Vector3(stretch.x, stretch.y, 1f)).inverse);
            body.renderer.SetPropertyBlock(block);
        }

        private void ShowFlash(Body body, float deltaTime)
        {
            if (flashMaterial == null) return;
            if (body.flashLeft <= 0f)
            {
                if (body.flash != null) body.flash.enabled = false;
                return;
            }
            body.flashLeft -= deltaTime;

            if (body.flash == null)
            {
                body.flash = effect.CreateSprite("FoodFlash_JCY", null, 0);
                body.flash.sharedMaterial = flashMaterial;
                body.flash.color = new Color(1f, 1f, 1f, 0.85f);
            }
            SpriteRenderer source = body.renderer;
            body.flash.enabled = source.enabled;
            body.flash.sprite = source.sprite;
            body.flash.flipX = source.flipX;
            body.flash.flipY = source.flipY;
            body.flash.sortingLayerID = source.sortingLayerID;
            body.flash.sortingOrder = source.sortingOrder + 1;
            body.flash.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            body.flash.transform.localScale = source.transform.lossyScale;
        }
    }
}
