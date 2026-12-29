using UnityEngine;

namespace JCY
{
    /// <summary>지금 이어지는 연쇄 수를 소리와 화면 효과에 알려 준다. 연쇄 자체는 JunChain이 센다.</summary>
    [DisallowMultipleComponent]
    public class RotChain_JCY : MonoBehaviour
    {
        private JunChain chain;

        /// <summary>지금 이어지고 있는 연쇄 수.</summary>
        public static int Count { get; private set; }

        private void Start()
        {
            Count = 0;
            if (TryGetComponent(out chain)) chain.Bumped += OnBumped;
        }

        private void OnDestroy()
        {
            if (chain != null) chain.Bumped -= OnBumped;
        }

        private void OnBumped(Vector2 position, int count)
        {
            Count = count;
        }
    }
}
