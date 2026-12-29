using System.Collections.Generic;
using UnityEngine;

namespace HTY.Juice
{
    /// <summary>빠르게 뻗는 가는 선과 포자 알갱이를 움직이고 메시 하나로 모아 그린다. 무엇을 언제 낼지는 JuiceFx_HTY가 정한다.</summary>
    [DefaultExecutionOrder(100)] // JuiceFx_HTY가 이번 프레임의 선을 다 넣은 뒤에 그린다
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class StreakFx_HTY : MonoBehaviour
    {
        /// <summary>쭉 뻗어 나가고, 꼬리가 머리를 따라잡으며 사라지는 선.</summary>
        struct Streak
        {
            public Vector2 position, direction;
            public float length, thickness, life, age;
            public Color color;
        }

        struct Speck
        {
            public Vector2 position, velocity;
            public float radius, life, age;
            public Color color;
        }

        const int MaxStreaks = 160, MaxSpecks = 200;
        const int SortingOrder = 18; // 균사와 터지는 가루(16)보다 위, 조준 화살표(20)와 사람 손(30)보다 아래
        const float EvenPeak = 2f;    // 셰이더가 두께를 고르게 그리는 값
        const float HeadPeak = 0.72f; // 머리 쪽이 두꺼워야 날아가는 방향이 보인다

        readonly List<Streak> streaks = new List<Streak>();
        readonly List<Speck> specks = new List<Speck>();
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<Vector4> ends = new List<Vector4>();
        readonly List<Vector2> shapes = new List<Vector2>();
        readonly List<int> triangles = new List<int>();
        Mesh mesh;
        float depth;

        /// <summary>움직이고 있는 것의 수.</summary>
        public int Count => streaks.Count + specks.Count;

        /// <summary>이번 프레임에만 선을 그린다. peak는 가장 두꺼운 곳의 위치다 (0 = 꼬리, 1 = 머리).</summary>
        public void Draw(Vector2 tail, Vector2 head, float thickness, float peak, Color color) => AddQuad(tail, head, thickness, peak, color);

        /// <summary>이번 프레임에만 두께가 고른 선을 그린다.</summary>
        public void DrawLine(Vector2 from, Vector2 to, float thickness, Color color) => AddQuad(from, to, thickness, EvenPeak, color);

        public void AddStreak(Vector2 position, Vector2 direction, float length, float thickness, float life, Color color, float delay = 0f)
        {
            if (streaks.Count < MaxStreaks) streaks.Add(new Streak { position = position, direction = direction, length = length, thickness = thickness, life = life, age = -delay, color = color });
        }

        public void AddSpeck(Vector2 position, Vector2 velocity, float radius, float life, Color color)
        {
            if (specks.Count < MaxSpecks) specks.Add(new Speck { position = position, velocity = velocity, radius = radius, life = life, color = color });
        }

        public void Clear()
        {
            streaks.Clear();
            specks.Clear();
        }

        void Awake()
        {
            mesh = new Mesh { name = "StreakFx_HTY" };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            depth = transform.position.z;
            GetComponent<MeshRenderer>().sortingOrder = SortingOrder;
        }

        void OnDestroy() => Destroy(mesh);

        void LateUpdate()
        {
            float deltaTime = Mathf.Min(Time.deltaTime, 0.05f);
            UpdateStreaks(deltaTime);
            UpdateSpecks(deltaTime);
            if (vertices.Count == 0 && mesh.vertexCount == 0) return; // 그릴 것도 지울 것도 없다

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, ends);
            mesh.SetUVs(1, shapes);
            mesh.SetTriangles(triangles, 0);

            vertices.Clear();
            colors.Clear();
            ends.Clear();
            shapes.Clear();
            triangles.Clear();
        }

        void UpdateStreaks(float deltaTime)
        {
            for (int i = streaks.Count - 1; i >= 0; i--)
            {
                Streak streak = streaks[i];
                streak.age += deltaTime;
                if (streak.age >= streak.life)
                {
                    streaks.RemoveAt(i);
                    continue;
                }
                streaks[i] = streak;
                if (streak.age < 0f) continue;

                float progress = streak.age / streak.life;
                float head = EaseOut(progress / 0.65f);
                float tail = EaseOut((progress - 0.12f) / 0.88f) * 0.97f;
                AddQuad(streak.position + streak.direction * (streak.length * Mathf.Min(tail, head)), streak.position + streak.direction * (streak.length * head),
                    streak.thickness * (1f - progress), HeadPeak, streak.color);
            }
        }

        void UpdateSpecks(float deltaTime)
        {
            const float Drag = 4.5f, Gravity = 1f;
            for (int i = specks.Count - 1; i >= 0; i--)
            {
                Speck speck = specks[i];
                speck.age += deltaTime;
                if (speck.age >= speck.life)
                {
                    specks.RemoveAt(i);
                    continue;
                }
                speck.velocity *= Mathf.Exp(-Drag * deltaTime);
                speck.velocity.y -= Gravity * deltaTime;
                speck.position += speck.velocity * deltaTime;
                specks[i] = speck;

                // 빠를 때는 날아가는 쪽으로 길쭉하다.
                float progress = speck.age / speck.life;
                Vector2 half = speck.velocity * 0.02f;
                AddQuad(speck.position - half, speck.position + half, speck.radius * (1f - progress), 0.5f, speck.color);
            }
        }

        static float EaseOut(float progress)
        {
            float left = 1f - Mathf.Clamp01(progress);
            return 1f - left * left * left;
        }

        void AddQuad(Vector2 tail, Vector2 head, float thickness, float peak, Color color)
        {
            // 선을 따라 눕힌 사각형이라 비스듬한 선도 빈 곳을 거의 칠하지 않는다.
            Vector2 along = (head - tail).normalized;
            if (along == Vector2.zero) along = Vector2.right;
            along *= thickness + 0.05f;
            Vector2 side = Vector2.Perpendicular(along);
            int first = vertices.Count;
            AddVertex(tail - along - side);
            AddVertex(tail - along + side);
            AddVertex(head + along + side);
            AddVertex(head + along - side);
            Color linear = color.linear; // 메시의 색은 SpriteRenderer와 달리 자동으로 변환되지 않는다
            for (int i = 0; i < 4; i++)
            {
                colors.Add(linear);
                ends.Add(new Vector4(tail.x, tail.y, head.x, head.y));
                shapes.Add(new Vector2(thickness, peak));
            }
            triangles.Add(first);
            triangles.Add(first + 1);
            triangles.Add(first + 2);
            triangles.Add(first);
            triangles.Add(first + 2);
            triangles.Add(first + 3);
        }

        void AddVertex(Vector2 position) => vertices.Add(new Vector3(position.x, position.y, depth));
    }
}
