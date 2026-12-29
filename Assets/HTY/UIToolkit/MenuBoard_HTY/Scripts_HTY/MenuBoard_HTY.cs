using HTY.Sound;
using UnityEngine;
using UnityEngine.UIElements;

namespace HTY.Hud
{
    /// <summary>
    /// 주문받은 요리 하나를 보여 주는 책 모양 메뉴판. Show로 띄우면 덮인 책이 위에서 떨어진 뒤 저절로 펼쳐진다.
    /// 펼친 책의 오른쪽 위 모서리를 누르면 책이 덮이고 사라진다. 그 전에는 닫히지 않는다.
    /// 재료를 누르면 레시피 북이 그 재료 쪽으로 열리고, 책을 닫으면 펼쳐진 메뉴판으로 바로 돌아온다.
    /// 레시피 북에 아직 등록되지 않은 재료는 ???로 보이고 눌리지 않는다.
    /// </summary>
    [RequireComponent(typeof(FoodBook_HTY))]
    public class MenuBoard_HTY : MonoBehaviour
    {
        enum Phase { Hidden, Dropping, Landing, Opening, Open, Folding, Leaving }

        const string HiddenClass = "hidden";
        const int MaxIngredients = 4;
        const float CornerSize = 92f; // 모서리 장식이 가장자리를 따라 덮는 길이
        const float PageWidth = 536f; // MenuBoard_HTY.uss의 .menu-book과 같아야 한다
        const float PageHeight = 730f;
        const float NeededWidth = PageWidth * 2f + 40f; // 펼친 책이 여백까지 화면에 들어오는 데 필요한 크기
        const float NeededHeight = PageHeight + 40f;
        const float DropAngle = -9f;  // 떨어지기 시작할 때 기울어진 각도
        const float Squash = 0.07f;   // 바닥에 닿을 때 눌리는 정도
        const float ShakeSize = 7f;   // 바닥에 닿을 때 화면이 흔들리는 폭
        const float MaxStep = 1f / 30f; // 씬을 여느라 길어진 프레임에 연출이 건너뛰지 않게 한다

        static readonly Color Gold = new Color32(0xcd, 0xa6, 0x5c, 0xff);
        static readonly Color GoldLight = new Color32(0xf3, 0xdc, 0xa2, 0xff);
        static readonly Color GoldDark = new Color32(0x8d, 0x68, 0x30, 0xff);

        static readonly Color GoldDim = new Color32(0x7a, 0x5e, 0x34, 0xff);
        static readonly Color Edge = new Color32(0x3a, 0x26, 0x12, 0xff);
        static readonly Color Dim = new Color(8f / 255f, 6f / 255f, 8f / 255f, 0.78f); // 뒤쪽을 덮는 어두운 색

        [Header("책 연출 시간 (초)")]
        [Tooltip("덮인 책이 화면 위에서 떨어지는 시간")]
        [SerializeField, Min(0.05f)] float dropTime = 0.35f;
        [Tooltip("바닥에 닿은 뒤 펼쳐지기까지의 시간. 이동안 눌렸다 튕긴다")]
        [SerializeField, Min(0.05f)] float landTime = 0.25f;
        [Tooltip("표지가 넘어가며 펼쳐지는 시간")]
        [SerializeField, Min(0.05f)] float openTime = 0.45f;
        [Tooltip("모서리를 눌렀을 때 책이 덮이는 시간")]
        [SerializeField, Min(0.05f)] float foldTime = 0.35f;
        [Tooltip("덮인 책이 사라지는 시간")]
        [SerializeField, Min(0.05f)] float leaveTime = 0.25f;

        [Header("책 소리 (비워 두면 소리가 나지 않는다)")]
        [SerializeField] AudioClip landSound;
        [SerializeField] AudioClip openSound;
        [SerializeField] AudioClip foldSound;

        FoodBook_HTY book;
        VisualElement root, hud, backdrop, menuBook, page, coverFront, coverInside, image, ingredients;
        Label nameLabel, descriptionLabel;
        DishSO_HTY dish;
        bool returnFromBook;

        Phase phase;
        float phaseTime; // 지금 단계가 시작된 뒤 흐른 시간

        /// <summary>다 펼쳐져서 누를 수 있을 때 true.</summary>
        public bool IsOpen => root != null && phase == Phase.Open;

        /// <summary>책이 떨어질 때부터 사라질 때까지, 그리고 메뉴판에서 연 레시피 북을 보는 동안 true.</summary>
        public bool IsShowing => phase != Phase.Hidden || returnFromBook;

