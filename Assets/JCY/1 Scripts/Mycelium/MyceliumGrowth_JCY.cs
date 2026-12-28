using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace JCY
{
    /// <summary>
    /// 균사 가지와 포자를 만들고 그린다. 빈 오브젝트에 붙이면 그 오브젝트의 XY 평면 위에서 자란다.
    /// Shoot으로 뻗은 가지는 마디와 끝에서 포자를 날리고, 나중에 뻗은 가지가 그 포자에 닿으면 그 자리에서 새 가지들이 퍼진다.
    /// 포자에서 퍼진 가지는 다른 포자에 닿아도 반응하지 않는다.
    /// 길이의 단위는 모두 px이며, Pixel Size로 실제 크기를 정한다.
    /// </summary>
    public class MyceliumGrowth_JCY : MonoBehaviour
    {
        private const int MaxTwigDepth = 3;
        private const int MaxMainDeflections = 5;
        private const int MaxQuadsPerMesh = 2000;
        private const int LandingTries = 8;

        [Header("크기")]
        [Tooltip("1px의 실제 크기. 원본 HTML은 1px이 0.5mm(0.0005)이다.")]
        [SerializeField, Min(0.00001f)] private float pixelSize = 0.02f;
        [SerializeField, Min(0.1f)] private float mainWidth = 2f;
        [SerializeField, Min(0.1f)] private float twigWidth = 1.2f;

        [Header("가지")]
        [Tooltip("1초에 자라는 길이(px).")]
        [SerializeField, Min(1f)] private float growSpeed = 170f;
        [Tooltip("한 토막마다 곁가지가 갈라질 확률. 갈라진 곳이 마디가 된다.")]
        [SerializeField, Range(0f, 0.4f)] private float twigChance = 0.17f;

        [Header("포자가 나오는 곳")]
        [SerializeField, Range(0f, 1f)] private float nodeSporeChance = 0.25f;
        [SerializeField, Range(0f, 1f)] private float tipSporeChance = 0.5f;
        [Tooltip("한 번 뻗은 가지에서 나오는 포자의 최대 개수.")]
        [SerializeField, Min(0)] private int maxSporesPerShot = 4;
        [Tooltip("동시에 떠 있을 수 있는 포자의 최대 개수.")]
        [SerializeField, Min(0)] private int maxSpores = 40;
        [Tooltip("켜면 포자에서 퍼진 가지도 포자를 날린다. 켜도 포자에 반응하지는 않는다.")]
        [SerializeField] private bool burstEmitsSpores = false;

        [Header("포자")]
        [Tooltip("나온 곳에서 날아가는 거리(px). 최소, 최대.")]
        [SerializeField] private Vector2 sporeDistance = new Vector2(25f, 60f);
        [Tooltip("자리를 잡을 때까지 걸리는 시간(초). 그 전에는 닿아도 반응하지 않는다.")]
        [SerializeField, Min(0.01f)] private float sporeFlightTime = 1.2f;
        [Tooltip("가지가 이 거리(px) 안에 들어오면 닿은 것으로 본다.")]
        [SerializeField, Min(0.1f)] private float sporeTouchRadius = 7f;

        [Header("포자에서 퍼지는 가지")]
        [SerializeField, Min(1)] private int burstCount = 5;
        [Tooltip("퍼지는 가지의 길이(px). 최소, 최대.")]
        [SerializeField] private Vector2 burstLength = new Vector2(25f, 50f);

        [Header("색")]
        [SerializeField] private Color mainColor = new Color32(0xf6, 0xf0, 0xde, 0xff);
        [SerializeField] private Color twigColor = new Color32(0xdc, 0xd8, 0xc4, 0xff);
        [SerializeField] private Color thinTwigColor = new Color32(0xae, 0xbf, 0xb6, 0xff);
        [SerializeField] private Color sporeColor = new Color32(0xf0, 0xd5, 0x8a, 0xff);

        /// <summary>미리 계산해 둔 가지 한 토막. 거리가 되면 화면에 나타난다.</summary>
        private class Segment
        {
            public Vector2 From;
            public Vector2 To;
            public int Depth;
            public float StartDistance;
            public bool IsNode;
            public bool IsTip;
        }

        /// <summary>한 번에 뻗은 가지 하나. 곁가지도 포함한다.</summary>
        private class Growth
        {
            public readonly List<Segment> Segments = new List<Segment>();
            public bool FromSpore;
            public int NextIndex;
            public float Distance;
            public int SporeCount;
        }

        private class Spore
        {
            public Growth Source;
            public Vector2 Start;
            public Vector2 Landing;
            public float Age;
            public float Phase;
        }

        /// <summary>색칠한 사각형을 모아 한 번에 그리는 메시.</summary>
        private class QuadMesh
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Color> colors = new List<Color>();
            private readonly List<int> triangles = new List<int>();
            private readonly Mesh mesh;
            private bool isDirty;

            public QuadMesh(Mesh mesh) => this.mesh = mesh;

            public int QuadCount => vertices.Count / 4;

            public void Clear()
            {
                if (vertices.Count == 0) return;
                vertices.Clear();
                colors.Clear();
                triangles.Clear();
                isDirty = true;
            }

            public void AddLine(Vector2 from, Vector2 to, float width, Color color)
            {
                Vector2 direction = (to - from).normalized;
                if (direction == Vector2.zero) direction = Vector2.right;

                // 끝을 조금 늘려 꺾인 곳에 틈이 생기지 않게 한다.
                Vector2 along = direction * (width * 0.5f);
                Vector2 side = new Vector2(-along.y, along.x);
                int first = vertices.Count;
                vertices.Add(from - along - side);
                vertices.Add(from - along + side);
                vertices.Add(to + along + side);
                vertices.Add(to + along - side);
                for (int i = 0; i < 4; i++) colors.Add(color);

                triangles.Add(first);
                triangles.Add(first + 1);
                triangles.Add(first + 2);
                triangles.Add(first);
                triangles.Add(first + 2);
                triangles.Add(first + 3);
                isDirty = true;
            }

            public void AddSquare(Vector2 center, float size, Color color) => AddLine(center, center, size, color);

            public void Upload()
            {
                if (!isDirty) return;
                isDirty = false;
                mesh.Clear();
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
            }
        }

        private readonly List<Growth> growths = new List<Growth>();
        private readonly List<Segment> grownSegments = new List<Segment>();
        private readonly List<Spore> spores = new List<Spore>();
        private readonly List<Mesh> meshes = new List<Mesh>();
        private Material material;
        private QuadMesh branchMesh;
        private QuadMesh sporeMesh;

        /// <summary>지금 떠 있는 포자의 개수. 날아가는 중인 것도 센다.</summary>
        public int SporeCount => spores.Count;

        /// <summary>
        /// 가지를 뻗는다. 위치와 방향은 월드 기준이고 length는 px이다(원본의 기본 사거리는 112).
        /// 이 가지는 이미 떠 있는 포자에 닿으면 새 가지를 퍼뜨린다.
        /// </summary>
        public void Shoot(Vector3 worldStart, Vector3 worldDirection, float length)
        {
            Vector2 start = transform.InverseTransformPoint(worldStart) / pixelSize;
            Vector2 direction = transform.InverseTransformDirection(worldDirection);
            if (length <= 0f || direction == Vector2.zero) return;

            AddGrowth(start, Mathf.Atan2(direction.y, direction.x), length, false);
        }

        private void Awake()
        {
            // 색을 정점에서 읽고 앞뒤가 모두 보이는 기본 셰이더.
            material = new Material(Shader.Find("Sprites/Default"));
            branchMesh = CreateQuadMesh("Branches", 0);
            sporeMesh = CreateQuadMesh("Spores", 1);
        }

        private void Update()
        {
            // 포자에 닿으면 목록 뒤에 새 가지가 붙으므로 뒤에서부터 돈다.
            for (int i = growths.Count - 1; i >= 0; i--)
            {
                if (Grow(growths[i], Time.deltaTime)) growths.RemoveAt(i);
            }

            foreach (Spore spore in spores) spore.Age += Time.deltaTime;

            DrawSpores();
            branchMesh.Upload();
            sporeMesh.Upload();
        }

        private void OnDestroy()
        {
            foreach (Mesh mesh in meshes) Destroy(mesh);
            if (material != null) Destroy(material);
        }

        [ContextMenu("테스트: 아무 방향으로 가지 뻗기 (플레이 중)")]
        private void ShootRandom()
        {
            if (!Application.isPlaying) return;

            float angle = Random.Range(0f, Mathf.PI * 2f);
            Vector3 direction = transform.TransformDirection(new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f));
            Shoot(transform.position, direction, 112f);
        }

        // ---------- 가지 ----------

        private void AddGrowth(Vector2 start, float angle, float length, bool fromSpore)
        {
            var growth = new Growth { FromSpore = fromSpore };
            Walk(growth.Segments, start, angle, length, 0f, 0);
            growth.Segments.Sort((a, b) => a.StartDistance.CompareTo(b.StartDistance));
            growths.Add(growth);
        }

        // 조금씩 휘며 나아가다가 가끔 곁가지를 낸다. 곁가지도 같은 방식으로 자란다.
        private void Walk(List<Segment> segments, Vector2 position, float angle, float length, float startDistance, int depth)
        {
            float walked = 0f;
            float drift = 0f;
            float wobble = depth == 0 ? 0.24f : 0.39f;
            float depthScale = depth == 0 ? 1f : 0.8f;
            Segment segment = null;

            while (walked < length)
            {
                float step = Random.Range(3.5f, 6f);
                drift = drift * 0.75f + Random.Range(-wobble, wobble);
                float heading = angle + drift;
                Vector2 next = position + AngleToVector(heading) * step;

                segment = new Segment
                {
                    From = position,
                    To = next,
                    Depth = depth,
                    StartDistance = startDistance + walked
                };
                segments.Add(segment);
                position = next;
                walked += step;

                float left = length - walked;
                if (depth < MaxTwigDepth && left > 7f && Random.value < twigChance * depthScale)
                {
                    segment.IsNode = true;
                    float turn = Random.Range(0.4f, 0.95f) * (Random.value < 0.5f ? -1f : 1f);
                    float twigLength = left * Random.Range(0.3f, 0.75f) * depthScale;
                    Walk(segments, position, heading + turn, twigLength, startDistance + walked, depth + 1);
                }
            }

            if (segment != null) segment.IsTip = true;
        }

        /// <summary>자란 만큼 토막을 보여 준다. 다 자랐으면 true.</summary>
        private bool Grow(Growth growth, float deltaTime)
        {
            growth.Distance += deltaTime * growSpeed;
            while (growth.NextIndex < growth.Segments.Count
                   && growth.Segments[growth.NextIndex].StartDistance <= growth.Distance)
            {
                Segment segment = growth.Segments[growth.NextIndex++];
                AddSegment(segment);
                if (!growth.FromSpore) TouchSpores(growth, segment);
                TryEmitSpore(growth, segment);
            }

            return growth.NextIndex >= growth.Segments.Count;
        }

        private void AddSegment(Segment segment)
        {
            grownSegments.Add(segment);

            // 메시 하나가 너무 커지지 않게 나눈다. 다 찬 메시는 다시 올릴 일이 없다.
            if (branchMesh.QuadCount >= MaxQuadsPerMesh)
            {
                branchMesh.Upload();
                branchMesh = CreateQuadMesh("Branches", 0);
            }

            Color color = segment.Depth == 0 ? mainColor : segment.Depth == 1 ? twigColor : thinTwigColor;
            branchMesh.AddLine(segment.From, segment.To, segment.Depth == 0 ? mainWidth : twigWidth, color);
        }

        // ---------- 포자 ----------

        private void TryEmitSpore(Growth growth, Segment segment)
        {
            if (growth.FromSpore && !burstEmitsSpores) return;
            if (growth.SporeCount >= maxSporesPerShot || spores.Count >= maxSpores) return;

            float chance = segment.IsTip ? tipSporeChance : segment.IsNode ? nodeSporeChance : 0f;
            if (Random.value >= chance) return;

            growth.SporeCount++;
            spores.Add(new Spore
            {
                Source = growth,
                Start = segment.To,
                Landing = FindLanding(segment.To),
                Phase = Random.Range(0f, Mathf.PI * 2f)
            });
        }

        // 이미 자란 가지와 겹치지 않는 곳을 고른다. 마땅한 곳이 없으면 그중 가장 먼 곳을 쓴다.
        private Vector2 FindLanding(Vector2 start)
        {
            float wanted = sporeTouchRadius * 1.5f;
            float bestDistance = -1f;
            Vector2 best = start;
            for (int i = 0; i < LandingTries; i++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                Vector2 point = start + AngleToVector(angle) * Random.Range(sporeDistance.x, sporeDistance.y);

                float nearest = float.MaxValue;
                foreach (Segment segment in grownSegments)
                {
                    nearest = Mathf.Min(nearest, DistanceToSegment(point, segment));
                }

                if (nearest <= bestDistance) continue;
                bestDistance = nearest;
                best = point;
                if (nearest >= wanted) break;
            }

            return best;
        }

        private void TouchSpores(Growth growth, Segment segment)
        {
            for (int i = spores.Count - 1; i >= 0; i--)
            {
                Spore spore = spores[i];
                if (spore.Source == growth || spore.Age < sporeFlightTime) continue;
                if (DistanceToSegment(spore.Landing, segment) > sporeTouchRadius) continue;

                spores.RemoveAt(i);
                Burst(spore.Landing, segment);
            }
        }

        private void Burst(Vector2 center, Segment touchedBy)
        {
            // 닿은 가지와 포자 자리를 이어 끊겨 보이지 않게 한다.
            AddSegment(new Segment { From = ClosestPoint(center, touchedBy), To = center, Depth = 1 });

            float turn = Mathf.PI * 2f / burstCount;
            float firstAngle = Random.Range(0f, Mathf.PI * 2f);
            for (int i = 0; i < burstCount; i++)
            {
                float angle = firstAngle + turn * i + Random.Range(-0.3f, 0.3f);
                AddGrowth(center, angle, Random.Range(burstLength.x, burstLength.y), true);
            }
        }

        private void DrawSpores()
        {
            sporeMesh.Clear();
            foreach (Spore spore in spores)
            {
                float progress = Mathf.Clamp01(spore.Age / sporeFlightTime);
                Vector2 position = Vector2.Lerp(spore.Start, spore.Landing, Mathf.SmoothStep(0f, 1f, progress));
                position.y += Mathf.Sin(progress * Mathf.PI) * 12f;

                float pulse = Mathf.Sin(Time.time * 2.5f + spore.Phase);
                position.y += pulse * progress;

                // 자리를 잡으면 은은하게 빛나 닿을 수 있음을 알린다.
                Color glow = sporeColor;
                glow.a = (0.22f + pulse * 0.08f) * progress;
                sporeMesh.AddSquare(position, 8f + pulse, glow);
                sporeMesh.AddSquare(position, 3.5f, sporeColor);
                sporeMesh.AddSquare(position + new Vector2(-0.6f, 0.6f), 1.2f, Color.white);
            }
        }

        // ---------- 도구 ----------

        private QuadMesh CreateQuadMesh(string meshName, int sortingOrder)
        {
            var mesh = new Mesh { name = meshName };
            mesh.MarkDynamic();
            meshes.Add(mesh);

            var child = new GameObject(meshName, typeof(MeshFilter), typeof(MeshRenderer));
            child.layer = gameObject.layer;
            child.transform.SetParent(transform, false);
            child.transform.localScale = Vector3.one * pixelSize;
            child.GetComponent<MeshFilter>().sharedMesh = mesh;

            var meshRenderer = child.GetComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.sortingOrder = sortingOrder;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            return new QuadMesh(mesh);
        }

        private static Vector2 AngleToVector(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

        private static float DistanceToSegment(Vector2 point, Segment segment)
        {
            return Vector2.Distance(point, ClosestPoint(point, segment));
        }

        private static Vector2 ClosestPoint(Vector2 point, Segment segment)
        {
            Vector2 line = segment.To - segment.From;
            float lengthSquared = line.sqrMagnitude;
            if (lengthSquared <= 0f) return segment.From;
            return segment.From + line * Mathf.Clamp01(Vector2.Dot(point - segment.From, line) / lengthSquared);
        }
    }
}
