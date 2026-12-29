using UnityEngine;

/// <summary>균사의 마디. 플레이어가 잡아당길 수 있다.</summary>
public class KTH_MyceliumNode
{
    public Vector2 Position { get; }

    public KTH_MyceliumNode(Vector2 position) => Position = position;
}