        /// <summary>요리가 적힌 책을 떨어뜨려 펼친다.</summary>
        public void Show(DishSO_HTY newDish)
        {
            dish = newDish;
            Refresh();
            backdrop.RemoveFromClassList(HiddenClass);
            SetPhase(Phase.Dropping);
        }

        /// <summary>책을 덮고 치운다.</summary>
        public void Close()
        {
            if (!IsOpen) return;
            PlaySound(foldSound);
            SetPhase(Phase.Folding);
        }

        void Hide()
        {
            backdrop.AddToClassList(HiddenClass);
            SetPhase(Phase.Hidden);
        }

        void OnEnable()
        {
            book = GetComponent<FoodBook_HTY>();
            root = GetComponent<UIDocument>().rootVisualElement;
            hud = root.Q("hud");
            backdrop = root.Q("menu-backdrop");
            menuBook = root.Q("menu-book");
            page = root.Q("menu-card");
            coverFront = root.Q("menu-cover-front");
            coverInside = root.Q("menu-cover-inside");
            image = root.Q("menu-image");
            ingredients = root.Q("menu-ingredients");
            nameLabel = root.Q<Label>("menu-name");
            descriptionLabel = root.Q<Label>("menu-description");

            root.Q<Button>("menu-close").clicked += Close;
            backdrop.RegisterCallback<GeometryChangedEvent>(e => Pose());
            root.Q("menu-corners").generateVisualContent += DrawCover;
            root.Q("menu-front-corners").generateVisualContent += DrawCover;
            root.Q("menu-inside-corners").generateVisualContent += DrawCover;
            root.Q("menu-frame").generateVisualContent += DrawFrame;
            root.Q("menu-front-frame").generateVisualContent += DrawFrame;
            root.Q("menu-inside-frame").generateVisualContent += DrawFrame;
            root.Q("menu-close-glow").generateVisualContent += DrawCloseGlow;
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
            if (root == null || phase == Phase.Hidden || phase == Phase.Open) return;
            if (!(backdrop.layout.height > 0f)) return; // 방금 띄워서 아직 화면 크기를 모른다.

            phaseTime += Mathf.Min(Time.deltaTime, MaxStep);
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

        static void PlaySound(AudioClip clip)
        {
            if (clip != null) SoundManager_HTY.Instance?.PlaySfx(clip);
        }

        // 지금 단계와 시간에 맞는 책의 위치, 크기, 펼쳐진 정도를 화면에 옮긴다.
        void Pose()
        {
            float t = phase == Phase.Open || phase == Phase.Hidden ? 1f : Mathf.Clamp01(phaseTime / PhaseLength());
            float height = 0f;  // 바닥에서 떠 있는 정도. 1이면 화면 위로 벗어나 있다.
            float opened = 0f;  // 0이면 덮인 책, 1이면 다 펼친 책
            float visible = 1f;
            float squash = 0f;
            float shake = 0f;
            float dim = 1f;

            switch (phase)
            {
                case Phase.Dropping:
                    height = 1f - t * t; // 점점 빨라진다.
                    dim = t;
                    break;
                case Phase.Landing:
                    float bounce = Mathf.Cos(t * Mathf.PI * 3f) * (1f - t) * (1f - t);
                    squash = Squash * bounce;
                    shake = ShakeSize * bounce;
                    break;
                case Phase.Opening:
                    opened = Mathf.SmoothStep(0f, 1f, t);
                    break;
                case Phase.Open:
                    opened = 1f;
                    break;
                case Phase.Folding:
                    opened = 1f - Mathf.SmoothStep(0f, 1f, t);
                    break;
                case Phase.Leaving:
                    visible = dim = 1f - t;
                    break;
            }

            // 화면이 낮거나 좁으면 책을 줄인다.
            Rect screen = backdrop.layout;
            bool measured = screen.height > 0f && screen.width > 0f;
            float fit = measured ? Mathf.Min(1f, screen.height / NeededHeight, screen.width / NeededWidth) : 1f;
            float above = measured ? (screen.height + PageHeight * fit) * 0.5f + 80f : 2000f;

            // 덮인 책은 한 쪽 너비라서, 펼치는 만큼 오른쪽으로 옮겨야 책 전체가 가운데에 온다.
            menuBook.style.translate = new Translate(PageWidth * 0.5f * fit * opened, -above * height);
            menuBook.style.rotate = new Rotate(DropAngle * height);
            float size = fit * Mathf.Lerp(0.9f, 1f, visible);
            menuBook.style.scale = new Scale(new Vector2(size * (1f + squash), size * (1f - squash)));
            menuBook.style.opacity = visible;

            // 표지는 책등을 축으로 반 바퀴 돈다. 반을 넘어가면 겉면 대신 안쪽 면이 왼쪽에 보인다.
            float turn = Mathf.Cos(opened * Mathf.PI);
            Turn(coverFront, turn);
            Turn(coverInside, -turn);
            // 덮인 책이 흐려질 때 안쪽 내용이 비치지 않게 한다.
            page.style.visibility = opened > 0f ? Visibility.Visible : Visibility.Hidden;

            hud.style.translate = new Translate(0f, shake);
            Color color = Dim;
            color.a *= dim;
            backdrop.style.backgroundColor = color;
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
            foreach (IngredientSO_HTY ingredient in dish.Ingredients)
            {
                if (ingredient == null) continue;
                if (ingredients.childCount == MaxIngredients) break;
                if (book.GetFood(ingredient.Id) == null)
                    Debug.LogWarning($"요리 '{dish.DisplayName}'의 재료 '{ingredient.name}'가 레시피 북 목록(FoodList_HTY)에 없습니다.", this);
                ingredients.Add(CreateIngredient(ingredient));
            }
        }

        // 그림과 이름이 한 버튼이라 어느 쪽을 눌러도 된다.
        Button CreateIngredient(IngredientSO_HTY ingredient)
        {
            var button = new Button(() => OpenIngredient(ingredient.Id)) { focusable = false };
            button.AddToClassList("ingredient");
            bool known = book.IsInfected(ingredient.Id);
            button.SetEnabled(known);

            var photo = new VisualElement { pickingMode = PickingMode.Ignore };
            photo.AddToClassList("ingredient__photo");
            var picture = new VisualElement { pickingMode = PickingMode.Ignore };
            picture.AddToClassList("ingredient__image");
            picture.style.backgroundImage = known ? new StyleBackground(ingredient.Image) : new StyleBackground(book.UnknownImage);
            photo.Add(picture);

            var label = new Label(known ? ingredient.DisplayName : FoodBook_HTY.Unknown) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("ingredient__name");

            button.Add(photo);
            button.Add(label);
            return button;
        }

        // 속지의 금색 테두리 두 줄. 네 모서리는 안쪽으로 오목하게 파인다.
        static void DrawFrame(MeshGenerationContext context)
        {
            Rect rect = context.visualElement.contentRect;
            StrokeNotched(context.painter2D, rect, 20f, 2f, Gold);
            StrokeNotched(context.painter2D, new Rect(rect.x + 5f, rect.y + 5f, rect.width - 10f, rect.height - 10f), 20f, 1f, GoldDim);
        }

        static void StrokeNotched(Painter2D painter, Rect rect, float notch, float width, Color color)
        {
            painter.strokeColor = color;
            painter.lineWidth = width;
            painter.BeginPath();
            painter.Arc(new Vector2(rect.xMin, rect.yMin), notch, 90f, 0f, ArcDirection.CounterClockwise);
            painter.Arc(new Vector2(rect.xMax, rect.yMin), notch, 180f, 90f, ArcDirection.CounterClockwise);
            painter.Arc(new Vector2(rect.xMax, rect.yMax), notch, 270f, 180f, ArcDirection.CounterClockwise);
            painter.Arc(new Vector2(rect.xMin, rect.yMax), notch, 360f, 270f, ArcDirection.CounterClockwise);
            painter.ClosePath();
            painter.Stroke();
        }

        static void DrawCover(MeshGenerationContext context)
        {
            Rect rect = context.visualElement.contentRect;
            Painter2D painter = context.painter2D;
            DrawStitches(painter, rect, 20f);
            DrawCorner(painter, new Vector2(rect.xMin, rect.yMin), 1f, 1f);
            DrawCorner(painter, new Vector2(rect.xMax, rect.yMin), -1f, 1f);
            DrawCorner(painter, new Vector2(rect.xMin, rect.yMax), 1f, -1f);
            DrawCorner(painter, new Vector2(rect.xMax, rect.yMax), -1f, -1f);
        }

        // 마우스를 올렸을 때 누를 수 있는 모서리 장식을 밝힌다.
        static void DrawCloseGlow(MeshGenerationContext context)
        {
            Rect rect = context.visualElement.contentRect;
            Painter2D painter = context.painter2D;
            painter.fillColor = new Color(1f, 1f, 1f, 0.4f);
            painter.BeginPath();
            painter.MoveTo(new Vector2(rect.xMax - CornerSize, rect.yMin));
            painter.LineTo(new Vector2(rect.xMax - 10f, rect.yMin));
            painter.QuadraticCurveTo(new Vector2(rect.xMax, rect.yMin), new Vector2(rect.xMax, rect.yMin + 10f));
            painter.LineTo(new Vector2(rect.xMax, rect.yMin + CornerSize));
            painter.ClosePath();
            painter.Fill();
        }

        // 표지 가장자리를 따라가는 바느질 선.
        static void DrawStitches(Painter2D painter, Rect rect, float inset)
        {
            const float Step = 11f, Length = 6f;
            painter.strokeColor = GoldDim;
            painter.lineWidth = 1.5f;
            painter.BeginPath();
            for (float x = rect.xMin + CornerSize; x < rect.xMax - CornerSize; x += Step)
            {
                Line(new Vector2(x, rect.yMin + inset), new Vector2(x + Length, rect.yMin + inset));
                Line(new Vector2(x, rect.yMax - inset), new Vector2(x + Length, rect.yMax - inset));
            }
            for (float y = rect.yMin + CornerSize; y < rect.yMax - CornerSize; y += Step)
            {
                Line(new Vector2(rect.xMin + inset, y), new Vector2(rect.xMin + inset, y + Length));
                Line(new Vector2(rect.xMax - inset, y), new Vector2(rect.xMax - inset, y + Length));
            }
            painter.Stroke();

            void Line(Vector2 from, Vector2 to)
            {
                painter.MoveTo(from);
                painter.LineTo(to);
            }
        }

        // 표지 귀퉁이에 꼭 맞게 씌운 삼각형 금속. right와 down은 귀퉁이에서 안쪽으로 가는 방향(1 또는 -1)이다.
        static void DrawCorner(Painter2D painter, Vector2 corner, float right, float down)
        {
            const float Round = 10f;
            Triangle(Edge, 0f, CornerSize);
            Triangle(Gold, 1.5f, CornerSize - 2f);

            // 빛은 왼쪽 위에서 온다. 위쪽과 왼쪽 가장자리는 밝게, 아래쪽과 오른쪽은 어둡게 칠한다.
            Quad(down > 0f ? GoldLight : GoldDark, At(Round, 1.5f), At(CornerSize - 6f, 1.5f), At(CornerSize - 10f, 5f), At(Round, 5f));
            Quad(right > 0f ? GoldLight : GoldDark, At(1.5f, Round), At(1.5f, CornerSize - 6f), At(5f, CornerSize - 10f), At(5f, Round));

            // 안쪽 빗변을 따라 볼록한 띠와 새김선을 넣는다.
            Band(GoldLight, CornerSize - 6f, CornerSize - 11f);
            Band(GoldDark, CornerSize - 11f, CornerSize - 14f);
            Band(GoldDark, CornerSize - 22f, CornerSize - 23.5f);

            Dot(GoldDark, At(24f, 24f), 6f);
            Dot(GoldLight, At(24f, 24f) + new Vector2(-0.8f, -0.8f), 4.5f);
            Dot(Gold, At(24f, 24f) + new Vector2(0.4f, 0.4f), 3.6f);

            Vector2 At(float x, float y) => corner + new Vector2(x * right, y * down);

            void Triangle(Color color, float inset, float size)
            {
                painter.fillColor = color;
                painter.BeginPath();
                painter.MoveTo(At(Round, inset));
                painter.LineTo(At(size, inset));
                painter.LineTo(At(inset, size));
                painter.LineTo(At(inset, Round));
                painter.QuadraticCurveTo(At(inset, inset), At(Round, inset));
                painter.ClosePath();
                painter.Fill();
            }

            // 빗변과 나란한 띠. from과 to는 귀퉁이에서 띠의 양쪽 선이 변과 만나는 곳까지의 거리다.
            void Band(Color color, float from, float to) =>
                Quad(color, At(from - 5f, 5f), At(5f, from - 5f), At(5f, to - 5f), At(to - 5f, 5f));

            void Quad(Color color, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
            {
                painter.fillColor = color;
                painter.BeginPath();
                painter.MoveTo(a);
                painter.LineTo(b);
                painter.LineTo(c);
                painter.LineTo(d);
                painter.ClosePath();
                painter.Fill();
            }

            void Dot(Color color, Vector2 center, float radius)
            {
                painter.fillColor = color;
                painter.BeginPath();
                painter.Arc(center, radius, 0f, 360f);
                painter.Fill();
            }
        }
    }
}
