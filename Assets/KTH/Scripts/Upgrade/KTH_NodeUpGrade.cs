using System;

/// <summary>
/// 증강 노드에 들어가는 능력의 부모 클래스.
/// 상속한 클래스에 [Serializable]을 붙이면 노드 에디터의 능력 목록에 자동으로 나온다.
/// [SerializeField]로 둔 값은 노드마다 따로 저장된다.
/// </summary>
[Serializable]
public abstract class KTH_NodeUpGrade
{
    /// <summary>진화 노드는 진화할 때 한 번, 업그레이드 노드는 레벨이 오를 때마다 한 번씩 불린다.</summary>
    public abstract void Apply(KTH_MyceliumNetwork network);
}
