using UnityEngine;

/// <summary>균사가 시작하는 자리에 있는 우리 캐릭터. 꿈틀거림은 JunWiggle 머티리얼이 맡는다. DishOrder_HTY가 시작점에 만든다.</summary>
[RequireComponent(typeof(SpriteRenderer))]
public class JunVirus : MonoBehaviour
{
    [Tooltip("그림 한 변의 크기 (월드 단위). 빈 둘레까지 포함한다")]
    [SerializeField, Min(0.1f)] private float size = 2.2f;

    /// <summary>그림 한 변의 크기 (월드 단위).</summary>
    public float Size => size;

    private void Awake() => Resize();

    private void OnValidate() => Resize();

    private void Resize()
    {
        Sprite sprite = GetComponent<SpriteRenderer>().sprite;
        if (sprite != null) transform.localScale = Vector3.one * (size / sprite.bounds.size.x);
    }
}
