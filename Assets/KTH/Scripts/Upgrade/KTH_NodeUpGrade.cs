using System;

/// <summary>
/// 증강 노드에 들어가는 능력의 부모 클래스. 지금은 JunNodePower 하나로 모든 노드를 만든다.
/// 상속한 클래스에 [Serializable]을 붙이면 노드 에디터의 능력 목록에 자동으로 나온다.
/// </summary>
[Serializable]
public abstract class KTH_NodeUpGrade
{
    /// <summary>
    /// 지금 레벨만큼의 효과를 더한다. 노드가 바뀔 때마다 효과를 모두 지우고 처음부터 다시 부르므로,
    /// network.Stats.AddNodeEffect로만 더해야 한다.
    /// </summary>
    public abstract void Apply(KTH_MyceliumNetwork network, int level);

    /// <summary>설명창에 보일 글. level은 지금 레벨이다.</summary>
    public virtual string Describe(string text, int level) => text;

    /// <summary>이 레벨까지 올렸을 때 모두 얼마나 좋아지는지 (예: 30%). 보여 줄 것이 없으면 빈 글.</summary>
    public virtual string DescribeAmount(int level) => "";
}
