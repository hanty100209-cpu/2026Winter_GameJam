using System.Threading.Tasks;
using HTY.Fridge;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 냉장고 아래로 내려갈수록 화면 가장자리부터 성에가 끼게 한다. 다시 올라가면 녹는다.
/// HUD보다 뒤에 그리므로 글자와 버튼은 가리지 않는다. Main Camera에 FridgeCamera_HTY가 있는 씬에서만 동작한다.
/// </summary>
public class KTH_FrostOverlay : MonoBehaviour
{
    private const int SortingOrder = -90; // HUD보다 뒤
    private const int PatternHeight = 540; // 날이 뾰족하게 보일 만큼만 촘촘하게 둔다
    private const string ShaderName = "KTH_Frost";
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int ReachId = Shader.PropertyToID("_Reach");

    [SerializeField, ColorUsage(false)] private Color color = new Color(0.78f, 0.9f, 1f);
    [Tooltip("성에의 불투명도. 낮출수록 투명해져서 뒤가 잘 비친다. 플레이 중에 바꿔도 바로 보인다.")]
    [SerializeField, Range(0f, 1f)] private float opacity = 0.45f;
    [Tooltip("이 높이부터 성에가 끼기 시작한다 (카메라 y). 기본값은 초록 구역의 맨 위.")]
    [SerializeField] private float startY = 4.2f;
    [Tooltip("이 높이에서 maxReach만큼 다 낀다 (카메라 y).")]
    [SerializeField] private float endY = -44f;
    [Tooltip("다 꼈을 때 안쪽으로 얼마나 들어오는지. 클수록 가운데 빈 곳이 좁아진다.")]
    [SerializeField, Range(0f, 1f)] private float maxReach = 0.7f;
    [Tooltip("시점이 갑자기 옮겨졌을 때 따라가는 데 걸리는 시간 (초)")]
    [SerializeField, Min(0f)] private float smoothTime = 0.4f;

    private Camera view;
    private FridgeCamera_HTY fridgeCamera;
    private Task<Color32[]> patternTask;
    private int patternWidth;
    private Texture2D pattern;
    private Material material;
    private GameObject frost;
    private float reach;
    private float velocity;

    private void Start()
    {
        view = Camera.main;
        if (view == null || !view.TryGetComponent(out fridgeCamera))
        {
            enabled = false;
            return;
        }
        // 무늬를 만드는 데 시간이 걸려서, 시작할 때 화면이 멈추지 않게 다른 스레드에서 만든다.
        int width = patternWidth = Mathf.Max(1, Mathf.RoundToInt(PatternHeight * view.aspect));
        patternTask = Task.Run(() => KTH_FrostPattern.Create(width, PatternHeight));
    }

    private void OnDestroy()
    {
        Destroy(pattern);
        Destroy(material);
    }

    private void LateUpdate()
    {
        if (frost == null)
        {
            if (!patternTask.IsCompleted) return;
            CreateFrost(patternTask.Result);
            patternTask = null;
        }

        // 컷신이 카메라를 가져간 동안에는 냉장고 밖이므로 녹인다.
        float target = fridgeCamera.enabled ? Mathf.InverseLerp(startY, endY, view.transform.position.y) * maxReach : 0f;
        reach = Mathf.SmoothDamp(reach, target, ref velocity, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);

        bool visible = reach > 0.001f;
        frost.SetActive(visible);
        if (!visible) return;
        material.SetFloat(ReachId, reach);
        material.SetColor(ColorId, new Color(color.r, color.g, color.b, opacity));
    }

    private void CreateFrost(Color32[] pixels)
    {
        pattern = new Texture2D(patternWidth, PatternHeight, TextureFormat.RGBA32, false, true)
        {
            name = "KTH_FrostPattern",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        pattern.SetPixels32(pixels);
        pattern.Apply(false, true);
        material = new Material(Resources.Load<Shader>(ShaderName));

        var overlay = new GameObject("Frost Canvas", typeof(Canvas));
        overlay.transform.SetParent(transform, false);
        var canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;

        var image = new GameObject("Frost", typeof(RawImage)).GetComponent<RawImage>();
        image.transform.SetParent(overlay.transform, false);
        image.texture = pattern;
        image.material = material;
        image.raycastTarget = false; // 버튼과 균사 조작을 막지 않는다
        image.rectTransform.anchorMin = Vector2.zero;
        image.rectTransform.anchorMax = Vector2.one;
        image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
        frost = image.gameObject;
        frost.SetActive(false);
    }
}
