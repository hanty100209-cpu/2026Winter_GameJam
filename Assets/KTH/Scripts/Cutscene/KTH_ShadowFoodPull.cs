using UnityEngine;

/// <summary>
/// 음식 하나가 선반에서 들려 사람의 몸 앞으로 옮겨지는 연출. 손은 보이지 않는다.
/// 실제 음식 오브젝트를 움직이므로 감염된 모습이 그대로 보이고, 끝나면 자리와 설정을 원래대로 되돌린다.
/// </summary>
public class KTH_ShadowFoodPull
{
    private static readonly int WorldToFoodId = Shader.PropertyToID("_WorldToFood");
    private readonly SpriteRenderer renderer;
    private readonly Transform transform;
    private readonly Vector3 position, scale;
    private readonly Quaternion rotation;
    private readonly int sortingOrder, sortingLayer;
    private readonly Color color;
    private readonly Matrix4x4 homeToFood, home;
    private readonly float halfHeight;
    private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

    public readonly float start;
    public readonly bool infected;
    public Vector3 Home => position;
    public float Size => halfHeight;

    public KTH_ShadowFoodPull(KTH_Food food, float start, int order, int layer)
    {
        this.start = start;
        infected = food.IsInfected;
        transform = food.transform;
        renderer = food.GetComponent<SpriteRenderer>();
        position = transform.position;
        rotation = transform.rotation;
        scale = transform.localScale;
        color = renderer.color;
        sortingOrder = renderer.sortingOrder;
        sortingLayer = renderer.sortingLayerID;
        home = transform.localToWorldMatrix;
        homeToFood = Matrix4x4.TRS(position, rotation, Vector3.one).inverse; // KTH_Food.WorldToFood와 같은 좌표
        halfHeight = renderer.bounds.extents.y;
        renderer.sortingLayerID = layer; // 그림자보다 위에 그려 그늘에서 스스로 드러나게 한다
        renderer.sortingOrder = order;
    }

    /// <param name="chest">음식을 가져갈 사람의 가슴 앞 (월드).</param>
    /// <param name="shadow">지금 음식이 있는 그늘의 밝기.</param>
    public void Evaluate(float t, Vector2 chest, float shadow)
    {
        if (transform == null) return;
        float u = t - start;

        // 살짝 들어 올린 다음 몸 앞으로 천천히 가져간다.
        float lift = KTH_ShadowEase.Smooth(u, 0f, 0.20f);
        float carry = KTH_ShadowEase.Smooth(u, 0.14f, KTH_ShadowTimeline.TakeTime);
        Vector3 goal = new Vector3(Mathf.Lerp(position.x, chest.x, 0.60f), Mathf.Lerp(position.y, chest.y, 0.60f), position.z);
        transform.position = Vector3.Lerp(position + Vector3.up * (halfHeight * 0.55f * lift), goal, carry);
        transform.localScale = scale * (1f + 0.25f * lift + 0.95f * carry);

        // 집어 드는 동안만 빛을 받고, 품에 들어가며 그림자에 묻힌다.
        float shade = Mathf.Lerp(shadow, 0.95f, KTH_ShadowEase.Smooth(u, -0.12f, 0.12f));
        shade = Mathf.Lerp(shade, 0.12f, KTH_ShadowEase.Smooth(u, 0.44f, 0.68f));
        float fade = 1f - KTH_ShadowEase.Smooth(u, 0.56f, KTH_ShadowTimeline.TakeTime);
        renderer.color = new Color(color.r * shade, color.g * shade, color.b * shade, color.a * fade);
        renderer.enabled = fade > 0f;

        // 음식이 움직이고 늘어나도 곰팡이 무늬가 제자리에 붙어 있게 한다.
        renderer.GetPropertyBlock(block);
        block.SetMatrix(WorldToFoodId, homeToFood * home * transform.worldToLocalMatrix);
        renderer.SetPropertyBlock(block);
    }

    /// <summary>모든 것을 원래대로 돌린다. visible이 false면 음식은 보이지 않는 채로 남는다.</summary>
    public void Restore(bool visible)
    {
        if (transform == null) return;
        transform.SetPositionAndRotation(position, rotation);
        transform.localScale = scale;
        renderer.color = color;
        renderer.sortingOrder = sortingOrder;
        renderer.sortingLayerID = sortingLayer;
        renderer.enabled = visible;
        renderer.GetPropertyBlock(block);
        block.SetMatrix(WorldToFoodId, homeToFood);
        renderer.SetPropertyBlock(block);
    }
}

/// <summary>집어 가는 모습 없이 그늘 속 제자리에서 사라지는 음식.</summary>
public class KTH_ShadowFoodVanish
{
    public const float FadeTime = 0.4f;

    private readonly SpriteRenderer renderer;
    private readonly Color color;
    private readonly float start;

    public KTH_ShadowFoodVanish(KTH_Food food, float start)
    {
        this.start = start;
        renderer = food.GetComponent<SpriteRenderer>();
        color = renderer.color;
    }

    public void Evaluate(float t)
    {
        if (renderer == null) return;
        float fade = 1f - KTH_ShadowEase.Smooth(t, start, start + FadeTime);
        renderer.color = new Color(color.r, color.g, color.b, color.a * fade);
        renderer.enabled = fade > 0f;
    }

    /// <summary>색을 되돌린다. visible이 false면 음식은 보이지 않는 채로 남는다.</summary>
    public void Restore(bool visible)
    {
        if (renderer == null) return;
        renderer.color = color;
        renderer.enabled = visible;
    }
}
