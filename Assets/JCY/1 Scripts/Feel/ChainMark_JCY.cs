using UnityEngine;

namespace JCY
{
    /// <summary>
    /// 음식이 썩거나 포자가 터진 자리에 "N연쇄"가 도트 글자로 톡 떠오른다. 연쇄가 길수록 커지고 색이 바뀌며, 10연쇄마다 고리와 가루가 퍼진다.
    /// 보이기만 하고 게임 규칙에는 영향이 없다. GameFeel_JCY가 자동으로 붙인다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BurstEffect_JCY))]
    public class ChainMark_JCY : MonoBehaviour
    {
        private class Mark
        {
            public SpriteRenderer renderer;
            public Texture2D texture;
            public Vector2 position;
            public Color color;
            public float size;
            public float age = float.PositiveInfinity;
        }

        [Tooltip("이 연쇄부터 글자가 뜬다.")]
        [SerializeField, Min(1)] private int from = 3;
        [Tooltip("글자 높이. 화면 높이에 대한 비율이라 확대하거나 축소해도 크기가 같다.")]
        [SerializeField, Range(0.01f, 0.1f)] private float height = 0.038f;
        [Tooltip("글자가 떠 있는 시간(초).")]
        [SerializeField, Min(0.1f)] private float duration = 0.9f;
        [SerializeField] private Color color = Color.white;
        [Tooltip("10연쇄부터의 색.")]
        [SerializeField] private Color highColor = new Color32(0xbd, 0xf2, 0x75, 0xff);
        [Tooltip("20연쇄부터의 색.")]
        [SerializeField] private Color topColor = new Color(1f, 0.84f, 0.2f); // 위쪽 줄의 영양 숫자와 같은 색

        private const int Milestone = 10;
        private const int MaxShown = 999;
        private const int SortingOrder = 20;  // 가루(16)와 선(18)보다 위, 냉장고에 들어오는 손(30)보다 아래
        private const float Interval = 0.12f; // 한꺼번에 많이 터질 때 글자가 화면을 덮지 않게 한다
        private const float LongInterval = 0.35f;
        private const float PopTime = 0.2f;
        private const float FadeTime = 0.25f;
        private const int Width = 216, Height = 41;
        private const int Baseline = 5;         // 그림 아래에서 글자 밑까지
        private const int WordDot = 3;          // 한글 도트 한 칸
        private const int DigitWide = 5, DigitTall = 4; // 숫자 도트 한 칸. 세로의 마지막 한 줄은 비워 가로줄 무늬를 만든다
        private const int DigitGap = 5, WordGap = 8;

        private static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        private static readonly Color32 White = new Color32(255, 255, 255, 255);
        private static readonly Color32 Shadow = new Color32(0x0b, 0x11, 0x14, 0xc0);

        private readonly Mark[] marks = new Mark[6];
        private readonly Color32[] pixels = new Color32[Width * Height];
        private BurstEffect_JCY effect;
        private JunChain chain;
        private Camera view;
        private int next;
        private float nextTime;

        private void Start()
        {
            effect = GetComponent<BurstEffect_JCY>();
            view = Camera.main;
            if (TryGetComponent(out chain)) chain.Bumped += OnBumped;
        }

        private void OnDestroy()
        {
            if (chain != null) chain.Bumped -= OnBumped;
            foreach (Mark mark in marks)
            {
                if (mark == null) continue;
                if (mark.renderer != null)
                {
                    Destroy(mark.renderer.sprite);
                    Destroy(mark.renderer.gameObject);
                }
                Destroy(mark.texture);
            }
        }

        private void OnBumped(Vector2 position, int count)
        {
            if (count < from || view == null) return;
            bool isMilestone = count % Milestone == 0;
            if (!isMilestone && Time.unscaledTime < nextTime) return;
            nextTime = Time.unscaledTime + (count < Milestone ? Interval : LongInterval);

            // 새 숫자만 또렷이 보이도록 먼저 뜬 글자는 바로 흐려진다.
            foreach (Mark other in marks)
            {
                if (other != null) other.age = Mathf.Max(other.age, duration - FadeTime);
            }

            Mark mark = marks[next] ??= CreateMark();
            next = (next + 1) % marks.Length;
            Write(mark.texture, Mathf.Min(count, MaxShown).ToString());
            mark.position = position;
            mark.color = count >= Milestone * 2 ? topColor : count >= Milestone ? highColor : color;
            mark.size = 1f + Mathf.Min(count, 40) * 0.015f;
            mark.age = 0f;
            Animate(mark);

            if (!isMilestone) return;
            float power = Mathf.Min(count / Milestone, 4);
            effect.Ring(position, 0.9f + 0.25f * power, 0.45f, new Color(mark.color.r, mark.color.g, mark.color.b, 0.7f));
            effect.Puff(position, 10 + Mathf.RoundToInt(4f * power), 2.5f, 0.2f, mark.color);
        }

        // 카메라가 움직인 뒤에 크기를 맞춘다. 음식이 터지며 잠깐 느려져도 글자는 제 속도로 움직인다.
        private void LateUpdate()
        {
            if (view == null || Time.timeScale == 0f) return;
            float deltaTime = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            foreach (Mark mark in marks)
            {
                if (mark == null || !mark.renderer.enabled) continue;
                mark.age += deltaTime;
                Animate(mark);
            }
        }

