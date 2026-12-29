using System.Collections.Generic;
using UnityEngine;

namespace HTY.Juice
{
    /// <summary>
    /// 음식이 맞은 쪽으로 눌렸다가 빠르게 튕겨 돌아오게 한다. 음식의 크기는 KTH, JCY, 쥐가 함께 쓰므로 화면에 그리는 동안에만 바꾸고 다음 프레임이 시작될 때 되돌린다.
    /// </summary>
    [DefaultExecutionOrder(-10000)] // 다른 스크립트가 크기를 읽기 전에 되돌리고, 테두리 빛과 쥐가 위치를 읽기 전에 바꾼다
    public class FoodJelly_HTY : MonoBehaviour
    {
        class Jelly
        {
            public Transform target;
            public float squash, tilt, age;
            public bool changed;
            public Vector3 position, scale;
            public Quaternion rotation;
        }

        const float Duration = 0.5f;

        readonly List<Jelly> jellies = new List<Jelly>();

        /// <summary>push 쪽으로 눌렸다가 출렁인다. strength는 눌리는 비율이다.</summary>
        public void Hit(KTH_Food food, Vector2 push, float strength, float tilt)
        {
            Jelly jelly = jellies.Find(j => j.target == food.transform);
            if (jelly == null) jellies.Add(jelly = new Jelly { target = food.transform });
            // 양수면 가로로, 음수면 세로로 눌린다.
            jelly.squash = strength * (Mathf.Abs(push.x) > Mathf.Abs(push.y) ? 1f : -1f);
            jelly.tilt = -tilt * Mathf.Sign(push.x);
            jelly.age = 0f;
        }

        void Update()
        {
            for (int i = jellies.Count - 1; i >= 0; i--)
            {
                Jelly jelly = jellies[i];
                Restore(jelly);
                jelly.age += Time.deltaTime;
                if (jelly.target == null || jelly.age >= Duration) jellies.RemoveAt(i);
            }
        }

        void LateUpdate()
        {
            foreach (Jelly jelly in jellies)
            {
                if (jelly.target == null) continue;
                jelly.position = jelly.target.position;
                jelly.scale = jelly.target.localScale;
                jelly.rotation = jelly.target.rotation;
                jelly.changed = true;

                float wave = Mathf.Exp(-10f * jelly.age) * Mathf.Cos(32f * jelly.age);
                float width = 1f - jelly.squash * wave;
                float height = 1f + jelly.squash * wave;
                // 선반에 놓인 바닥은 움직이지 않게 한다.
                float bottom = jelly.target.TryGetComponent(out SpriteRenderer sprite) ? jelly.position.y - sprite.bounds.min.y : 0f;
                jelly.target.localScale = Vector3.Scale(jelly.scale, new Vector3(width, height, 1f));
                jelly.target.SetPositionAndRotation(jelly.position + Vector3.up * (bottom * (height - 1f)),
                    jelly.rotation * Quaternion.Euler(0f, 0f, jelly.tilt * Mathf.Exp(-9f * jelly.age) * Mathf.Sin(32f * jelly.age)));
            }
        }

        void OnDisable()
        {
            foreach (Jelly jelly in jellies) Restore(jelly);
            jellies.Clear();
        }

        static void Restore(Jelly jelly)
        {
            if (!jelly.changed || jelly.target == null) return;
            jelly.target.localScale = jelly.scale;
            jelly.target.SetPositionAndRotation(jelly.position, jelly.rotation);
            jelly.changed = false;
        }
    }
}
