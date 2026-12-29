using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>증강 창의 노드 영역을 휠로 확대하고, 왼쪽이나 오른쪽 버튼을 누른 채 끌어서 이동한다.</summary>
public class KTH_AugmentPanZoom : MonoBehaviour, IBeginDragHandler, IDragHandler, IScrollHandler, IPointerClickHandler
{
    [SerializeField] private RectTransform content;
    [Tooltip("창을 열었을 때의 배율. 1이면 노드가 모두 보이고, 클수록 확대된 채로 시작한다. 최소/최대 배율을 넘지 않는다"), Range(0.3f, 6f)]
    [SerializeField] private float startZoom = 1f;
    [Tooltip("노드가 모두 보이는 크기를 1로 봤을 때 가장 작은 배율"), Range(0.3f, 1f)]
    [SerializeField] private float minZoom = 0.7f;
    [Tooltip("노드가 모두 보이는 크기를 1로 봤을 때 가장 큰 배율"), Range(1f, 6f)]
    [SerializeField] private float maxZoom = 3f;
    [Tooltip("휠 한 칸에 커지는 비율"), Range(0.05f, 0.5f)]
    [SerializeField] private float zoomStep = 0.15f;
    [Tooltip("확대가 따라오는 시간"), Range(0f, 0.5f)]
    [SerializeField] private float zoomDuration = 0.15f;

    [Tooltip("노드가 아주 많아져도 창을 열 때는 이보다 작게 보이지 않는다. 다 보려면 휠로 줄인다"), Range(0.1f, 1f)]
    [SerializeField] private float smallestStart = 0.45f;

    private const float MaxFit = 1.25f; // 노드가 몇 개 없을 때도 이보다 크게 보이지는 않는다
    private Vector2 boundsMin, boundsMax; // 확대하기 전 노드들이 놓인 범위
    private float fitScale = 1f;
    private float targetScale = 1f;
    private Vector2 targetPosition;
    private bool isFocused; // 연출이 화면을 움직이는 동안에는 조작을 받지 않는다

    /// <summary>노드가 없는 빈 곳을 눌렀을 때.</summary>
    public event Action BackgroundClicked;

