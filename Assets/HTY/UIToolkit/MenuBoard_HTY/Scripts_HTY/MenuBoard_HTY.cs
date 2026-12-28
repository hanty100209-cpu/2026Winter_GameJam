using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace HTY.Hud
{
    /// <summary>
    /// 메뉴판. 재료를 누르면 레시피 북이 그 재료 쪽으로 열리고, 책을 닫으면 보던 메뉴로 돌아온다.
    /// 레시피 북에 아직 등록되지 않은 재료는 ???로 보이고 눌리지 않는다.
    /// </summary>
    [RequireComponent(typeof(FoodBook_HTY))]
    public class MenuBoard_HTY : MonoBehaviour
    {
        const string HiddenClass = "hidden";
        const int MaxIngredients = 4;
        const float CornerSize = 92f; // 모서리 장식이 가장자리를 따라 덮는 길이
        const float NeededHeight = 770f; // 메뉴판이 위아래 여백까지 화면에 들어오는 데 필요한 높이

        static readonly Color Gold = new Color32(0xcd, 0xa6, 0x5c, 0xff);
        static readonly Color GoldLight = new Color32(0xf3, 0xdc, 0xa2, 0xff);
        static readonly Color GoldDark = new Color32(0x8d, 0x68, 0x30, 0xff);

        static readonly Color GoldDim = new Color32(0x7a, 0x5e, 0x34, 0xff);
        static readonly Color Edge = new Color32(0x3a, 0x26, 0x12, 0xff);

        [SerializeField] MenuList_HTY menuList;

        FoodBook_HTY book;
        VisualElement root, backdrop, card, image, ingredients;
        Label nameLabel, descriptionLabel, pageLabel;
        Button prevButton, nextButton;
        int page;
        bool returnFromBook;

        public bool IsOpen => root != null && !backdrop.ClassListContains(HiddenClass);

        /// <summary>메뉴판을 열고 그 요리를 펼친다.</summary>
        public void Open(string dishId)
        {
            int index = menuList.dishes.FindIndex(dish => dish != null && dish.Id == dishId);
            if (index >= 0) page = index;
            else Debug.LogWarning($"메뉴판에 요리 '{dishId}'가 없습니다.", this);
            Open();
        }

        public void Open()
        {
            Refresh();
            backdrop.RemoveFromClassList(HiddenClass);
        }

        public void Close() => backdrop.AddToClassList(HiddenClass);

        void OnEnable()
        {
            book = GetComponent<FoodBook_HTY>();
            root = GetComponent<UIDocument>().rootVisualElement;
            backdrop = root.Q("menu-backdrop");
            card = root.Q("menu-card");
            image = root.Q("menu-image");
            ingredients = root.Q("menu-ingredients");
            nameLabel = root.Q<Label>("menu-name");
            descriptionLabel = root.Q<Label>("menu-description");
            pageLabel = root.Q<Label>("menu-page");
            prevButton = root.Q<Button>("menu-prev");
            nextButton = root.Q<Button>("menu-next");

            root.Q<Button>("menu-button").clicked += Open;
            root.Q<Button>("menu-close").clicked += Close;
            prevButton.clicked += () => Turn(-1);
            nextButton.clicked += () => Turn(1);
            backdrop.RegisterCallback<ClickEvent>(e => { if (e.target == backdrop) Close(); });
            backdrop.RegisterCallback<GeometryChangedEvent>(e => FitToScreen(e.newRect.height));
            root.Q("menu-corners").generateVisualContent += DrawCover;
            root.Q("menu-frame").generateVisualContent += DrawFrame;
            book.Closed += OnBookClosed;
            book.KnownFoodsChanged += OnKnownFoodsChanged;
        }

        void OnDisable()
        {
            book.Closed -= OnBookClosed;
            book.KnownFoodsChanged -= OnKnownFoodsChanged;
            returnFromBook = false;
            root = null;
        }

        void Turn(int step)
        {
            page += step;
            Refresh();
        }

        void OpenIngredient(string id)
        {
            returnFromBook = true;
            Close();
            book.Open(id);
        }

        void OnBookClosed()
        {
            if (!returnFromBook) return;
            returnFromBook = false;
            Open();
        }

        // 메뉴판을 보는 동안 감염이 끝난 재료도 바로 열리게 한다.
        void OnKnownFoodsChanged()
        {
            if (IsOpen) Refresh();
        }

        void Refresh()
        {
            List<DishSO_HTY> dishes = menuList.dishes;
            page = Mathf.Clamp(page, 0, Mathf.Max(0, dishes.Count - 1));
            prevButton.SetEnabled(page > 0);
            nextButton.SetEnabled(page < dishes.Count - 1);
            ingredients.Clear();
            if (dishes.Count == 0) return;
            pageLabel.text = $"{page + 1} / {dishes.Count}";

            DishSO_HTY dish = dishes[page];
            nameLabel.text = dish != null ? dish.DisplayName : "";
            descriptionLabel.text = dish != null ? dish.Description : "";
            image.style.backgroundImage = new StyleBackground(dish != null ? dish.Image : null);
            if (dish == null) return;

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

        // 옆으로 긴 화면에서는 세로가 모자라므로 메뉴판을 줄인다.
        void FitToScreen(float height)
        {
            if (height > 0f) card.style.scale = new Scale(Vector2.one * Mathf.Min(1f, height / NeededHeight));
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
