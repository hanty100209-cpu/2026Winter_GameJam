using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace JCY
{
    /// <summary>쥐가 먹을 수 있는 음식. 음식 오브젝트에 붙이면 쥐가 찾아와서 먹는다. 먹힐 때마다 작아지다가 사라진다. KTH_Food에는 쥐가 알아서 붙인다.</summary>
    [DisallowMultipleComponent]
    public class RatFood_JCY : MonoBehaviour
    {
        [Tooltip("몇 번 갉아먹으면 사라지는지.")]
        [SerializeField, Min(1)] private int bites = 5;
        [Tooltip("사라지기 직전의 크기. 처음 크기에 대한 비율이다.")]
        [SerializeField, Range(0.05f, 1f)] private float lastScale = 0.35f;

        private static readonly List<RatFood_JCY> foods = new List<RatFood_JCY>();

        private Rat_JCY eater;
        private Renderer foodRenderer;
        private Vector3 fullScale;
        private int bitesLeft;

        /// <summary>지금 씬에 있는, 먹을 수 있는 모든 음식.</summary>
        public static IReadOnlyList<RatFood_JCY> Foods => foods;

        /// <summary>쥐가 바닥에서 다가갈 위치. 음식의 가운데이다.</summary>
        public Vector3 Center => foodRenderer != null ? foodRenderer.bounds.center : transform.position;

        /// <summary>옆에서 본 음식 너비의 절반. 쥐가 음식 속으로 들어가지 않게 멈출 때 쓴다.</summary>
        public float HalfWidth => foodRenderer != null ? foodRenderer.bounds.extents.x : 0f;

        public bool IsFinished => bitesLeft <= 0;

        /// <summary>균사가 감염시키는 KTH 음식이면 그 컴포넌트. 아니면 null.</summary>
        public KTH_Food Infection { get; private set; }

        /// <summary>화면(XY)에서 가운데부터 direction 쪽 가장자리까지의 대략적인 거리.</summary>
        public float GetScreenRadius(Vector2 direction)
        {
            if (foodRenderer == null) return 0f;
            Vector3 extents = foodRenderer.bounds.extents;
            return 1f / new Vector2(direction.x / Mathf.Max(extents.x, 0.01f), direction.y / Mathf.Max(extents.y, 0.01f)).magnitude;
        }

        /// <summary>한 음식을 여러 쥐가 동시에 노리지 않게 맡아 둔다. 이미 다른 쥐가 맡았으면 false.</summary>
        public bool TryReserve(Rat_JCY rat)
        {
            if (IsFinished || (eater != null && eater != rat)) return false;
            eater = rat;
            return true;
        }

        public void Release(Rat_JCY rat)
        {
            if (eater == rat) eater = null;
        }

        /// <summary>한 입 먹힌다. 마지막 한 입이면 사라진다.</summary>
        public void Bite()
        {
            if (IsFinished) return;
            bitesLeft--;

            transform.DOKill();
            if (IsFinished)
            {
                foods.Remove(this);
                transform.DOScale(Vector3.zero, 0.2f).SetEase(Ease.InBack).SetLink(gameObject).OnComplete(() => Destroy(gameObject));
                return;
            }
            float size = Mathf.Lerp(lastScale, 1f, (float)bitesLeft / bites);
            transform.DOScale(fullScale * size, 0.2f).SetEase(Ease.OutBack).SetLink(gameObject);
        }

        private void Awake()
        {
            foodRenderer = GetComponentInChildren<Renderer>();
            Infection = GetComponent<KTH_Food>();
            fullScale = transform.localScale;
            bitesLeft = bites;
        }

        private void OnEnable()
        {
            if (!IsFinished) foods.Add(this);
        }

        private void OnDisable() => foods.Remove(this);
    }
}
