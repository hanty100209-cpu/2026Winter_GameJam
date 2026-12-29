using System;
using UnityEngine;

namespace JCY
{
    /// <summary>균사가 내는 효과음의 종류.</summary>
    public enum MyceliumSfx_JCY { Shoot, Infect, RotDone, SporeRelease, SporePop, FoodBurst, Leak, NodeAppear, NodeSelect, NodeUnlock }

    /// <summary>
    /// 균사 효과음 모음. Resources/MyceliumSound_JCY 하나만 쓴다.
    /// 소리를 바꾸거나 음량을 조절할 때는 코드 대신 이 에셋을 고친다.
    /// </summary>
    [CreateAssetMenu(fileName = "MyceliumSound_JCY", menuName = "JCY/균사 효과음")]
    public class MyceliumSoundSO_JCY : ScriptableObject
    {
        [Serializable]
        public class Sfx
        {
            [Tooltip("여러 개를 넣으면 그중 하나가 무작위로 나온다.")]
            public AudioClip[] clips;
            [Range(0f, 1f)] public float volume = 1f;
            [Tooltip("이 시간(초) 안에 또 부르면 무시한다. 연쇄로 터질 때 소리가 뭉개지지 않게 한다.")]
            [Min(0f)] public float minInterval = 0.06f;
        }

        [Serializable]
        public class Loop
        {
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 0.5f;
        }

        [Header("한 번 나는 소리")]
        [Tooltip("균사를 쏠 때.")]
        [SerializeField] private Sfx shoot;
        [Tooltip("균사나 포자가 음식을 감염시킬 때.")]
        [SerializeField] private Sfx infect;
        [Tooltip("음식이 완전히 썩었을 때.")]
        [SerializeField] private Sfx rotDone;
        [Tooltip("마디에서 포자가 떠오를 때.")]
        [SerializeField] private Sfx sporeRelease;
        [Tooltip("포자가 터질 때.")]
        [SerializeField] private Sfx sporePop;
        [Tooltip("다 썩은 음식이 터질 때.")]
        [SerializeField] private Sfx foodBurst;
        [Tooltip("다 감염된 음식에서 액체가 터져 나올 때.")]
        [SerializeField] private Sfx leak;

        [Header("증강 창")]
        [Tooltip("증강 창을 열어 노드들이 펼쳐질 때. 노드 수와 상관없이 한 번 난다.")]
        [SerializeField] private Sfx nodeAppear;
        [Tooltip("노드를 골랐을 때.")]
        [SerializeField] private Sfx nodeSelect;
        [Tooltip("노드를 해금하거나 강화해서 터지는 순간.")]
        [SerializeField] private Sfx nodeUnlock;

        [Header("이어지는 소리")]
        [Tooltip("균사를 쏴서 뻗어 나가는 동안. 끝과 처음이 이어지는 소리를 넣는다.")]
        [SerializeField] private Loop grow;
        [Tooltip("음식이 썩어 가는 동안.")]
        [SerializeField] private Loop rot;

        public Loop Grow => grow;
        public Loop Rot => rot;

        public Sfx Get(MyceliumSfx_JCY kind)
        {
            switch (kind)
            {
                case MyceliumSfx_JCY.Shoot: return shoot;
                case MyceliumSfx_JCY.Infect: return infect;
                case MyceliumSfx_JCY.RotDone: return rotDone;
                case MyceliumSfx_JCY.SporeRelease: return sporeRelease;
                case MyceliumSfx_JCY.SporePop: return sporePop;
                case MyceliumSfx_JCY.FoodBurst: return foodBurst;
                case MyceliumSfx_JCY.Leak: return leak;
                case MyceliumSfx_JCY.NodeAppear: return nodeAppear;
                case MyceliumSfx_JCY.NodeSelect: return nodeSelect;
                case MyceliumSfx_JCY.NodeUnlock: return nodeUnlock;
                default: throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }
    }
}
