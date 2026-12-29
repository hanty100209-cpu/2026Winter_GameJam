using System;
using System.Collections.Generic;
using UnityEngine;

public enum KTH_AugmentNodeType
{
    [InspectorName("진화 노드 (한 번)")] Evolve = 0,
    [InspectorName("업그레이드 노드 (여러 번)")] Upgrade = 1,
    [InspectorName("빈 노드 (이름만)")] Empty = 2
}

/// <summary>증강 노드 하나의 데이터.</summary>
[Serializable]
public class KTH_AugmentNode
{
    [HideInInspector] public string id;
    [HideInInspector] public Vector2 position; // UI 좌표 (오른쪽 +x, 위쪽 +y)
    [HideInInspector] public List<string> parentIds = new List<string>();

    public string displayName = "새 노드";
    [TextArea(2, 5)] public string description;
    public Sprite icon;
    [Tooltip("진화시키는 데 드는 영양"), Min(0)] public int price = 10;
    [Tooltip("UI에 보이는 지름"), Range(50f, 250f)] public float size = 110f;
    [Tooltip("켜면 가격 없이 처음부터 진화된 상태(업그레이드 노드는 1레벨)로 시작한다")] public bool unlockedAtStart;

    public KTH_AugmentNodeType type;
    [Tooltip("몇 번까지 강화할 수 있는지"), Min(1)] public int maxLevel = 5;
    [Tooltip("한 번 강화할 때마다 가격에 곱하는 값. 1이면 가격이 그대로다"), Min(1f)] public float priceGrowth = 2f;

    [SerializeReference] public KTH_NodeUpGrade ability;

    public bool IsUpgrade => type == KTH_AugmentNodeType.Upgrade;
    /// <summary>이름만 보이는 노드. 살 수 없고, 부모가 열리면 저절로 열려 자식으로 이어 준다.</summary>
    public bool IsEmpty => type == KTH_AugmentNodeType.Empty;
    public int MaxLevel => IsEmpty ? 0 : IsUpgrade ? maxLevel : 1;

    /// <summary>지금 레벨에서 다음 레벨로 올리는 가격.</summary>
    public int GetPrice(int level) =>
        Mathf.RoundToInt(price * (IsUpgrade ? Mathf.Pow(priceGrowth, level) : 1f) * JunBalance.Current.priceScale);
    /// <summary>레벨에 맞춘 설명.</summary>
    public string Describe(int level) => ability != null ? ability.Describe(description, level) : description;
    /// <summary>이 레벨까지 올렸을 때 모두 얼마나 좋아지는지 (예: 30%). 보여 줄 것이 없으면 빈 글.</summary>
    public string DescribeAmount(int level) => ability != null ? ability.DescribeAmount(level) : "";
}

/// <summary>증강 노드들과 연결 관계. 메뉴 KTH > 증강 노드 에디터에서 편집한다.</summary>
[CreateAssetMenu(fileName = "KTH_AugmentTree", menuName = "KTH/Augment Tree")]
public class KTH_AugmentTree : ScriptableObject
{
    public List<KTH_AugmentNode> nodes = new List<KTH_AugmentNode>();

    /// <summary>플레이 중에 노드를 고쳤을 때.</summary>
    public static event Action Edited;

    public KTH_AugmentNode Find(string id) => nodes.Find(node => node.id == id);

    private void OnValidate()
    {
        // 인스펙터에서 목록을 복제하면 id가 겹치므로 새로 발급한다.
        var used = new HashSet<string>();
        foreach (KTH_AugmentNode node in nodes)
        {
            if (string.IsNullOrEmpty(node.id) || !used.Add(node.id))
            {
                node.id = Guid.NewGuid().ToString("N");
                used.Add(node.id);
            }
        }
        Edited?.Invoke();
    }
}
