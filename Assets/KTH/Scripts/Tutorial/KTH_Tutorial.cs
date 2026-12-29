using System;
using System.Collections;
using JCY;
using HTY.Hud;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 처음 플레이할 때 균사 시작점 옆의 말풍선으로 조작을 알려 준다.
/// 보여 주는 동안에는 하루가 끝나지 않고, 다 말하면 균사와 음식을 처음으로 돌려 1일차를 제대로 시작한다.
/// 저장된 값(SaveData_JCY.TutorialDone)이 true면 아무것도 하지 않고, 끝까지 보면 true로 저장한다.
/// 다시 보려면 게임 설정의 '처음부터 다시'나 '새로하기'를 누르거나, 이 컴포넌트의 우클릭 메뉴에서 '튜토리얼 다시 보기'를 고른다.
/// </summary>
[DefaultExecutionOrder(100)] // 카메라가 움직인 뒤에 말풍선 자리를 맞춘다
public class KTH_Tutorial : MonoBehaviour
{
    private enum Until
    {
        [InspectorName("시간이 지나면")] Time,
        [InspectorName("균사를 쏘면")] Shoot,
        [InspectorName("음식에 닿으면")] TouchFood,
        [InspectorName("아무 조작이나 하면")] AnyInput
    }

    [Serializable]
    private class Line
    {
        [TextArea(1, 3)] public string text;
        [Tooltip("언제 다음 말로 넘어가는지")]
        public Until until;
        [Tooltip("'시간이 지나면'일 때 보여 주는 시간 (초)")]
        [Min(0f)] public float seconds = 3.5f;
    }

    [SerializeField] private KTH_MyceliumNetwork network;
    [SerializeField] private DishOrder_HTY order;
    [Tooltip("켜고 끌 말풍선 캔버스. HUD처럼 화면에 바로 그려서 배경 필터에 뭉개지지 않는다")]
    [SerializeField] private GameObject bubble;
    [Tooltip("균사 시작점을 따라다니는 자리. 말풍선 그림은 모두 이 안에 있다")]
    [SerializeField] private RectTransform follow;
    [Tooltip("시작점에서 말풍선까지 띄우는 거리. 캐릭터를 가리지 않게 한다")]
    [SerializeField] private Vector2 bubbleOffset = new Vector2(62f, 20f);
    [SerializeField] private Text label;
    [Tooltip("말과 말 사이에 말풍선이 꺼져 있는 시간 (초)")]
    [SerializeField, Min(0f)] private float gap = 0.25f;
    [SerializeField] private Line[] lines =
    {
        new Line { text = "나는 팡팡이!!", seconds = 1.8f },
        new Line { text = "배 안의 사람들을\n전부 죽일 거야!", seconds = 2.3f },
        new Line { text = "날 잡고 쭉 당겼다 놔 봐!", until = Until.Shoot },
        new Line { text = "균사를 또 당겨서\n음식까지 가자!", until = Until.TouchFood },
        new Line { text = "썩어라 썩어!\n다 썩히면 영양이 생겨.", seconds = 2.8f },
        new Line { text = "빛나는 건 꼭 썩혀!\n먹은 사람이 죽거든.", seconds = 2.8f },
        new Line { text = "수분이 마르기 전에\n최대한 썩혀버리자!!", until = Until.AnyInput }
    };

    private const float InputDelay = 0.5f; // 하던 조작에 바로 넘어가지 않게, 말이 나오고 이만큼은 기다린다 (초)

    private Camera view;
    private bool hasShot, hasTouchedFood;

    private void Awake()
    {
        bubble.SetActive(false);
        view = Camera.main;
        if (SaveData_JCY.TutorialDone) enabled = false;
    }

    private void OnEnable()
    {
        network.Shot += OnShot;
        network.FoodTouched += OnFoodTouched;
    }

    private void OnDisable()
    {
        network.Shot -= OnShot;
        network.FoodTouched -= OnFoodTouched;
    }

    // Awake에서 꺼졌으면 불리지 않는다.
    private IEnumerator Start()
    {
        network.Day.IsHeld = true;
        foreach (Line line in lines)
        {
            float shown = 0f;
            while (!IsDone(line, shown))
            {
                // 첫 주문이 정해져서 쏠 수 있게 될 때까지 기다린다.
                bool canShow = network.Day.CanShoot || network.Day.IsShootingBlocked;
                if (canShow)
                {
                    // 아무 조작이나 기다리는 동안에는 균사를 더 이을 수 없다.
                    if (line.until == Until.AnyInput) network.Day.IsShootingBlocked = true;
                    label.text = line.text;
                    shown += Time.deltaTime;
                }
                bubble.SetActive(canShow);
                yield return null;
            }
            bubble.SetActive(false);
            yield return new WaitForSeconds(gap);
        }
        SaveData_JCY.TutorialDone = true;
        order.RestartDay();
        while (order.IsRestarting) yield return null;
        network.Day.IsShootingBlocked = false;
        network.Day.IsHeld = false;
        enabled = false;
    }

    private void LateUpdate()
    {
        if (bubble.activeSelf) follow.position = (Vector2)view.WorldToScreenPoint(transform.position) + bubbleOffset * follow.lossyScale.x;
    }

    // 말이 나오기 전에 이미 해낸 행동이면 그 말은 건너뛴다.
    private bool IsDone(Line line, float shown) => line.until switch
    {
        Until.Shoot => hasShot,
        Until.TouchFood => hasTouchedFood,
        Until.AnyInput => shown >= InputDelay && HasAnyInput(),
        _ => shown >= line.seconds
    };

    // 키, 마우스 버튼, 휠 중 아무거나. 설정 같은 UI를 누른 것과 일시정지 중의 조작은 뺀다.
    private static bool HasAnyInput()
    {
        if (Time.timeScale == 0f) return false;
        if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) return true;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return false;
        if (Pointer.current != null && Pointer.current.press.wasPressedThisFrame) return true;
        Mouse mouse = Mouse.current;
        return mouse != null && (mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame
            || mouse.scroll.ReadValue().y != 0f);
    }

    private void OnShot(Vector2 point) => hasShot = true;

    private void OnFoodTouched(KTH_Food food, Vector2 point) => hasTouchedFood = true;

    [ContextMenu("튜토리얼 다시 보기 (다음 플레이부터)")]
    private void Replay() => SaveData_JCY.TutorialDone = false;
}
