using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 음식이 놓인 자세. 음식마다 실제로 안정되게 놓이는 방향을 몇 가지 정해 두고, 게임을 시작할 때 하나를 무작위로 고른다.
/// 모델과 콜라이더, 테두리 빛과 섬광이 쓰는 스프라이트 모양이 모두 같은 자세로 바뀐다.
/// </summary>
[DisallowMultipleComponent, RequireComponent(typeof(KTH_FoodModel), typeof(PolygonCollider2D))]
[DefaultExecutionOrder(-900)] // 음식 배치가 콜라이더의 크기를 재기 전에 정한다.
public class KTH_FoodPose : MonoBehaviour
{
    [System.Serializable]
    public class Pose
    {
        [Tooltip("모델의 위치, 회전, 크기 (음식 기준)")]
        public Vector3 position;
        public Quaternion rotation = Quaternion.identity;
        public Vector3 scale = Vector3.one;
        [Tooltip("모델을 감싸는 상자 (음식 기준)")]
        public Vector3 center;
        public Vector3 size;
        [Tooltip("정면에서 본 테두리. 콜라이더가 된다")]
        public Vector2[] outline;
    }

    [SerializeField] private Pose[] poses;
    // 고른 자세의 번호. 다음 날 음식을 다시 채울 때 복제본이 원본과 같은 자세로 놓이도록 저장한다.
    [SerializeField, HideInInspector] private int chosen = -1;

    private const float PixelsPerUnit = 64f;
    private static readonly Dictionary<(string, int), Sprite> shapes = new Dictionary<(string, int), Sprite>();

    private void Awake()
    {
        if (poses == null || poses.Length == 0) return;
        if (chosen < 0) chosen = Random.Range(0, poses.Length);
        Apply(poses[chosen], chosen);
    }

    /// <summary>모델과 콜라이더, 스프라이트 모양을 이 자세로 바꾼다. key는 같은 음식 안에서 자세마다 달라야 한다.</summary>
    internal void Apply(Pose pose, int key)
    {
        GetComponent<PolygonCollider2D>().SetPath(0, pose.outline);
        GetComponent<KTH_FoodModel>().Place(pose);
        GetComponent<SpriteRenderer>().sprite = GetShape(pose, key);
    }

    // 스프라이트는 화면에 그려지지 않고 테두리 빛과 섬광이 모양만 읽는다. 같은 음식의 같은 자세는 한 장을 함께 쓴다.
    private Sprite GetShape(Pose pose, int poseKey)
    {
        var key = (GetComponent<KTH_Food>().FoodId, poseKey);
        if (shapes.TryGetValue(key, out Sprite shape) && shape != null) return shape;
        shape = CreateShape(pose);
        shapes[key] = shape;
        return shape;
    }

    private static Sprite CreateShape(Pose pose)
    {
        int width = Mathf.CeilToInt(pose.size.x * PixelsPerUnit) + 2;
        int height = Mathf.CeilToInt(pose.size.y * PixelsPerUnit) + 2;
        var pixels = new Color32[width * height];
        var crossings = new List<float>();
        for (int y = 0; y < height; y++)
        {
            // 테두리가 이 줄과 만나는 곳을 찾아 두 개씩 짝지어 그 사이를 채운다.
            float lineY = (y + 0.5f - height * 0.5f) / PixelsPerUnit + pose.center.y;
            crossings.Clear();
            for (int i = 0; i < pose.outline.Length; i++)
            {
                Vector2 a = pose.outline[i], b = pose.outline[(i + 1) % pose.outline.Length];
                if (a.y > lineY != b.y > lineY) crossings.Add(a.x + (lineY - a.y) / (b.y - a.y) * (b.x - a.x));
            }
            crossings.Sort();
            for (int i = 0; i + 1 < crossings.Count; i += 2)
            {
                int from = Mathf.Max(0, Mathf.RoundToInt((crossings[i] - pose.center.x) * PixelsPerUnit + width * 0.5f));
                int to = Mathf.Min(width, Mathf.RoundToInt((crossings[i + 1] - pose.center.x) * PixelsPerUnit + width * 0.5f));
                for (int x = from; x < to; x++) pixels[y * width + x] = Color.white;
            }
        }

        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "Food Shape",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply();
        var pivot = new Vector2(0.5f - pose.center.x * PixelsPerUnit / width, 0.5f - pose.center.y * PixelsPerUnit / height);
        return Sprite.Create(texture, new Rect(0f, 0f, width, height), pivot, PixelsPerUnit, 0, SpriteMeshType.FullRect);
    }
}
