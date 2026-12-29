using UnityEngine;
using UnityEngine.UI;

/// <summary>노드 창 뒤를 떠다니는 포자와 배경 무늬. 노드를 끌면 천천히 따라오고, 노드가 터지면 떠밀린다.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class JunSporeAir : MaskableGraphic
{
    private struct Mote
    {
        public Vector2 position;
        public Vector2 push;   // 떠밀리는 빠르기
        public Vector2 pushed; // 떠밀린 거리. 천천히 제자리로 돌아온다
        public float depth, phase; // depth가 클수록 가깝다
        public int size;
        public Color color;
    }

    [SerializeField, Range(0, 200)] private int count = 60;
    [SerializeField, Min(1f)] private float dot = 4f;
    [SerializeField] private Color[] colors = { new Color(0.45f, 0.9f, 0.45f), new Color(0.3f, 0.75f, 0.7f), new Color(0.8f, 0.95f, 0.6f) };
    [Tooltip("Jun/NodeBackdrop 머티리얼을 쓰는 배경")]
    [SerializeField] private Image backdrop;
    [Tooltip("이것이 움직이는 만큼 배경도 조금 움직인다")]
    [SerializeField] private RectTransform follow;

    private static readonly int TimeId = Shader.PropertyToID("_UnscaledTime");
    private static readonly int OffsetId = Shader.PropertyToID("_Offset");
    private Mote[] motes;
    private Material backdropMaterial;

    /// <summary>world 자리에서 바깥으로 떠민다.</summary>
    public void Push(Vector3 world, float strength)
    {
        if (motes == null) return;
        Vector2 source = rectTransform.InverseTransformPoint(world);
        for (int i = 0; i < motes.Length; i++)
        {
            Vector2 away = Place(motes[i]) - source;
            motes[i].push += away.normalized * (strength * (0.4f + motes[i].depth) / (1f + away.magnitude / 250f));
        }
    }

    protected override void Awake()
    {
        base.Awake();
        if (!Application.isPlaying) return;
        backdropMaterial = new Material(backdrop.material); // 머티리얼 에셋이 바뀌지 않게 복사본을 쓴다
        backdrop.material = backdropMaterial;
        motes = new Mote[count];
        for (int i = 0; i < count; i++)
        {
            float depth = Random.value;
            motes[i] = new Mote
            {
                position = new Vector2(Random.Range(-1200f, 1200f), Random.Range(-700f, 700f)),
                depth = depth,
                phase = Random.value * 6.28f,
                size = depth > 0.9f ? 4 : depth > 0.7f ? 3 : depth > 0.35f ? 2 : 1,
                color = colors[Random.Range(0, colors.Length)]
            };
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (backdropMaterial != null) Destroy(backdropMaterial); // UI는 편집 중에도 불리는데, 그때는 만든 복사본이 없다
    }

    private void Update()
    {
        if (motes == null) return;
        float delta = Mathf.Min(Time.unscaledDeltaTime, 0.05f), time = Time.unscaledTime;
        for (int i = 0; i < motes.Length; i++)
        {
            ref Mote mote = ref motes[i];
            var drift = new Vector2(Mathf.Sin(time * 0.35f + mote.phase) * 14f, 7f + Mathf.Sin(time * 0.6f + mote.phase * 2f) * 8f);
            mote.push *= Mathf.Exp(-2.5f * delta);
            mote.pushed = (mote.pushed + mote.push * delta) * Mathf.Exp(-0.6f * delta);
            mote.position += drift * ((0.4f + mote.depth) * delta);
        }
        backdropMaterial.SetFloat(TimeId, time);
        backdropMaterial.SetVector(OffsetId, follow.anchoredPosition * 0.12f);
        SetVerticesDirty();
    }

    // 화면 밖으로 나가면 반대쪽에서 다시 들어온다.
    private Vector2 Place(Mote mote)
    {
        Rect area = rectTransform.rect;
        Vector2 moved = mote.position + mote.pushed + follow.anchoredPosition * (0.12f + mote.depth * 0.25f);
        float width = area.width + 80f, height = area.height + 80f;
        return new Vector2(Mathf.Repeat(moved.x + width * 0.5f, width) - width * 0.5f, Mathf.Repeat(moved.y + height * 0.5f, height) - height * 0.5f);
    }

    protected override void OnPopulateMesh(VertexHelper helper)
    {
        helper.Clear();
        if (motes == null) return;
        foreach (Mote mote in motes)
        {
            Vector2 place = Place(mote);
            float twinkle = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 0.9f + mote.phase * 3f);
            float alpha = Mathf.Lerp(0.1f, 0.3f, mote.depth) * twinkle;
            if (mote.size > 1) JunDots.Light(helper, place, mote.size * dot * 2.6f, JunDots.Fade(mote.color, alpha * 0.3f));
            JunDots.Spore(helper, place, mote.size, dot, JunDots.Fade(mote.color, alpha));
        }
    }
}
