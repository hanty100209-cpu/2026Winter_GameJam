using System.Collections.Generic;
using UnityEngine;

namespace HTY.Juice
{
    /// <summary>
    /// 끈적한 균사 덩어리와 가닥, 포자를 움직이고 메시 하나로 모아 그린다. 겹친 덩어리들은 테두리가 하나로 이어져 한 몸처럼 보인다.
    /// 무엇을 언제 낼지는 JuiceFx_HTY가 정한다.
    /// </summary>
    [DefaultExecutionOrder(100)] // JuiceFx_HTY가 이번 프레임의 덩어리를 다 넣은 뒤에 그린다
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class GooFx_HTY : MonoBehaviour
    {
        // GooFx_HTY.shader의 번호와 순서가 같아야 한다.
        enum Kind { Goo, Puff, Speck }

        struct Goo
        {
            public Vector2 from, to;
            public float fromRadius, toRadius, pinch;
            public Color color;
        }

        /// <summary>날아가는 포자 뭉치나 알갱이.</summary>
        struct Bit
        {
            public Kind kind;
            public Vector2 position, velocity;
            public Color color;
            public float radius, life, age, drag, gravity, seed;
        }

        /// <summary>출렁이다 스며드는 덩어리. axis 쪽으로 늘어났다 눌렸다 한다.</summary>
        struct Blob
        {
            public Vector2 position, axis;
            public Color color;
            public float radius, stretch, life, age;
        }

        /// <summary>쭉 뻗었다가 탱 하고 돌아오는 가닥.</summary>
        struct Strand
        {
            public Vector2 position, direction;
            public Color color;
            public float length, radius, life, age;
        }

        const int MaxBits = 500, MaxBlobs = 80, MaxStrands = 80;
        const int SortingOrder = 18; // 균사와 터지는 가루(16)보다 위, 조준 화살표(20)와 사람 손(30)보다 아래
        const float Outline = 1.1f / 32f; // 도트 한 칸
        const float OutlineShade = 0.42f;

        readonly List<Goo> goos = new List<Goo>(); // 이번 프레임에만 그릴 것
        readonly List<Bit> bits = new List<Bit>();
        readonly List<Blob> blobs = new List<Blob>();
        readonly List<Strand> strands = new List<Strand>();

        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<Vector4> ends = new List<Vector4>();
        readonly List<Vector4> shapes = new List<Vector4>();
        readonly List<int> triangles = new List<int>();
        Mesh mesh;

        /// <summary>움직이고 있는 것의 수.</summary>
        public int Count => bits.Count + blobs.Count + strands.Count;

        /// <summary>이번 프레임에만 덩어리를 그린다. pinch가 1에 가까울수록 가운데가 잘록하다.</summary>
        public void Draw(Vector2 from, Vector2 to, float fromRadius, float toRadius, float pinch, Color color) =>
            goos.Add(new Goo { from = from, to = to, fromRadius = fromRadius, toRadius = toRadius, pinch = pinch, color = color });

        /// <summary>stretch가 양수면 axis 쪽으로 늘어난 채, 음수면 눌린 채 시작해 출렁인다.</summary>
        public void AddBlob(Vector2 position, Vector2 axis, float radius, float stretch, float life, Color color)
        {
            if (blobs.Count < MaxBlobs) blobs.Add(new Blob { position = position, axis = axis, radius = radius, stretch = stretch, life = life, color = color });
        }

        public void AddStrand(Vector2 position, Vector2 direction, float length, float radius, float life, Color color, float delay = 0f)
        {
            if (strands.Count < MaxStrands) strands.Add(new Strand { position = position, direction = direction, length = length, radius = radius, life = life, age = -delay, color = color });
        }

        public void AddPuff(Vector2 position, Vector2 velocity, float radius, float life, Color color) =>
            AddBit(new Bit { kind = Kind.Puff, position = position, velocity = velocity, radius = radius, life = life, drag = 5f, gravity = -0.3f, color = color });

        public void AddSpeck(Vector2 position, Vector2 velocity, float radius, float life, Color color) =>
            AddBit(new Bit { kind = Kind.Speck, position = position, velocity = velocity, radius = radius, life = life, drag = 3.5f, gravity = 1.2f, color = color });

        public void Clear()
        {
            goos.Clear();
            bits.Clear();
            blobs.Clear();
            strands.Clear();
        }

        /// <summary>1에서 시작해 0을 넘나들며 잦아드는 출렁임.</summary>
        public static float Jiggle(float seconds) => Mathf.Exp(-5.5f * seconds) * Mathf.Cos(24f * seconds);

        void Awake()
        {
            mesh = new Mesh { name = "GooFx_HTY" };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            GetComponent<MeshRenderer>().sortingOrder = SortingOrder;
        }

        void OnDestroy() => Destroy(mesh);

        void AddBit(Bit bit)
        {
            if (bits.Count >= MaxBits) return;
            bit.seed = Random.value;
            bits.Add(bit);
        }

        void LateUpdate()
        {
            float deltaTime = Mathf.Min(Time.deltaTime, 0.05f);
            vertices.Clear();
            colors.Clear();
            ends.Clear();
            shapes.Clear();
            triangles.Clear();

            UpdateBlobs(deltaTime);
            UpdateStrands(deltaTime);
            // 테두리를 모두 깔고 그 위에 속을 채우면, 맞닿은 덩어리들의 테두리가 하나로 이어진다.
            foreach (Goo goo in goos) AddGoo(goo, Outline, Shade(goo.color, OutlineShade));
            foreach (Goo goo in goos) AddGoo(goo, 0f, goo.color);
            goos.Clear();
            UpdateBits(deltaTime);

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, ends);
            mesh.SetUVs(1, shapes);
            mesh.SetTriangles(triangles, 0);
        }

