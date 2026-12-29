using System;
using System.Collections;
using UnityEngine;

namespace HTY.Hud
{
    /// <summary>냉장고 앞에서 사람 손이 들어와 재료를 꺼내 가고, 새 재료를 제자리에 채워 넣는 연출.</summary>
    [Serializable]
    public class FridgeHand_HTY
    {
        const int SortingOrder = 30; // 음식(0), 균사(10~20)보다 앞
        const float FrontDistance = 0.8f; // 선반 앞면보다 앞으로 나오는 거리
        const float Margin = 1f; // 재료와 손끝이 화면에서 다 사라지도록 재료 너비에 더하는 거리

        [Tooltip("손끝이 위를 향한 그림. 피벗이 재료의 가운데에 온다")]
        [SerializeField] Sprite sprite;
        [Tooltip("화면 밖에서 재료까지 손이 움직이는 시간 (초)")]
        [SerializeField, Min(0.05f)] float moveTime = 0.8f;
        [Tooltip("재료를 쥐어 앞으로 당기거나 제자리에 놓는 시간 (초)")]
        [SerializeField, Min(0.05f)] float gripTime = 0.15f;
        [Tooltip("손 그림의 크기 배율")]
        [SerializeField, Min(0.1f)] float handScale = 1.5f;

        /// <summary>빈손이 들어와 재료를 쥐고 나간다. 재료는 화면 밖에서 없앤다.</summary>
        public IEnumerator Take(KTH_Food food)
        {
            Vector3 home = food.transform.position;
            Vector3 front = GetFront(home);
            float width = food.GetComponent<SpriteRenderer>().bounds.size.x;
            Vector3 outside = GetOutside(front, width);
            Transform hand = CreateHand(outside);
            yield return Move(outside, front, moveTime, hand);

            SetColliders(food, false); // 들려 나가는 재료에 균사가 닿지 않게 한다.
            yield return Move(home, front, gripTime, food.transform);
            yield return Move(front, GetOutside(front, width), moveTime, hand, food.transform);
            UnityEngine.Object.Destroy(food.gameObject);
            UnityEngine.Object.Destroy(hand.gameObject);
        }

        /// <summary>제자리에 갓 만든 재료를 들고 들어와 원래 자리에 놓고 빈손으로 나간다.</summary>
        public IEnumerator Place(KTH_Food food)
        {
            Vector3 home = food.transform.position;
            Vector3 front = GetFront(home);
            float width = food.GetComponent<SpriteRenderer>().bounds.size.x;
            Vector3 outside = GetOutside(front, width);

            // KTH_Food가 제자리에서 감염 면적을 재도록 한 프레임 둔 다음 옮긴다.
            var renderer = food.GetComponent<SpriteRenderer>();
            renderer.enabled = false;
            yield return null;
            SetColliders(food, false);
            food.enabled = false; // 들고 오는 동안 쥐가 노리지 않게 한다.
            renderer.enabled = true;

            Transform hand = CreateHand(outside);
            yield return Move(outside, front, moveTime, hand, food.transform);
            yield return Move(front, home, gripTime, food.transform);
            SetColliders(food, true);
            food.enabled = true;
            yield return Move(front, GetOutside(front, width), moveTime, hand);
            UnityEngine.Object.Destroy(hand.gameObject);
        }

        // 손과 들린 재료가 선반에 가려지지 않게, 화면에서 보이는 자리는 그대로 두고 카메라 쪽으로 당긴다.
        static Vector3 GetFront(Vector3 home)
        {
            Vector3 eye = Camera.main.transform.position;
            return Vector3.Lerp(home, eye, FrontDistance / (home.z - eye.z));
        }

        // 냉장고 가운데(x = 0)를 기준으로 재료와 가까운 옆쪽. 오른쪽이면 1, 왼쪽이면 -1.
        // 냉장고는 세로로 길어서 아래에서 들어오면 시점을 내렸을 때 팔 끝이 보인다. 옆은 가까워 팔 끝이 늘 밖에 있다.
        static float GetSide(float x) => x >= 0f ? 1f : -1f;

        // 시점이 어디에 있든 보이는 화면의 옆쪽 바깥.
        static Vector3 GetOutside(Vector3 front, float foodWidth)
        {
            Camera view = Camera.main;
            float side = GetSide(front.x);
            float edge = view.ViewportToWorldPoint(new Vector3(side > 0f ? 1f : 0f, 0.5f, front.z - view.transform.position.z)).x;
            float x = side * (Mathf.Max(side * front.x, side * edge) + foodWidth + Margin);
            return new Vector3(x, front.y, front.z);
        }

        Transform CreateHand(Vector3 position)
        {
            var renderer = new GameObject("Hand_HTY").AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = SortingOrder;
            // 위를 향한 그림을 눕혀 손끝이 냉장고 안쪽을 향하게 한다.
            renderer.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, 90f * GetSide(position.x)));
            renderer.transform.localScale = new Vector3(handScale, handScale, 1f);
            return renderer.transform;
        }

        IEnumerator Move(Vector3 from, Vector3 to, float seconds, params Transform[] targets)
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                SetPosition(targets, Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t)));
                yield return null;
            }
            SetPosition(targets, to);
        }

        static void SetPosition(Transform[] targets, Vector3 position)
        {
            foreach (Transform target in targets) target.position = position;
        }

        static void SetColliders(KTH_Food food, bool enabled)
        {
            foreach (Collider2D foodCollider in food.GetComponentsInChildren<Collider2D>()) foodCollider.enabled = enabled;
        }
    }
}