        private void Animate(Mark mark)
        {
            mark.renderer.enabled = mark.age < duration;
            if (!mark.renderer.enabled) return;

            Vector3 position = effect.ToWorld(mark.position);
            float depth = Vector3.Dot(position - view.transform.position, view.transform.forward);
            float screen = view.orthographic ? view.orthographicSize * 2f : 2f * depth * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float unit = screen * height; // 글자 한 줄의 높이

            float rise = 1f - Mathf.Pow(1f - mark.age / duration, 3f);
            float pop = mark.age < PopTime ? 1f + 0.5f * (1f - mark.age / PopTime) : 1f; // 크게 나타나 제 크기로 줄어든다
            Transform target = mark.renderer.transform;
            target.position = position + Vector3.up * (unit * (0.8f + 1.3f * rise));
            target.localScale = Vector3.one * (unit * mark.size * pop);

            Color shown = mark.age < 0.05f ? Color.white : mark.color;
            shown.a = Mathf.Clamp01((duration - mark.age) / FadeTime);
            mark.renderer.color = shown;
        }

        private Mark CreateMark()
        {
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            // 그림 높이가 1유닛이 되게 해서 크기를 바로 곱한다.
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, Width, Height), new Vector2(0.5f, 0.5f), Height, 0, SpriteMeshType.FullRect);
            return new Mark { texture = texture, renderer = effect.CreateSprite("ChainMark_JCY", sprite, SortingOrder) };
        }

        // ---------- 도트 글자 ----------

        private void Write(Texture2D texture, string number)
        {
            int width = WordGap - DigitGap + Word[0].Length * WordDot;
            foreach (char digit in number) width += Digits[digit - '0'][0].Length * DigitWide + DigitGap;

            System.Array.Fill(pixels, Clear);
            int x = (Width - width) / 2;
            foreach (char digit in number)
            {
                string[] glyph = Digits[digit - '0'];
                Stamp(glyph, x, DigitWide, DigitTall, DigitTall - 1);
                x += glyph[0].Length * DigitWide + DigitGap;
            }
            Stamp(Word, x + WordGap - DigitGap, WordDot, WordDot, WordDot);
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        // 흰 글자와 아래로 살짝 진 그림자. 색은 SpriteRenderer가 입힌다. lit은 도트 한 칸에서 칠하는 세로 줄 수이다.
        private void Stamp(string[] glyph, int left, int wide, int tall, int lit)
        {
            for (int row = 0; row < glyph.Length; row++)
            {
                for (int column = 0; column < glyph[row].Length; column++)
                {
                    if (glyph[row][column] != '#') continue;
                    int x = left + column * wide, y = Baseline + (glyph.Length - 1 - row) * tall;
                    Fill(x - 1, y - 3, wide + 3, lit + 4, Shadow);
                    Fill(x, y, wide, lit, White);
                }
            }
        }

        private void Fill(int left, int bottom, int width, int height, Color32 fill)
        {
            for (int y = bottom; y < bottom + height; y++)
            {
                for (int x = left; x < left + width; x++)
                {
                    if (pixels[y * Width + x].r != White.r) pixels[y * Width + x] = fill; // 이미 칠한 글자는 그림자로 덮지 않는다
                }
            }
        }

        // 위쪽 줄(JunTopBar)의 숫자 글꼴 Sixtyfour의 도트.
        private static readonly string[][] Digits =
        {
            new[] { ".####.", "##..##", "##.###", "###.##", "##..##", "##..##", ".####." },
            new[] { "..##..", "..##..", ".###..", "..##..", "..##..", "..##..", "######" },
            new[] { ".####.", "##..##", "....##", "...##.", ".##...", "##....", "######" },
            new[] { ".####.", "##..##", "....##", "..###.", "....##", "##..##", ".####." },
            new[] { "....##.", "...###.", "..####.", "##..##.", "#######", "....##.", "....##." },
            new[] { "######", "##....", "#####.", "....##", "....##", "##..##", ".####." },
            new[] { ".####.", "##..##", "##....", "#####.", "##..##", "##..##", ".####." },
            new[] { "######", "##..##", "...##.", "..##..", "..##..", "..##..", "..##.." },
            new[] { ".####.", "##..##", "##..##", ".####.", "##..##", "##..##", ".####." },
            new[] { ".####.", "##..##", "##..##", ".#####", "....##", "##..##", ".####." }
        };

        // 위쪽 줄의 한글 글꼴 LimgulMono12를 따르되, 획이 붙어 뭉개지는 "쇄"는 사이를 벌렸다.
        private static readonly string[] Word =
        {
            "..####....##....##...##.##",
            ".##..##...##....##...##.##",
            ".##..##.####....##...##.##",
            ".##..##...##...####..##.##",
            ".##..##.####...####..#####",
            "..####....##..##..##.#####",
            "..........##....##...##.##",
            "..........##....##...##.##",
            "..##............##...##.##",
            "..##..........######.##.##",
            "..##########.........##.##"
        };
    }
}