        void UpdateBlobs(float deltaTime)
        {
            for (int i = blobs.Count - 1; i >= 0; i--)
            {
                Blob blob = blobs[i];
                blob.age += deltaTime;
                if (blob.age >= blob.life)
                {
                    blobs.RemoveAt(i);
                    continue;
                }
                blobs[i] = blob;

                // 출렁이다가 마지막에 균사 속으로 스며든다.
                float left = Mathf.Clamp01((blob.life - blob.age) / (blob.life * 0.45f));
                float radius = blob.radius * left * (2f - left);
                float stretch = blob.stretch * Jiggle(blob.age);
                Vector2 axis = stretch >= 0f ? blob.axis : Vector2.Perpendicular(blob.axis);
                stretch = Mathf.Abs(stretch);
                Vector2 half = axis * (radius * stretch);
                float thickness = radius / (1f + stretch * 0.7f); // 늘어난 만큼 얇아진다
                Draw(blob.position - half, blob.position + half, thickness, thickness, 0f, blob.color);
            }
        }

        void UpdateStrands(float deltaTime)
        {
            for (int i = strands.Count - 1; i >= 0; i--)
            {
                Strand strand = strands[i];
                strand.age += deltaTime;
                if (strand.age >= strand.life)
                {
                    strands.RemoveAt(i);
                    continue;
                }
                strands[i] = strand;
                if (strand.age < 0f) continue;

                float progress = strand.age / strand.life;
                float reach = Reach(progress);
                Vector2 end = strand.position + strand.direction * (strand.length * reach);
                float tip = strand.radius * Mathf.Lerp(0.55f, 0.2f, progress);
                Draw(strand.position, end, strand.radius * 1.9f * (1f - progress * 0.6f), tip, Mathf.Clamp01(Mathf.Abs(reach) * 0.45f), strand.color);
            }
        }

        // 빠르게 뻗어 조금 넘치고, 잠깐 버티다가 고무줄처럼 되돌아온다.
        static float Reach(float progress)
        {
            const float Out = 0.3f, Hold = 0.5f;
            if (progress < Out)
            {
                float left = 1f - progress / Out;
                return 1f - left * left * left;
            }
            if (progress < Hold) return 1f + 0.12f * Mathf.Sin((progress - Out) / (Hold - Out) * Mathf.PI);
            float back = (progress - Hold) / (1f - Hold);
            return Mathf.Exp(-5f * back) * Mathf.Cos(back * 9f) * (1f - back);
        }

        void UpdateBits(float deltaTime)
        {
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                Bit bit = bits[i];
                bit.age += deltaTime;
                if (bit.age >= bit.life)
                {
                    bits.RemoveAt(i);
                    continue;
                }
                bit.velocity *= Mathf.Exp(-bit.drag * deltaTime);
                bit.velocity.y -= bit.gravity * deltaTime;
                bit.position += bit.velocity * deltaTime;
                bits[i] = bit;

                float progress = bit.age / bit.life;
                float radius = bit.radius * (1f - progress * progress);
                AddQuad(bit.position, bit.position, radius, radius, bit.seed, bit.kind, bit.color);
            }
        }

        void AddGoo(Goo goo, float grow, Color color)
        {
            // 도트 반 칸보다 가늘면 끊겨 보인다.
            const float Thinnest = 0.55f / 32f;
            AddQuad(goo.from, goo.to, Mathf.Max(goo.fromRadius, Thinnest) + grow, Mathf.Max(goo.toRadius, Thinnest) + grow, goo.pinch, Kind.Goo, color);
        }

        void AddQuad(Vector2 from, Vector2 to, float fromRadius, float toRadius, float extra, Kind kind, Color color)
        {
            Vector2 margin = Vector2.one * (Mathf.Max(fromRadius, toRadius) + 0.05f);
            Vector2 min = Vector2.Min(from, to) - margin, max = Vector2.Max(from, to) + margin;
            float z = transform.position.z;
            int first = vertices.Count;
            vertices.Add(new Vector3(min.x, min.y, z));
            vertices.Add(new Vector3(min.x, max.y, z));
            vertices.Add(new Vector3(max.x, max.y, z));
            vertices.Add(new Vector3(max.x, min.y, z));
            Color linear = color.linear; // 메시의 색은 SpriteRenderer와 달리 자동으로 변환되지 않는다
            for (int i = 0; i < 4; i++)
            {
                colors.Add(linear);
                ends.Add(new Vector4(from.x, from.y, to.x, to.y));
                shapes.Add(new Vector4(fromRadius, toRadius, extra, (int)kind));
            }
            triangles.Add(first);
            triangles.Add(first + 1);
            triangles.Add(first + 2);
            triangles.Add(first);
            triangles.Add(first + 2);
            triangles.Add(first + 3);
        }

        static Color Shade(Color color, float amount) => new Color(color.r * amount, color.g * amount, color.b * amount, color.a);
    }
}
