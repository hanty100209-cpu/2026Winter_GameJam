using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 다음 날로 넘어가는 연출. 노드 창 가운데의 캐릭터만 남기고 검은 화면이 동그랗게 닫힌 뒤,
/// 캐릭터가 냉장고의 시작 자리로 옮겨 가고 "-Day 2-"가 뜨면서 화면이 밝아진다. 게임이 멈춰 있어도 움직인다.
/// </summary>
public class JunDayTransition : MonoBehaviour
{
    [SerializeField] private Canvas canvas;
    [SerializeField] private Image black;
    [Tooltip("노드 창에 있던 떨리지 않는 캐릭터")]
    [SerializeField] private Image still;
    [Tooltip("냉장고에 있는 것과 같은 꿈틀거리는 캐릭터")]
    [SerializeField] private Image wiggle;
    [SerializeField] private Text title;

    [Header("시간 (초)")]
    [Tooltip("원이 캐릭터 크기까지 줄어드는 시간")]
    [SerializeField, Min(0.01f)] private float closeTime = 0.8f;
    [Tooltip("캐릭터를 담은 채 잠깐 멈추는 시간")]
    [SerializeField, Min(0f)] private float holdTime = 0.2f;
    [Tooltip("원이 마저 닫히는 시간")]
    [SerializeField, Min(0.01f)] private float shutTime = 0.2f;
    [Tooltip("캐릭터가 시작 자리로 옮겨 가는 시간")]
    [SerializeField, Min(0.01f)] private float moveTime = 0.55f;
    [Tooltip("검은 화면이 걷히는 시간")]
    [SerializeField, Min(0.01f)] private float openTime = 0.5f;
    [Tooltip("오늘을 다시 시작할 때 화면이 서서히 어두워지는 시간")]
    [SerializeField, Min(0.01f)] private float darkenTime = 0.8f;
    [Tooltip("날짜가 떠 있는 시간")]
    [SerializeField, Min(0f)] private float titleTime = 1f;
    [SerializeField, Min(0.01f)] private float titleFadeTime = 0.35f;

    private static readonly int CenterId = Shader.PropertyToID("_Center");
    private static readonly int RadiusId = Shader.PropertyToID("_Radius");
    private readonly Vector3[] corners = new Vector3[4];
    private Material iris;

    private void Awake()
    {
        iris = new Material(black.material);
        black.material = iris;
        canvas.enabled = false;
    }

    private void OnDestroy() => Destroy(iris);

    /// <summary>노드 창의 캐릭터를 화면 가운데로 데려오며 원을 닫는다. 끝나면 화면은 검고 캐릭터만 보인다.</summary>
    public IEnumerator Close(KTH_AugmentPanel panel)
    {
        canvas.enabled = true;
        SetAlpha(black, 1f);
        SetAlpha(wiggle, 0f);
        SetAlpha(title, 0f);
        bool hasCharacter = panel.isActiveAndEnabled;
        SetAlpha(still, hasCharacter ? 1f : 0f);
        if (!hasCharacter) // 창이 이미 닫혔으면 이어 줄 캐릭터가 없다
        {
            Place(still, new Vector2(Screen.width, Screen.height) * 0.5f, Screen.height * 0.2f);
            iris.SetFloat(RadiusId, 0f);
            yield break;
        }

        panel.PrepareLeave();
        float widest = new Vector2(Screen.width, Screen.height).magnitude;
        float small = 0f;
        yield return Run(closeTime, t =>
        {
            panel.CenterCharacter(DOVirtual.EasedValue(0f, 1f, Mathf.Clamp01(t * 1.6f), Ease.InOutCubic));
            float size = Follow(panel.Character);
            small = size * 0.62f;
            iris.SetFloat(RadiusId, Mathf.Lerp(widest * 0.6f, small, DOVirtual.EasedValue(0f, 1f, t, Ease.OutCubic)));
        });
        yield return Run(holdTime, _ => { });
        yield return Run(shutTime, t => iris.SetFloat(RadiusId, small * (1f - t * t)));
        iris.SetFloat(RadiusId, 0f);
    }

