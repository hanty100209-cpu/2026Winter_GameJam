using UnityEngine;

/// <summary>균사의 마디. 플레이어가 잡아당길 수 있고, 마디마다 스스로 더 뻗을 확률을 가진다.</summary>
public class KTH_MyceliumNode
{
    public Vector2 Position { get; }

    /// <summary>이 마디에서 균사가 앞으로 더 나아갈 확률 (0~1).</summary>
    public float ContinueChance { get; }

    public KTH_MyceliumNode(Vector2 position, float continueChance)
    {
        Position = position;
        ContinueChance = continueChance;
    }
}
