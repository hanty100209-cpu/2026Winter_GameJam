using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JCY
{
    /// <summary>
    /// 남은 승객이 줄 때 숫자 옆에 뜨는 킬 표시. 해골이 크게 나타나 한 번 탁 꽂히며 번쩍인다.
    /// 그동안 숫자는 슬롯머신처럼 굴러가다(NumberWheel_JCY) 점점 느려지며 멈춘다.
    /// 게임이 멈춰 있어도 움직인다. 위쪽 줄(JunTopBar)이 만들어 쓴다.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class KillMark_JCY : MaskableGraphic
    {
        private struct Spark
        {
            public Vector2 position, velocity;
            public float size, life, duration;
            public Color color;
        }

        private const string SpritePath = "Kill/";

        // 해골
        private const float SkullSize = 60f;     // 그림 둘레의 빈 곳까지 포함한 크기
        private const float SlamTime = 0.11f;    // 크게 나타나 꽂힐 때까지
        private const float SlamScale = 2.8f;
        private const float FlashTime = 0.16f;
        private const float HoldTime = 0.9f;     // 숫자가 멈춘 뒤 머무는 시간
        private const float FadeTime = 0.25f;

        // 꽂힐 때 퍼지는 빛
        private const float BurstTime = 0.38f;
        private const float BurstScale = SkullSize / 95f; // 해골 크기를 바꾸면 함께 커지고 작아진다
        private const int RingSegments = 40;
        private const float SparkDrag = 3.5f, SparkGravity = 900f;

        // 자리. 해골은 "남은 승객"의 "객" 바로 아래에 온다. 숫자가 길어 겹치면 숫자 바로 오른쪽으로 비켜난다
        private const float SkullOffset = 144f;  // 첫 숫자의 왼쪽 끝에서 해골 가운데까지
        private const float NumberGap = 30f;     // 숫자의 오른쪽 끝에서 해골 가운데까지의 최소 거리

        // 굴러가는 숫자의 색
        private const float RedTime = 0.3f;      // 이만큼 붉게 있다가
        private const float WhitenTime = 1.3f;   // 이만큼에 걸쳐 원래 색으로 돌아온다
        private const float DingTime = 0.35f;    // 멈추는 순간 붉게 번쩍였다가 하얘질 때까지
        private const float TickInterval = 0.04f;

        private static readonly Color Red = new Color32(0xff, 0x3b, 0x3b, 0xff);
        private static readonly Color Gold = new Color32(0xff, 0xcc, 0x59, 0xff);

        private readonly List<Spark> sparks = new List<Spark>();
        private Text number;
        private Image skull, flash;
        private bool hasLight;                   // HUD의 CRT 빛으로 그리는지
        private NumberWheel_JCY wheel;
        private Vector2 skullHome;
        private float progress;                  // 숫자가 굴러간 정도 (0~1)

        private bool isPlaying, slammed, stopped;
        private float time, stopTime;
        private float burstTime, burstPower;     // 마지막으로 터진 때와 세기
        private float nextTickTime;
        private int lastStep;

        /// <summary>number 옆에 뜨는 킬 표시를 만든다. number보다 뒤에 그려진다.</summary>
        public static KillMark_JCY Create(Text number)
        {
            var mark = new GameObject(nameof(KillMark_JCY), typeof(RectTransform)) { layer = number.gameObject.layer }.AddComponent<KillMark_JCY>();
            mark.raycastTarget = false;
            RectTransform rect = mark.rectTransform, target = number.rectTransform;
            rect.SetParent(target.parent, false);
            rect.anchorMin = target.anchorMin;
            rect.anchorMax = target.anchorMax;
            rect.sizeDelta = Vector2.zero; // 자식과 메시가 number의 anchoredPosition과 같은 좌표를 쓴다
            rect.anchoredPosition = Vector2.zero;
            rect.SetSiblingIndex(target.GetSiblingIndex());

            mark.number = number;
            mark.skull = mark.CreateImage("Skull", "KillMark_JCY");
            mark.flash = mark.CreateImage("Flash", "KillMarkFlash_JCY");
            mark.wheel = NumberWheel_JCY.Create(number, mark.transform); // 해골에 가리지 않게 맨 위에 둔다
            mark.gameObject.SetActive(false);
            return mark;
        }

        /// <summary>남은 수가 from에서 to로 줄어드는 연출을 시작한다. 앞선 연출이 남아 있으면 처음부터 다시 한다.</summary>
        public void Play(int from, int to)
        {
            sparks.Clear();
            Place(from, to);
            time = progress = nextTickTime = 0f;
            lastStep = int.MaxValue;
            burstTime = float.NegativeInfinity;
            slammed = stopped = false;
            isPlaying = true;
            gameObject.SetActive(true);
            number.enabled = false;
            Show();
        }

        /// <summary>숫자를 value(0~1)만큼 굴린다. 1이면 멈춘다.</summary>
        public void Roll(float value) => progress = Mathf.Clamp01(value);

        protected override void OnDisable()
        {
            Restore();
            isPlaying = false;
            base.OnDisable();
        }

        private void Restore()
        {
            if (number != null) number.enabled = true;
        }

        private void Place(int from, int to)
        {
            RectTransform rect = number.rectTransform;
            float digitWidth = number.cachedTextGeneratorForLayout.GetPreferredWidth("0", number.GetGenerationSettings(Vector2.zero)) / number.pixelsPerUnit;
            Vector2 leftCenter = rect.anchoredPosition + new Vector2(rect.rect.xMin, rect.rect.center.y);
            wheel.Begin(from, to, digitWidth, leftCenter);
            float numberWidth = digitWidth * from.ToString().Length;
            skullHome = leftCenter + new Vector2(Mathf.Max(SkullOffset, numberWidth + NumberGap), 0f);
        }

        private void Update()
        {
            if (!isPlaying) return;
            float delta = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            time += delta;

            if (!slammed && time >= SlamTime)
            {
                slammed = true;
                Burst(0.7f, 22);
                MyceliumSound_JCY.Play(ClickSound_JCY.Kill, 0.8f);
                ScreenShake_JCY.Shake(0.006f, 0.16f);
            }
            if (slammed && !stopped && progress >= 1f)
            {
                stopped = true;
                stopTime = time;
                MyceliumSound_JCY.Play(ClickSound_JCY.Ding, 0.7f);
            }

            MoveSparks(delta);
            if (stopped && time - stopTime >= HoldTime + FadeTime)
            {
                gameObject.SetActive(false);
                return;
            }
            Show();
        }

        private void Burst(float power, int count)
        {
            burstTime = time;
            burstPower = power;
            float size = power * BurstScale;
            for (int i = 0; i < count; i++)
            {
                float angle = (i + Random.value) * Mathf.PI * 2f / count;
                float life = Random.Range(0.3f, 0.75f);
                sparks.Add(new Spark
                {
                    position = skullHome,
                    velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) + 0.25f) * (Random.Range(250f, 760f) * size),
                    size = Random.Range(3f, 7f) * size,
                    life = life,
                    duration = life,
                    color = Color.Lerp(Red, Gold, Random.value * power)
                });
            }
        }

        private void MoveSparks(float delta)
        {
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                Spark spark = sparks[i];
                spark.life -= delta;
                if (spark.life <= 0f)
                {
                    sparks.RemoveAt(i);
                    continue;
                }
                spark.velocity *= Mathf.Exp(-SparkDrag * delta);
                spark.velocity.y -= SparkGravity * delta;
                spark.position += spark.velocity * delta;
                sparks[i] = spark;
            }
        }

        // ---- 보여 주기 ----

        private float Fade => stopped ? 1f - Mathf.Clamp01((time - stopTime - HoldTime) / FadeTime) : 1f;

        private void Show()
        {
            float fade = Fade;
            ShowSkull(fade);
            ShowNumber();
            SetVerticesDirty();
        }

        private void ShowSkull(float fade)
        {
            float since = time - burstTime;
            float scale, alpha = fade;
            if (!slammed)
            {
                float progress = time / SlamTime;
                scale = Mathf.Lerp(SlamScale, 0.85f, progress * progress);
                alpha = progress;
            }
            else
            {
                // 꽂힌 반동으로 부르르 떨다가 멈춘다.
                float spring = Mathf.Exp(-since * 13f) * Mathf.Cos(since * 38f);
                scale = 1f - 0.15f * spring;
                scale *= 1f + 0.3f * (1f - fade);
            }
            float tilt = slammed ? 12f * burstPower * Mathf.Exp(-since * 11f) * Mathf.Sin(since * 45f) : 0f;
            var rotation = Quaternion.Euler(0f, 0f, tilt);

            foreach (Image image in new[] { skull, flash })
            {
                image.rectTransform.anchoredPosition = skullHome;
                image.rectTransform.sizeDelta = Vector2.one * (SkullSize * scale); // localScale을 바꾸면 CRT 빛의 두께가 어긋난다
                image.rectTransform.localRotation = rotation;
            }
            skull.color = WithAlpha(hasLight ? Red : Color.white, alpha); // CRT 빛은 그림의 모양만 쓰므로 색을 넣어 준다
            float bright = slammed ? 1f - Mathf.Clamp01(since / FlashTime) : 1f;
            flash.color = new Color(1f, 1f, 1f, bright * alpha);
        }

        private void ShowNumber()
        {
            float white = Mathf.SmoothStep(0f, 1f, (time - RedTime) / WhitenTime);
            if (stopped)
            {
                float flash = Mathf.Clamp01((time - stopTime) / DingTime);
                white = flash * flash;
            }
            Color color = Color.Lerp(Red, number.color, white);
            int step = Mathf.CeilToInt(wheel.Show(progress, color));
            if (step >= lastStep || Time.unscaledTime < nextTickTime) return;
            // 숫자가 한 칸 넘어갈 때마다 딸깍거리고, 느려질수록 소리가 높아진다.
            if (lastStep != int.MaxValue) MyceliumSound_JCY.Play(ClickSound_JCY.Snap, 0.4f, 0.8f + 0.7f * progress);
            lastStep = step;
            nextTickTime = Time.unscaledTime + TickInterval;
        }

        // ---- 그리기 ----

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();
            if (!isPlaying || !slammed) return;
            DrawBurst(helper);
            foreach (Spark spark in sparks)
            {
                // 날아가는 쪽으로 길쭉하다.
                Vector2 tail = spark.position - spark.velocity * 0.03f;
                DrawLine(helper, tail, spark.position, 0f, spark.size, WithAlpha(spark.color, spark.life / spark.duration));
            }
        }

        // 해골의 X자 가시를 따라 뻗는 빛과 둥글게 퍼지는 고리.
        private void DrawBurst(VertexHelper helper)
        {
            float progress = (time - burstTime) / BurstTime;
            if (progress >= 1f) return;
            float left = 1f - progress, reach = 1f - left * left * left, size = burstPower * BurstScale;
            Color light = Color.Lerp(Color.white, Red, progress * 2f);

            for (int i = 0; i < 4; i++)
            {
                float angle = (45f + 90f * i) * Mathf.Deg2Rad;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                DrawLine(helper, skullHome + direction * (120f * reach * progress * size), skullHome + direction * (165f * reach * size),
                    16f * left * size, 0f, WithAlpha(light, left));
            }

            float radius = Mathf.Lerp(25f * BurstScale, 115f * size, reach), thickness = 13f * left * size;
            Color ring = WithAlpha(light, left * 0.9f);
            for (int i = 0; i < RingSegments; i++)
            {
                Vector2 from = OnCircle(i), to = OnCircle(i + 1);
                DrawQuad(helper, skullHome + from * radius, skullHome + to * radius,
                    skullHome + to * (radius + thickness), skullHome + from * (radius + thickness), ring);
            }
        }

        private static Vector2 OnCircle(int step)
        {
            float angle = step * Mathf.PI * 2f / RingSegments;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        private static Color WithAlpha(Color source, float alpha) => new Color(source.r, source.g, source.b, alpha);

        private static void DrawLine(VertexHelper helper, Vector2 from, Vector2 to, float fromWidth, float toWidth, Color quadColor)
        {
            Vector2 side = Vector2.Perpendicular((to - from).normalized) * 0.5f;
            DrawQuad(helper, from - side * fromWidth, from + side * fromWidth, to + side * toWidth, to - side * toWidth, quadColor);
        }

        private static void DrawQuad(VertexHelper helper, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 quadColor)
        {
            int first = helper.currentVertCount;
            helper.AddVert(a, quadColor, Vector4.zero);
            helper.AddVert(b, quadColor, Vector4.zero);
            helper.AddVert(c, quadColor, Vector4.zero);
            helper.AddVert(d, quadColor, Vector4.zero);
            helper.AddTriangle(first, first + 1, first + 2);
            helper.AddTriangle(first + 2, first + 3, first);
        }

        // ---- 만들기 ----

        private Image CreateImage(string objectName, string spriteName)
        {
            var image = CreateChild(objectName).AddComponent<Image>();
            image.sprite = Resources.Load<Sprite>(SpritePath + spriteName);
            image.raycastTarget = false;
            hasLight = CopyLight(number, image);
            return image;
        }

        /// <summary>from이 CRT 빛(JunCrtLight)으로 그려지면 to도 똑같이 빛나게 한다. 빛나게 했으면 true.</summary>
        public static bool CopyLight(Graphic from, Graphic to)
        {
            if (!from.TryGetComponent(out JunCrtLight _)) return false;
            to.material = from.material;
            to.gameObject.AddComponent<JunCrtLight>();
            return true;
        }

        private GameObject CreateChild(string objectName)
        {
            var child = new GameObject(objectName, typeof(RectTransform)) { layer = gameObject.layer };
            child.transform.SetParent(transform, false);
            return child;
        }
    }
}
