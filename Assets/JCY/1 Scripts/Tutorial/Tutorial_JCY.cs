using System.Collections;
using System.Collections.Generic;
using HTY.Hud;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace JCY
{
    /// <summary>
    /// 1일차에 조작을 하나씩 해 보게 하는 튜토리얼. 쏘기, 음식 썩히기, 노드 찍기, 메뉴 확인을 배우면 첫 주문의 시간이 흐르기 시작한다.
    /// 안내만 보여 주고 다른 조작은 막지 않는다. MainGame 씬에 들어가면 Resources의 Tutorial_JCY 프리팹이 저절로 생기므로 씬에 놓을 필요가 없다.
    /// UIDocument의 Sort Order를 HUD보다 낮게 두어, 메뉴판과 레시피 북이 안내를 덮게 한다.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class Tutorial_JCY : MonoBehaviour
    {
        private const string DoneKey = "JCY.Tutorial.Done";
        private const string HiddenClass = "hidden";
        private const int StepCount = 6;
        private const string GameSceneName = "MainGame";
        private const string PrefabName = "Tutorial_JCY";

        [Tooltip("켜면 에디터에서는 이미 끝낸 튜토리얼도 매번 다시 보여 준다. 빌드에는 영향이 없다.")]
        [SerializeField] private bool alwaysShowInEditor;
        [Tooltip("노드를 배울 때까지 수분이 이보다 적어지면 처음 양으로 다시 채운다.")]
        [SerializeField, Min(0)] private int minMoisture = 10;
        [Tooltip("마지막 안내를 보여 주는 시간(초).")]
        [SerializeField, Min(0f)] private float lastStepTime = 5f;

        [Header("강조 표시")]
        [SerializeField] private Color highlightColor = new Color32(0xec, 0xd2, 0x68, 0xff);
        [Tooltip("당기는 시범이 움직이는 거리(유닛).")]
        [SerializeField, Min(0.1f)] private float dragDistance = 1.5f;
        [Tooltip("당기는 시범 한 번에 걸리는 시간(초).")]
        [SerializeField, Min(0.1f)] private float dragTime = 1.4f;

        private DishOrder_HTY order;
        private MenuBoard_HTY menuBoard;
        private KTH_MyceliumNetwork network;
        private KTH_CurrencyManager currency;
        private KTH_AugmentPanel augmentPanel;
        private Camera view;

        private VisualElement hudRoot, marks, hintPanel;
        private Label stepLabel, titleLabel, detailLabel;

        // 플레이어가 순서보다 먼저 해 본 것도 인정하려고 처음부터 기록한다.
        private readonly HashSet<KTH_Food> touchedFoods = new HashSet<KTH_Food>();
        private bool hasShot, hasBoughtNode;
        private int startMoisture, lastNutrition;
        private bool refillMoisture;
        private bool teachesNode;
        private bool isRunning;

        // 지금 강조하는 것. 하나만 쓴다.
        private KTH_Food targetFood;
        private VisualElement targetElement;
        private bool showDrag;
        private Vector2 dragFrom, dragDirection;

        private bool IsNodePanelOpen => augmentPanel.gameObject.activeInHierarchy;

        private bool IsForced => Application.isEditor && alwaysShowInEditor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        // 씬에 있는 것들의 Awake와 Start 사이에 불리므로, 첫 주문이 시작되기 전에 멈출 수 있다.
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != GameSceneName || FindFirstObjectByType<Tutorial_JCY>() != null) return;
            SceneManager.MoveGameObjectToScene(Instantiate(Resources.Load<GameObject>(PrefabName)), scene);
        }

        private void Awake()
        {
            if (PlayerPrefs.GetInt(DoneKey, 0) == 1 && !IsForced)
            {
                gameObject.SetActive(false);
                return;
            }

            order = FindFirstObjectByType<DishOrder_HTY>();
            menuBoard = FindFirstObjectByType<MenuBoard_HTY>();
            network = FindFirstObjectByType<KTH_MyceliumNetwork>();
            currency = KTH_CurrencyManager.Instance;
            augmentPanel = FindFirstObjectByType<KTH_AugmentPanel>(FindObjectsInactive.Include);
            view = Camera.main;
            if (order == null || menuBoard == null || network == null || currency == null || augmentPanel == null || view == null)
            {
                Debug.LogError("Tutorial_JCY: 주문, 메뉴판, 균사, 재화, 노드 창, Main Camera 중 씬에 없는 것이 있어 튜토리얼을 건너뜁니다.", this);
                gameObject.SetActive(false);
                return;
            }

            // 주문은 Start에서 시작하므로 그 전에 멈춘다.
            order.OrdersPaused = true;
            order.TimerPaused = true;
            isRunning = true;
        }

        private void Start()
        {
            // 저장한 게임을 이어서 하는 사람은 이미 할 줄 안다.
            if (!IsForced && (order.Day > 1 || order.CompletedOrders > 0))
            {
                Finish();
                return;
            }

            BindUI();
            startMoisture = currency.Get(KTH_Currency.Moisture);
            lastNutrition = currency.Get(KTH_Currency.Nutrition);
            network.Shot += OnShot;
            network.FoodTouched += OnFoodTouched;
            currency.Changed += OnCurrencyChanged;
            StartCoroutine(Run());
        }

        private void OnDestroy()
        {
            if (network != null)
            {
                network.Shot -= OnShot;
                network.FoodTouched -= OnFoodTouched;
            }
            if (currency != null) currency.Changed -= OnCurrencyChanged;
        }

        private void BindUI()
        {
            hudRoot = menuBoard.GetComponent<UIDocument>().rootVisualElement;
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            root.style.unityFontDefinition = hudRoot.style.unityFontDefinition; // HUD가 고른 한글 글꼴을 같이 쓴다.
            marks = root.Q("tutorial-marks");
            hintPanel = root.Q("tutorial-hint");
            stepLabel = root.Q<Label>("tutorial-step");
            titleLabel = root.Q<Label>("tutorial-title");
            detailLabel = root.Q<Label>("tutorial-detail");
            root.Q<Button>("tutorial-skip").clicked += Finish;
            marks.generateVisualContent += DrawMarks;
        }

        private IEnumerator Run()
        {
            while (network.Nodes.Count == 0) yield return null; // 시작 마디가 생길 때까지 기다린다.
            yield return ClearNodes();
            refillMoisture = true;

            Vector2 start = network.Nodes[0].Position;
            KTH_Food nearest = FindNearestFood(start);

            if (!hasShot)
            {
                Say(1, "인간들… 모조리 죽여버리겠다", "균사를 잡고 당겼다가 놓아라. 당긴 쪽으로 뻗는다. 길게 당길수록 수분을 많이 쓴다");
                ClearTarget();
                showDrag = true;
                dragFrom = start;
                dragDirection = nearest != null ? (nearest.ClosestPoint(start) - start).normalized : Vector2.up;
                if (dragDirection == Vector2.zero) dragDirection = Vector2.up;
                while (!hasShot) yield return null;
            }

            if (FindTouchedFood() == null)
            {
                Say(2, "놈들의 음식부터 감염시켜라", "음식까지 균사를 뻗어라. 자란 균사 어디서든 이어 쏠 수 있다. 오른쪽 버튼으로 끌면 화면이 움직인다");
                ClearTarget();
                targetFood = nearest;
                while (FindTouchedFood() == null) yield return null;
            }

            if (!HasRottenFood())
            {
                Say(3, "썩어라… 속까지 전부 썩어라", "다 썩으면 영양과 수분을 빨아먹는다. 균사가 여러 번 닿을수록 빨리 썩는다");
                ClearTarget();
                while (!HasRottenFood())
                {
                    targetFood = FindTouchedFood();
                    yield return null;
                }
            }

            while (!hasBoughtNode || IsNodePanelOpen)
            {
                teachesNode = true;
                yield return null;
            }
            teachesNode = false;
            refillMoisture = false;

            // 첫 주문을 받는다. 카드를 눌러 메뉴판을 여는 것을 배우는 단계이므로 저절로 뜨지 않게 한다.
            HideHint();
            order.AutoMenuPaused = true;
            order.OrdersPaused = false;
            while (order.Current == null) yield return null;
            Say(5, "놈들이 곧 처먹을 음식이다", "주문 카드를 눌러 메뉴를 확인해라. 어떤 재료를 가져갈지 알 수 있다");
            targetElement = hudRoot.Q("order-card");
            while (!menuBoard.IsShowing) yield return null;
            while (menuBoard.IsShowing) yield return null;

            order.AutoMenuPaused = false;
            order.TimerPaused = false;
            Say(6, "한 놈도 살려두지 마라!", "시간이 끝나기 전에 주문 재료를 썩혀라. 썩은 재료를 먹은 인간은 죽는다");
            yield return new WaitForSecondsRealtime(lastStepTime);
            Finish();
        }

        // 저장한 게임 위에서 다시 볼 때도 처음 하는 것처럼 배우도록, 찍어 둔 노드를 지운다. 쓴 영양은 돌려주지 않는다.
        private IEnumerator ClearNodes()
        {
            // 저장한 노드가 되돌아오기 전에 지우면 다시 생긴다.
            var save = FindFirstObjectByType<GameSave_JCY>();
            while (save != null && !save.IsRestored) yield return null;
            augmentPanel.ResetNodes();

            // 재화를 되돌리며 영양이 줄어든 것을 노드를 찍은 것으로 세지 않는다.
            lastNutrition = currency.Get(KTH_Currency.Nutrition);
            hasBoughtNode = false;
        }

        /// <summary>끝냈거나 건너뛰었을 때. 평소처럼 주문이 이어지고 다시 나오지 않는다.</summary>
        private void Finish()
        {
            if (!isRunning) return;
            isRunning = false;
            order.OrdersPaused = false;
            order.TimerPaused = false;
            order.AutoMenuPaused = false;
            PlayerPrefs.SetInt(DoneKey, 1);
            PlayerPrefs.Save();
            gameObject.SetActive(false);
        }

        /// <summary>다음에 시작할 때 튜토리얼이 다시 나오게 한다.</summary>
        public static void ClearRecord()
        {
            PlayerPrefs.DeleteKey(DoneKey);
            PlayerPrefs.Save();
        }

        [ContextMenu("튜토리얼 끝낸 기록 지우기")]
        private void ClearDone() => ClearRecord();

        private void Update()
        {
            if (!isRunning) return;
            if (teachesNode) ShowNodeStep();
            marks.MarkDirtyRepaint();
            if (!refillMoisture) return;
            int moisture = currency.Get(KTH_Currency.Moisture);
            if (moisture < minMoisture) currency.Add(KTH_Currency.Moisture, startMoisture - moisture);
        }

        // 창이 열리면 게임 시간이 멈추므로 코루틴이 아니라 Update에서 문구를 바꾼다.
        private void ShowNodeStep()
        {
            ClearTarget();
            if (!IsNodePanelOpen)
                Say(4, "아직 약하다. 더 강해져야 한다", "오른쪽 위 노드 버튼을 눌러라. 빨아먹은 영양으로 강해진다");
            else if (!hasBoughtNode)
                Say(4, "어떤 힘으로 놈들을 죽일까", "노드를 한 번 누르면 설명이 나온다. 한 번 더 누르면 강화된다");
            else
                Say(4, "힘이 끓어오른다…!", "노드 버튼을 다시 눌러 닫아라. 영양이 모이면 언제든 더 강해질 수 있다");
            if (!IsNodePanelOpen || hasBoughtNode) targetElement = hudRoot.Q("node-button");
        }

        private void OnShot(Vector2 position) => hasShot = true;

        private void OnFoodTouched(KTH_Food food, Vector2 point) => touchedFoods.Add(food);

        // 영양은 노드를 찍을 때만 줄어든다.
        private void OnCurrencyChanged(KTH_Currency type, int value)
        {
            if (type != KTH_Currency.Nutrition) return;
            if (value < lastNutrition) hasBoughtNode = true;
            lastNutrition = value;
        }

        // 닿아도 감염되지 않는 음식이 있어서 실제로 썩기 시작한 것만 찾는다.
        private KTH_Food FindTouchedFood()
        {
            KTH_Food best = null;
            foreach (KTH_Food food in touchedFoods)
            {
                if (food == null || !food.IsInfected) continue;
                if (best == null || food.InfectionRatio > best.InfectionRatio) best = food;
            }
            return best;
        }

        private bool HasRottenFood()
        {
            foreach (KTH_Food food in touchedFoods)
            {
                if (food != null && food.IsFullyInfected) return true;
            }
            return false;
        }

        private static KTH_Food FindNearestFood(Vector2 position)
        {
            KTH_Food nearest = null;
            float best = float.MaxValue;
            foreach (KTH_Food food in FindObjectsByType<KTH_Food>(FindObjectsSortMode.None))
            {
                float distance = (food.ClosestPoint(position) - position).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                nearest = food;
            }
            return nearest;
        }

        private void Say(int step, string title, string detail)
        {
            stepLabel.text = $"{step} / {StepCount}";
            titleLabel.text = title;
            detailLabel.text = detail;
            hintPanel.RemoveFromClassList(HiddenClass);
        }

        private void HideHint()
        {
            ClearTarget();
            hintPanel.AddToClassList(HiddenClass);
        }

        private void ClearTarget()
        {
            targetFood = null;
            targetElement = null;
            showDrag = false;
        }

        // 노드 창이 열리면 게임 시간이 멈추므로 멈추지 않는 시간으로 움직인다.
        private void DrawMarks(MeshGenerationContext context)
        {
            Painter2D painter = context.painter2D;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
            painter.lineWidth = 4f;
            painter.strokeColor = new Color(highlightColor.r, highlightColor.g, highlightColor.b, Mathf.Lerp(0.45f, 1f, pulse));

            if (targetElement != null)
            {
                Rect rect = marks.WorldToLocal(targetElement.worldBound);
                if (!(rect.width > 0f)) return; // 화면에 없으면 크기가 없다.
                float gap = Mathf.Lerp(5f, 10f, pulse);
                StrokeRect(painter, new Rect(rect.x - gap, rect.y - gap, rect.width + gap * 2f, rect.height + gap * 2f));
            }
            else if (IsNodePanelOpen)
            {
                return; // 창 뒤에 있는 음식과 균사는 강조하지 않는다.
            }
            else if (targetFood != null)
            {
                Vector2 center = targetFood.transform.position;
                DrawCircle(painter, center, targetFood.Radius + Mathf.Lerp(0.1f, 0.25f, pulse));
            }
            else if (showDrag)
            {
                DrawDrag(painter);
            }
        }

        // 균사를 누르고, 당기고, 놓는 모습을 되풀이한다.
        private void DrawDrag(Painter2D painter)
        {
            DrawCircle(painter, dragFrom, 0.35f);

            float progress = Mathf.Repeat(Time.unscaledTime / dragTime, 1f);
            float pull = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.7f, progress));
            float alpha = 1f - Mathf.InverseLerp(0.85f, 1f, progress);
            Vector2 from = ToPanel(dragFrom);
            Vector2 to = ToPanel(dragFrom + dragDirection * (dragDistance * pull));

            var color = new Color(highlightColor.r, highlightColor.g, highlightColor.b, alpha);
            painter.strokeColor = color;
            painter.BeginPath();
            painter.MoveTo(from);
            painter.LineTo(to);
            painter.Stroke();

            painter.fillColor = color;
            painter.BeginPath();
            painter.Arc(to, 12f, 0f, 360f);
            painter.Fill();
        }

        private void DrawCircle(Painter2D painter, Vector2 center, float radius)
        {
            Vector2 middle = ToPanel(center);
            painter.BeginPath();
            painter.Arc(middle, Vector2.Distance(middle, ToPanel(center + Vector2.right * radius)), 0f, 360f);
            painter.ClosePath();
            painter.Stroke();
        }

        private static void StrokeRect(Painter2D painter, Rect rect)
        {
            painter.BeginPath();
            painter.MoveTo(new Vector2(rect.xMin, rect.yMin));
            painter.LineTo(new Vector2(rect.xMax, rect.yMin));
            painter.LineTo(new Vector2(rect.xMax, rect.yMax));
            painter.LineTo(new Vector2(rect.xMin, rect.yMax));
            painter.ClosePath();
            painter.Stroke();
        }

        private Vector2 ToPanel(Vector2 world)
        {
            var position = new Vector3(world.x, world.y, network.transform.position.z);
            Vector2 point = view.WorldToViewportPoint(position);
            return new Vector2(point.x * marks.layout.width, (1f - point.y) * marks.layout.height); // marks는 화면 전체를 덮는다.
        }
    }
}
