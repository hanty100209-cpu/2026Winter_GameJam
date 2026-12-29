using System.Collections.Generic;
using HTY.Sound;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace HTY.Hud
{
    /// <summary>
    /// 주문받은 요리 하나를 보여 주는 책 모양 메뉴판. Show로 띄우면 덮인 책이 화면 앞에서 바닥으로 떨어진 뒤 저절로 펼쳐진다.
    /// 펼친 책의 바깥이나 오른쪽 테두리를 누르면 책이 덮이고 사라진다. 그 전에는 닫히지 않는다.
    /// 재료를 누르면 레시피 북이 그 재료 쪽으로 열리고, 책을 닫으면 펼쳐진 메뉴판으로 바로 돌아온다.
    /// 레시피 북에 아직 등록되지 않은 재료는 ???로 보이고 눌리지 않는다.
    /// </summary>
    [RequireComponent(typeof(FoodBook_HTY))]
    public class MenuBoard_HTY : MonoBehaviour
    {
        enum Phase { Hidden, Dropping, Landing, Opening, Open, Folding, Leaving }

        const string HiddenClass = "hidden";
        const int MaxIngredients = 4;
        const float PageWidth = 536f; // MenuBoard_HTY.uss의 .menu-book과 같아야 한다
        const float PageHeight = 730f;
        const float NeededWidth = PageWidth * 2f + 40f; // 펼친 책이 여백까지 화면에 들어오는 데 필요한 크기
        const float NeededHeight = PageHeight + 40f;
        const float DropAngle = -9f;  // 떨어지기 시작할 때 기울어진 각도
        const float DropDepth = 0.64f; // 떨어지기 시작하는 높이. 1에 가까울수록 눈앞에서 떨어져 크게 보인다
        const float Bounce = 0.05f;   // 바닥에 닿은 뒤 튀어 오르는 정도
        const float ShakeSize = 7f;   // 바닥에 닿을 때 화면이 흔들리는 폭
        const float ShutPart = 0.45f; // 사라지는 시간 중 덮인 책이 그대로 머무는 비율
        const float MaxStep = 1f / 30f; // 씬을 여느라 길어진 프레임에 연출이 건너뛰지 않게 한다

        // 종이 메뉴판에 어울리는 명조 글꼴. 없는 컴퓨터에서는 HUD의 글꼴을 그대로 쓴다.
        static readonly string[] SerifFonts = { "Batang", "AppleMyungjo", "Noto Serif CJK KR" };
        static FontAsset serifFont;

        static readonly Color Dust = new Color32(0x9c, 0x94, 0x88, 0xff);
        static readonly Color Dim = new Color(8f / 255f, 6f / 255f, 8f / 255f, 0.78f); // 뒤쪽을 덮는 어두운 색

        [Header("책 연출 시간 (초)")]
        [Tooltip("덮인 책이 화면 앞에서 바닥까지 떨어지는 시간")]
        [SerializeField, Min(0.05f)] float dropTime = 0.45f;
        [Tooltip("바닥에 닿은 뒤 펼쳐지기까지의 시간. 이동안 살짝 튀어 오른다")]
        [SerializeField, Min(0.05f)] float landTime = 0.25f;
        [Tooltip("표지가 넘어가며 펼쳐지는 시간")]
        [SerializeField, Min(0.05f)] float openTime = 0.45f;
        [Tooltip("책 바깥이나 오른쪽 테두리를 눌렀을 때 책이 덮이는 시간")]
        [SerializeField, Min(0.05f)] float foldTime = 0.35f;
        [Tooltip("책이 다 덮인 뒤 사라지기까지의 시간")]
        [SerializeField, Min(0.05f)] float leaveTime = 0.5f;

        [Header("책 이펙트 (0이면 나오지 않는다)")]
        [Tooltip("바닥에 떨어질 때 퍼지는 먼지의 수. 덮을 때는 이보다 적게 나온다")]
        [SerializeField, Range(0, 60)] int dustCount = 30;

        [Header("책 소리 (비워 두면 소리가 나지 않는다)")]
        [SerializeField] AudioClip landSound;
        [SerializeField] AudioClip openSound;
        [Tooltip("책이 다 덮이는 순간에 난다")]
        [SerializeField] AudioClip foldSound;

        FoodBook_HTY book;
        VisualElement root, hud, backdrop, effects, menuBook, page, coverFront, coverInside, image, ingredients, notes;
        Label nameLabel, descriptionLabel;
        DishSO_HTY dish;
        bool returnFromBook;

        Phase phase;
        float phaseTime; // 지금 단계가 시작된 뒤 흐른 시간

        // 책 둘레에서 바깥으로 퍼지는 먼지 하나
        class Particle
        {
            public Vector2 position, velocity;
            public float size, age, life;
        }

        readonly List<Particle> particles = new List<Particle>();
        Rect shadowRect;     // 책이 바닥에 드리우는 그림자
        float shadowSpread;  // 그림자 가장자리가 번지는 폭. 책이 높이 있을수록 넓고 흐리다.
        float shadowAlpha;

        /// <summary>다 펼쳐져서 누를 수 있을 때 true.</summary>
        public bool IsOpen => root != null && phase == Phase.Open;

        /// <summary>책이 떨어질 때부터 사라질 때까지, 그리고 메뉴판에서 연 레시피 북을 보는 동안 true.</summary>
        public bool IsShowing => phase != Phase.Hidden || returnFromBook;

        /// <summary>요리가 적힌 책을 떨어뜨려 펼친다.</summary>
        public void Show(DishSO_HTY newDish)
        {
            dish = newDish;
            Refresh();
            particles.Clear();
            backdrop.RemoveFromClassList(HiddenClass);
            SetPhase(Phase.Dropping);
        }

        /// <summary>책을 덮고 치운다.</summary>
        public void Close()
        {
            if (!IsOpen) return;
            SetPhase(Phase.Folding);
        }

        // 왼쪽 면은 클릭을 받지 않아 뒤의 배경이 눌리므로, 책 위인지 직접 확인한다.
        void CloseFromOutside(ClickEvent click)
        {
            if (page.worldBound.Contains(click.position) || coverInside.worldBound.Contains(click.position)) return;
            Close();
        }

        void Hide()
        {
            particles.Clear();
            backdrop.AddToClassList(HiddenClass);
            SetPhase(Phase.Hidden);
        }

        void OnEnable()
        {
            book = GetComponent<FoodBook_HTY>();
            root = GetComponent<UIDocument>().rootVisualElement;
            hud = root.Q("hud");
            backdrop = root.Q("menu-backdrop");
            effects = root.Q("menu-effects");
            menuBook = root.Q("menu-book");
            page = root.Q("menu-card");
            coverFront = root.Q("menu-cover-front");
            coverInside = root.Q("menu-cover-inside");
            image = root.Q("menu-image");
            ingredients = root.Q("menu-ingredients");
            notes = root.Q("menu-notes");
            nameLabel = root.Q<Label>("menu-name");
            descriptionLabel = root.Q<Label>("menu-description");

            root.Q<Button>("menu-close").clicked += Close;
            backdrop.RegisterCallback<ClickEvent>(CloseFromOutside);
            ApplySerifFont();
            backdrop.RegisterCallback<GeometryChangedEvent>(e => Pose());
            effects.generateVisualContent += DrawEffects;
            book.Closed += OnBookClosed;
            book.KnownFoodsChanged += OnKnownFoodsChanged;
        }

        void OnDisable()
        {
            book.Closed -= OnBookClosed;
            book.KnownFoodsChanged -= OnKnownFoodsChanged;
            returnFromBook = false;
            phase = Phase.Hidden;
            root = null;
        }

        void Update()
        {
            if (root == null || phase == Phase.Hidden) return;
            if (!(backdrop.layout.height > 0f)) return; // 방금 띄워서 아직 화면 크기를 모른다.

            float step = Mathf.Min(Time.unscaledDeltaTime, MaxStep); // 책이 떠 있는 동안 게임은 멈춰 있다
            MoveParticles(step);
            if (phase == Phase.Open) return;
            phaseTime += step;
            if (phaseTime < PhaseLength()) Pose();
            else NextPhase();
        }

        float PhaseLength() => phase switch
        {
            Phase.Dropping => dropTime,
            Phase.Landing => landTime,
            Phase.Opening => openTime,
            Phase.Folding => foldTime,
            _ => leaveTime,
        };

        void NextPhase()
        {
            switch (phase)
            {
                case Phase.Dropping:
                    PlaySound(landSound);
                    Burst(dustCount, 1f);
                    SetPhase(Phase.Landing);
                    break;
                case Phase.Landing:
                    PlaySound(openSound);
                    SetPhase(Phase.Opening);
                    break;
                case Phase.Opening:
                    SetPhase(Phase.Open);
                    break;
                case Phase.Folding:
                    PlaySound(foldSound);
                    Burst(Mathf.RoundToInt(dustCount * 0.6f), 0.65f);
                    SetPhase(Phase.Leaving);
                    break;
                default:
                    Hide();
                    break;
            }
        }

        void SetPhase(Phase next)
        {
            phase = next;
            phaseTime = 0f;
            Pose();
        }

        void ApplySerifFont()
        {
            foreach (string family in SerifFonts)
            {
                if (serifFont != null) break;
                serifFont = FontAsset.CreateFontAsset(family, "Regular");
            }
            if (serifFont != null) menuBook.style.unityFontDefinition = FontDefinition.FromSDFFont(serifFont);
        }

        static void PlaySound(AudioClip clip)
        {
            if (clip != null) SoundManager_HTY.Instance?.PlaySfx(clip);
        }

        // 지금 단계와 시간에 맞는 책의 위치, 크기, 펼쳐진 정도를 화면에 옮긴다.
        void Pose()
        {
            float t = phase == Phase.Open || phase == Phase.Hidden ? 1f : Mathf.Clamp01(phaseTime / PhaseLength());
            float height = 0f;  // 바닥에서 떠 있는 정도. 1이면 화면 바로 앞에 있다.
            float opened = 0f;  // 0이면 덮인 책, 1이면 다 펼친 책
            float visible = 1f;
            float lift = 0f;    // 바닥에 닿은 뒤 튀어 오른 만큼 커지는 정도
            float shake = 0f;
            float dim = 1f;

            switch (phase)
            {
                case Phase.Dropping:
                    height = 1f - t * t; // 점점 빨라진다.
                    visible = Mathf.Clamp01(t * 4f); // 눈앞에 갑자기 나타나지 않게 한다.
                    dim = t;
                    break;
                case Phase.Landing:
                    lift = Bounce * Mathf.Sin(t * Mathf.PI) * (1f - t);
                    shake = ShakeSize * Mathf.Cos(t * Mathf.PI * 4f) * (1f - t) * (1f - t);
                    break;
                case Phase.Opening:
                    opened = Mathf.SmoothStep(0f, 1f, t);
                    break;
                case Phase.Open:
                    opened = 1f;
                    break;
                case Phase.Folding:
                    opened = 1f - t * t; // 천천히 넘어가다 탁 덮인다.
                    break;
                case Phase.Leaving:
                    float shut = Mathf.Clamp01(t / ShutPart);
                    lift = Bounce * 0.5f * Mathf.Sin(shut * Mathf.PI) * (1f - shut);
                    shake = ShakeSize * 0.4f * Mathf.Cos(shut * Mathf.PI * 4f) * (1f - shut) * (1f - shut);
                    visible = dim = 1f - Mathf.Clamp01((t - ShutPart) / (1f - ShutPart));
                    break;
            }

            // 화면이 낮거나 좁으면 책을 줄인다.
            float fit = GetFit();

            // 덮인 책은 한 쪽 너비라서, 펼치는 만큼 오른쪽으로 옮겨야 책 전체가 가운데에 온다.
            float shift = PageWidth * 0.5f * fit * opened;
            menuBook.style.translate = new Translate(shift, 0f);
            menuBook.style.rotate = new Rotate(DropAngle * height);
            // 눈에 가까울수록 크게 보인다. 사라질 때는 조금 작아진다.
            float near = 1f / (1f - DropDepth * height);
            float size = fit * near * (1f + lift) * (phase == Phase.Leaving ? Mathf.Lerp(0.94f, 1f, visible) : 1f);
            menuBook.style.scale = new Scale(Vector2.one * size);
            menuBook.style.opacity = visible;

            // 표지는 책등을 축으로 반 바퀴 돈다. 반을 넘어가면 겉면 대신 안쪽 면이 왼쪽에 보인다.
            float turn = Mathf.Cos(opened * Mathf.PI);
            Turn(coverFront, turn);
            Turn(coverInside, -turn);
            // 덮인 책이 흐려질 때 안쪽 내용이 비치지 않게 한다.
            page.style.visibility = opened > 0f ? Visibility.Visible : Visibility.Hidden;

            // 그림자는 바닥에 있으므로 책이 커 보여도 제 크기다. 넘어간 표지만큼 왼쪽으로 넓어진다.
            Vector2 center = backdrop.layout.size * 0.5f;
            float left = center.x + shift - PageWidth * fit * (0.5f + Mathf.Max(0f, -turn));
            float right = center.x + shift + PageWidth * fit * 0.5f;
            shadowRect = new Rect(left, center.y - PageHeight * fit * 0.5f, right - left, PageHeight * fit);
            shadowSpread = Mathf.Lerp(16f, 110f, height) + 200f * lift;
            shadowAlpha = 0.5f * (1f - 0.75f * height) * visible;
            effects.MarkDirtyRepaint();

            hud.style.translate = new Translate(0f, shake);
            Color color = Dim;
            color.a *= dim;
            backdrop.style.backgroundColor = color;
        }

        // 화면이 낮거나 좁으면 책을 줄인다.
        float GetFit()
        {
            Rect screen = backdrop.layout;
            if (!(screen.height > 0f) || !(screen.width > 0f)) return 1f;
            return Mathf.Min(1f, screen.height / NeededHeight, screen.width / NeededWidth);
        }

        // 덮인 책의 둘레에서 먼지가 바깥으로 퍼진다.
        void Burst(int count, float power)
        {
            float fit = GetFit();
            Vector2 center = backdrop.layout.size * 0.5f;
            Vector2 half = new Vector2(PageWidth, PageHeight) * (0.5f * fit);
            for (int i = 0; i < count; i++)
            {
                // 네 변 중 한 곳. 긴 변에서 더 자주 나온다.
                bool side = Random.value < half.y / (half.x + half.y);
                float sign = Random.value < 0.5f ? -1f : 1f;
                float along = Random.Range(-1f, 1f);
                Vector2 edge = side ? new Vector2(sign * half.x, along * half.y) : new Vector2(along * half.x, sign * half.y);
                Vector2 outward = side ? new Vector2(sign, along * 0.5f) : new Vector2(along * 0.5f, sign);
                particles.Add(new Particle
                {
                    position = center + edge * 0.97f,
                    velocity = outward.normalized * (Random.Range(160f, 520f) * power * fit),
                    size = Random.Range(16f, 34f) * Mathf.Lerp(0.7f, 1f, power) * fit,
                    life = Random.Range(0.4f, 0.75f),
                });
            }
        }

        void MoveParticles(float step)
        {
            if (particles.Count == 0) return;
            float slow = Mathf.Exp(-4.5f * step); // 빠르게 튀어나왔다가 금방 느려진다.
            foreach (Particle particle in particles)
            {
                particle.age += step;
                particle.position += particle.velocity * step;
                particle.velocity *= slow;
            }
            particles.RemoveAll(particle => particle.age >= particle.life);
            effects.MarkDirtyRepaint();
        }

        // 책 뒤에 그려지는 그림자와 먼지
        void DrawEffects(MeshGenerationContext context)
        {
            if (phase == Phase.Hidden) return;
            Painter2D painter = context.painter2D;

            // 투명한 사각형을 조금씩 줄이며 겹쳐서 가장자리를 부드럽게 한다.
            const int Layers = 8;
            painter.fillColor = new Color(0f, 0f, 0f, shadowAlpha / Layers * 1.6f);
            for (int i = 0; i < Layers; i++)
            {
                float grow = shadowSpread * (1f - (float)i / Layers);
                FillRounded(painter, new Rect(shadowRect.x - grow, shadowRect.y - grow, shadowRect.width + grow * 2f, shadowRect.height + grow * 2f), 9f + grow);
            }

            foreach (Particle particle in particles)
            {
                float age = particle.age / particle.life;
                float fade = (1f - age) * (1f - age);
                float radius = particle.size * (0.6f + age);
                FillCircle(painter, particle.position, radius, Dust, 0.09f * fade);
                FillCircle(painter, particle.position, radius * 0.72f, Dust, 0.09f * fade);
                FillCircle(painter, particle.position, radius * 0.42f, Dust, 0.09f * fade);
            }
        }

        static void FillRounded(Painter2D painter, Rect rect, float radius)
        {
            painter.BeginPath();
            painter.Arc(new Vector2(rect.xMin + radius, rect.yMin + radius), radius, 180f, 270f);
            painter.Arc(new Vector2(rect.xMax - radius, rect.yMin + radius), radius, 270f, 360f);
            painter.Arc(new Vector2(rect.xMax - radius, rect.yMax - radius), radius, 0f, 90f);
            painter.Arc(new Vector2(rect.xMin + radius, rect.yMax - radius), radius, 90f, 180f);
            painter.ClosePath();
            painter.Fill();
        }

        static void FillCircle(Painter2D painter, Vector2 center, float radius, Color color, float alpha)
        {
            color.a = alpha;
            painter.fillColor = color;
            painter.BeginPath();
            painter.Arc(center, radius, 0f, 360f);
            painter.Fill();
        }

        static void Turn(VisualElement cover, float width)
        {
            cover.style.visibility = width > 0.001f ? Visibility.Visible : Visibility.Hidden;
            cover.style.scale = new Scale(new Vector2(Mathf.Max(width, 0.001f), 1f));
        }

        void OpenIngredient(string id)
        {
            if (!IsOpen) return;
            returnFromBook = true;
            Hide(); // 레시피 북을 닫으면 돌아오므로 덮는 연출 없이 치운다.
            book.Open(id);
        }

        void OnBookClosed()
        {
            if (!returnFromBook) return;
            returnFromBook = false;
            Refresh();
            backdrop.RemoveFromClassList(HiddenClass);
            SetPhase(Phase.Open); // 이미 펼쳐 둔 책이므로 다시 떨어뜨리지 않는다.
        }

        // 메뉴판을 보는 동안 감염이 끝난 재료도 바로 열리게 한다.
        void OnKnownFoodsChanged()
        {
            if (phase != Phase.Hidden) Refresh();
        }

        void Refresh()
        {
            nameLabel.text = dish.DisplayName;
            descriptionLabel.text = dish.Description;
            image.style.backgroundImage = new StyleBackground(dish.Image);
            ingredients.Clear();
            notes.Clear();
            foreach (IngredientSO_HTY ingredient in dish.Ingredients)
            {
                if (ingredient == null) continue;
                if (ingredients.childCount == MaxIngredients) break;
                if (book.GetFood(ingredient.Id) == null)
                    Debug.LogWarning($"요리 '{dish.DisplayName}'의 재료 '{ingredient.name}'가 레시피 북 목록(FoodList_HTY)에 없습니다.", this);
                ingredients.Add(CreateIngredient(ingredient));
                notes.Add(CreateNote(ingredient));
            }
        }

        // 그림과 이름이 한 버튼이라 어느 쪽을 눌러도 된다.
        Button CreateIngredient(IngredientSO_HTY ingredient)
        {
            var button = new Button(() => OpenIngredient(ingredient.Id)) { focusable = false };
            button.AddToClassList("ingredient");
            bool known = book.IsInfected(ingredient.Id);
            button.SetEnabled(known);

            button.Add(CreatePhoto(ingredient, known));
            button.Add(CreateLabel(known ? ingredient.DisplayName : FoodBook_HTY.Unknown, "ingredient__name"));
            return button;
        }

        // 왼쪽 면의 재료 소개 한 줄. 보기만 하고 눌리지 않는다.
        VisualElement CreateNote(IngredientSO_HTY ingredient)
        {
            bool known = book.IsInfected(ingredient.Id);
            VisualElement note = CreateBox("note");
            note.EnableInClassList("note--unknown", !known);

            VisualElement title = CreateBox("note__title");
            title.Add(CreateLabel(known ? ingredient.DisplayName : FoodBook_HTY.Unknown, "note__name"));
            if (known) title.Add(CreateLabel(new string('★', ingredient.Stars), "note__stars"));

            VisualElement text = CreateBox("note__text");
            text.Add(title);
            text.Add(CreateLabel(known ? ingredient.Description : "아직 감염시키지 않은 재료입니다. 한 번 감염시키면 내용을 볼 수 있습니다.", "note__description"));

            note.Add(CreatePhoto(ingredient, known));
            note.Add(text);
            return note;
        }

        VisualElement CreatePhoto(IngredientSO_HTY ingredient, bool known)
        {
            VisualElement photo = CreateBox("ingredient__photo");
            VisualElement picture = CreateBox("ingredient__image");
            picture.style.backgroundImage = known ? new StyleBackground(ingredient.Image) : new StyleBackground(book.UnknownImage);
            photo.Add(picture);
            return photo;
        }

        static VisualElement CreateBox(string className)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.AddToClassList(className);
            return box;
        }

        static Label CreateLabel(string text, string className)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            return label;
        }
    }
}
