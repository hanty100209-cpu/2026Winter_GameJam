using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>균사 업그레이드 하나. 코드 수정 없이 에셋을 만들어 추가한다.</summary>
[CreateAssetMenu(fileName = "KTH_Upgrade_New", menuName = "KTH/Mycelium Upgrade")]
public class KTH_MyceliumUpgrade : ScriptableObject
{
    [Serializable]
    public struct Effect
    {
        public KTH_MyceliumStat stat;
        [Tooltip("레벨마다 더하는 값")]
        public float add;
        [Tooltip("레벨마다 늘어나는 퍼센트. 20이면 +20%")]
        public float percent;
    }

    [SerializeField] private string displayName = "새 업그레이드";
    [SerializeField, TextArea] private string description;
    [SerializeField] private Sprite icon;
    [SerializeField, Min(1)] private int maxLevel = 1;
    [Tooltip("한 업그레이드에 효과를 여러 개 넣을 수 있다")]
    [SerializeField] private Effect[] effects = Array.Empty<Effect>();

    public string DisplayName => displayName;
    public string Description => description;
    public Sprite Icon => icon;
    public int MaxLevel => maxLevel;
    public IReadOnlyList<Effect> Effects => effects;
}