    private void OnDisable()
    {
        content.DOKill();
        isFocused = false; // 다음 날로 넘어가는 연출은 화면을 잡은 채로 창을 닫으므로, 다시 열 때 조작이 막혀 있지 않게 푼다
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && !eventData.dragging) BackgroundClicked?.Invoke();
    }

    /// <summary>노드 범위의 가운데를 시작 배율(startZoom)로 보여 주도록 되돌린다.</summary>
    public void Fit(Vector2 min, Vector2 max)
    {
        boundsMin = min;
        boundsMax = max;
        Vector2 treeSize = max - min;
        Vector2 space = ((RectTransform)transform).rect.size;
        fitScale = Mathf.Max(0.01f, Mathf.Min(MaxFit, space.x / treeSize.x, space.y / treeSize.y));
        targetScale = Mathf.Max(smallestStart, fitScale * Mathf.Clamp(startZoom, minZoom, maxZoom));
        MoveNow(-(min + max) * 0.5f * targetScale);
    }

    /// <summary>
    /// 새로 드러난 범위까지 끌어서 볼 수 있게 넓히고, 그곳이 화면 밖이면 보일 만큼만 돌아갈 위치를 옮긴다.
    /// 연출로 다가가 있는 동안 부르면 화면이 튀지 않는다. keepView면 화면은 그대로 두고 범위만 넓힌다.
    /// </summary>
    public void Include(Vector2 min, Vector2 max, bool keepView)
    {
        boundsMin = Vector2.Min(boundsMin, min);
        boundsMax = Vector2.Max(boundsMax, max);
        if (keepView) return;
        Vector2 half = ((RectTransform)transform).rect.size * 0.5f;
        Vector2 low = targetPosition + min * targetScale + half;  // 화면 왼쪽 아래 끝에서부터의 거리. 음수면 넘쳤다
        Vector2 high = half - (targetPosition + max * targetScale);
        targetPosition += new Vector2(Overflow(low.x, high.x), Overflow(low.y, high.y));
    }

    private static float Overflow(float low, float high)
    {
        if (low < 0f && high < 0f) return (high - low) * 0.5f; // 양쪽 다 넘치면 가운데로
        return low < 0f ? -low : Mathf.Min(0f, high);
    }

    /// <summary>
    /// 연출용으로 잠깐 point(노드 좌표)에 다가간다. amount가 0이면 원래 위치로 돌아가 조작을 다시 받고,
    /// 1이면 point가 화면 가운데에서 zoom배로 보인다.
    /// </summary>
    public void SetFocus(Vector2 point, float zoom, float amount)
    {
        content.DOKill();
        isFocused = amount != 0f;
        float scale = targetScale * Mathf.Pow(zoom, amount);
        Vector2 onScreen = (targetPosition + point * targetScale) * (1f - amount); // 화면 가운데에서 point까지의 거리
        content.localScale = Vector3.one * scale;
        content.anchoredPosition = isFocused ? onScreen - point * scale : targetPosition;
    }

    /// <summary>
    /// 연출용으로 노드 좌표의 원점을 화면 한가운데로 옮긴다. 노드 영역은 HUD를 피해 치우쳐 있어서 영역의 가운데와 다르다.
    /// </summary>
    public void MoveToScreenCenter(float amount)
    {
        var area = (RectTransform)transform;
        // 화면에 바로 그리는 캔버스라 월드 좌표가 곧 픽셀이다.
        Vector2 center = (Vector2)area.InverseTransformPoint(new Vector2(Screen.width, Screen.height) * 0.5f) - area.rect.center;
        SetFocus(-center / targetScale, 1f, amount);
    }

    private bool CanDrag(PointerEventData eventData) => !isFocused && eventData.button != PointerEventData.InputButton.Middle;

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (!CanDrag(eventData)) return;
        // 확대가 따라오는 중이었다면 지금 보이는 상태에서 끌기 시작한다.
        targetScale = content.localScale.x;
        MoveNow(content.anchoredPosition);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!CanDrag(eventData)) return;
        float canvasScale = GetComponentInParent<Canvas>().rootCanvas.scaleFactor;
        MoveNow(targetPosition + eventData.delta / canvasScale);
    }

    public void OnScroll(PointerEventData eventData)
    {
        if (isFocused) return;
        float ticks = eventData.currentInputModule.ConvertPointerEventScrollDeltaToTicks(eventData.scrollDelta).y;
        if (Mathf.Approximately(ticks, 0f)) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, eventData.position,
                eventData.enterEventCamera, out Vector2 pointer)) return;

        float scale = Mathf.Clamp(targetScale * Mathf.Pow(1f + zoomStep, ticks), fitScale * minZoom, fitScale * maxZoom);
        // 마우스가 가리키는 곳이 제자리에 있도록 위치도 같이 옮긴다.
        targetPosition = ClampPosition(pointer - (pointer - targetPosition) * (scale / targetScale), scale);
        targetScale = scale;

        content.DOKill();
        content.DOScale(targetScale, zoomDuration).SetEase(Ease.OutQuad).SetUpdate(true);
        content.DOAnchorPos(targetPosition, zoomDuration).SetEase(Ease.OutQuad).SetUpdate(true);
    }

    private void MoveNow(Vector2 position)
    {
        content.DOKill();
        targetPosition = ClampPosition(position, targetScale);
        content.localScale = Vector3.one * targetScale;
        content.anchoredPosition = targetPosition;
    }

    /// <summary>노드들을 화면 밖으로 잃어버리지 않도록, 화면 가운데가 항상 노드 범위 안에 있게 한다.</summary>
    private Vector2 ClampPosition(Vector2 position, float scale)
    {
        Vector2 center = -position / scale;
        center = Vector2.Max(boundsMin, Vector2.Min(boundsMax, center));
        return -center * scale;
    }
}