    /// <summary>캐릭터를 냉장고 속 자리로 옮기고, 날짜를 띄우며 화면을 밝힌다.</summary>
    public IEnumerator Open(int day, JunVirus virus, Camera view)
    {
        Vector2 from = still.rectTransform.position;
        float fromSize = still.rectTransform.rect.width * canvas.scaleFactor;
        float alpha = still.color.a;
        yield return Run(moveTime, t =>
        {
            float amount = DOVirtual.EasedValue(0f, 1f, t, Ease.InOutCubic);
            GetPlace(virus, view, out Vector2 to, out float toSize);
            Vector2 position = Vector2.Lerp(from, to, amount);
            float size = Mathf.Lerp(fromSize, toSize, amount);
            Place(still, position, size);
            Place(wiggle, position, size);
            SetAlpha(wiggle, Mathf.Clamp01(t * 3f));
            SetAlpha(still, alpha * Mathf.Clamp01(2f - t * 3f));
        });

        yield return Reveal(day, openTime, t =>
        {
            GetPlace(virus, view, out Vector2 position, out float size);
            Place(wiggle, position, size);
            SetAlpha(wiggle, Mathf.Clamp01((1f - t) * 4f)); // 다 밝아질 때 냉장고 속 캐릭터가 이어받는다
        });
    }

    /// <summary>캐릭터 없이 화면 전체를 서서히 어둡게 한다. 끝나면 화면은 완전히 검다.</summary>
    public IEnumerator Darken()
    {
        iris.SetFloat(RadiusId, 0f);
        SetAlpha(black, 0f);
        SetAlpha(still, 0f);
        SetAlpha(wiggle, 0f);
        SetAlpha(title, 0f);
        canvas.enabled = true;
        yield return Run(darkenTime, t => SetAlpha(black, Mathf.SmoothStep(0f, 1f, t)));
    }

    /// <summary>Darken으로 어두워진 화면에 날짜를 띄우며 서서히 밝힌다.</summary>
    public IEnumerator Brighten(int day) => Reveal(day, darkenTime, _ => { });

    // 날짜를 띄우며 검은 화면을 걷고, 잠시 뒤 날짜도 지운다.
    private IEnumerator Reveal(int day, float duration, System.Action<float> step)
    {
        // 마지막 날이 정해져 있으면 "-Day 2/40-"처럼 기한도 작게 보여 준다.
        int lastDay = JunBalance.Current.day.lastDay;
        string limit = lastDay > 0 ? $"<size={title.fontSize / 2}>/{lastDay}</size>" : "";
        title.text = $"-Day {day}{limit}-";
        yield return Run(duration, t =>
        {
            step(t);
            SetAlpha(black, 1f - t);
            SetAlpha(title, Mathf.Clamp01(t * 3f));
            title.rectTransform.localScale = Vector3.one * DOVirtual.EasedValue(1.35f, 1f, t, Ease.OutCubic);
        });
        yield return Run(titleTime, _ => { });
        yield return Run(titleFadeTime, t => SetAlpha(title, 1f - t));
        canvas.enabled = false;
    }

    private static void GetPlace(JunVirus virus, Camera view, out Vector2 position, out float size)
    {
        Vector3 center = virus.transform.position;
        position = view.WorldToScreenPoint(center);
        size = view.WorldToScreenPoint(center + Vector3.right * virus.Size).x - position.x;
    }

    /// <summary>노드 창의 캐릭터와 같은 자리, 같은 크기로 맞추고 구멍도 따라가게 한다. 크기를 돌려준다.</summary>
    private float Follow(RectTransform character)
    {
        character.GetWorldCorners(corners); // 화면에 바로 그리는 캔버스라 월드 좌표가 곧 픽셀이다
        Vector2 center = (corners[0] + corners[2]) * 0.5f;
        float size = corners[2].x - corners[0].x;
        Place(still, center, size);
        iris.SetVector(CenterId, center);
        return size;
    }

    private void Place(Image image, Vector2 position, float size)
    {
        image.rectTransform.position = position;
        image.rectTransform.sizeDelta = Vector2.one * (size / canvas.scaleFactor);
    }

    private static void SetAlpha(Graphic graphic, float alpha)
    {
        Color color = graphic.color;
        color.a = alpha;
        graphic.color = color;
    }

    // 냉장고를 되돌리는 순간 끊겨도 연출이 건너뛰지 않게 한 프레임의 시간을 제한한다.
    private static IEnumerator Run(float duration, System.Action<float> step)
    {
        for (float time = 0f; time < duration; time += Mathf.Min(Time.unscaledDeltaTime, 0.04f))
        {
            step(time / duration);
            yield return null;
        }
        step(1f);
    }
}
