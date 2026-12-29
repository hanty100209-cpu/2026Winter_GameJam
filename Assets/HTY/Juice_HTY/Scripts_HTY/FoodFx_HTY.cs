using System.Collections.Generic;
using HTY.Food;
using UnityEngine;

namespace HTY.Juice
{
    /// <summary>
    /// 음식마다 다른 조각을 튀긴다. 달걀은 껍데기가 깨지고 콜라는 거품이 솟는 식이다. JuiceFx_HTY가 만들어서 부른다.
    /// 무엇이 나올지는 Resources/FoodFxList_HTY 에셋에서 정하고, 여기서는 움직여서 메시 하나로 모아 그리기만 한다.
    /// </summary>
    public class FoodFx_HTY : MonoBehaviour
    {
        const string ListName = "FoodFxList_HTY";
        const int MaxPieces = 400;
        const int AtlasSize = 4;       // 그림이 가로세로로 4칸씩 있다
        const int SortingOrder = 17;   // 터지는 가루(16)보다 위, 가는 선(18)보다 아래
        const float FrontDistance = 0.1f; // 음식보다 카메라 쪽으로 나오는 거리
        const float TouchSize = 0.15f; // 처음 닿은 자리에서 조각이 나오는 범위
        const float PopTime = 0.08f;   // 조각이 나타나며 커지는 시간
        const float SwaySpeed = 6f, SwayPower = 5f;

        struct Piece
        {
            public Vector2 position, velocity;
            public float size, angle, age, sway;
            public float life, spin;
            public Color color;
            public FoodBurst_HTY burst;
        }

        readonly List<Piece> pieces = new List<Piece>();
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> triangles = new List<int>();
        FoodFxList_HTY list;
        Mesh mesh;
        Material material;

        void Awake()
        {
            list = Resources.Load<FoodFxList_HTY>(ListName);
            if (list == null)
            {
                Debug.LogWarning($"Resources에서 {ListName}을(를) 찾지 못해 음식별 이펙트가 나오지 않습니다.", this);
                return;
            }
            mesh = new Mesh { name = "FoodFx_HTY" };
            mesh.MarkDynamic();
            material = new Material(Shader.Find("Sprites/Default")) { mainTexture = list.atlas };
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var meshRenderer = gameObject.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.sortingOrder = SortingOrder;
        }

        void OnDestroy()
        {
            Destroy(mesh);
            Destroy(material);
        }

        /// <summary>균사가 처음 닿은 자리에서 튄다.</summary>
        public void ShowStart(KTH_Food food, Vector2 position)
        {
            FoodEffect_HTY effect = Find(food);
            if (effect == null) return;
            Vector2 center = food.GetComponent<SpriteRenderer>().bounds.center;
            Vector2 outward = (position - center).normalized;
            if (outward == Vector2.zero) outward = Vector2.up;
            foreach (FoodBurst_HTY burst in effect.start) Add(burst, position, Vector2.one * TouchSize, outward);
        }

        /// <summary>다 썩은 음식 전체에서 터져 나온다.</summary>
        public void ShowEnd(KTH_Food food)
        {
            FoodEffect_HTY effect = Find(food);
            if (effect == null) return;
            // 그림의 투명한 여백을 빼고 실제 모양에 맞춘다.
            var foodCollider = food.GetComponentInChildren<Collider2D>();
            Bounds bounds = foodCollider != null && foodCollider.enabled ? foodCollider.bounds : food.GetComponent<SpriteRenderer>().bounds;
            Vector2 center = new FoodView_HTY(food).ToVisible(bounds.center);
            foreach (FoodBurst_HTY burst in effect.end) Add(burst, center, bounds.extents, Vector2.zero);
        }

        public void Clear() => pieces.Clear();

        FoodEffect_HTY Find(KTH_Food food) => list != null ? list.Find(food.FoodId) : null;

        // outward가 0이면 사방으로, 아니면 그쪽을 중심으로 튄다.
        void Add(FoodBurst_HTY burst, Vector2 center, Vector2 half, Vector2 outward)
        {
            int count = Mathf.RoundToInt(burst.count * list.amount);
            float offset = Random.Range(0f, 360f);
            for (int i = 0; i < count && pieces.Count < MaxPieces; i++)
            {
                float along = count > 1 ? i / (count - 1f) * 2f - 1f : 0f; // 왼쪽 끝 -1, 오른쪽 끝 1
                Vector2 position, direction;
                switch (burst.pattern)
                {
                    case FxPattern_HTY.Up:
                        direction = Rotate(Vector2.up, Random.Range(-28f, 28f));
                        position = center + new Vector2(Random.Range(-0.5f, 0.5f) * half.x, half.y * 0.8f);
                        break;
                    case FxPattern_HTY.Ring:
                        direction = Rotate(Vector2.right, offset + i * 360f / count);
                        position = center + direction * (Mathf.Min(half.x, half.y) * 0.5f);
                        break;
                    case FxPattern_HTY.Rise:
                        direction = Rotate(Vector2.up, Random.Range(-15f, 15f));
                        position = center + new Vector2(Random.Range(-0.8f, 0.8f) * half.x, Random.Range(-0.2f, 0.8f) * half.y);
                        break;
                    case FxPattern_HTY.Chain:
                        direction = Rotate(Vector2.up, Random.Range(-35f, 35f));
                        position = center + new Vector2(along * half.x * 0.85f, Random.Range(-0.3f, 0.3f) * half.y);
                        break;
                    case FxPattern_HTY.Sides:
                        float side = i % 2 == 0 ? -1f : 1f;
                        direction = Rotate(new Vector2(side, 0f), side * Random.Range(10f, 45f));
                        position = center + new Vector2(side * half.x * 0.4f, Random.Range(-0.3f, 0.5f) * half.y);
                        break;
                    case FxPattern_HTY.Still:
                        direction = Vector2.up;
                        position = center;
                        break;
                    case FxPattern_HTY.Drip:
                        direction = Vector2.down;
                        position = center + new Vector2((along + Random.Range(-0.15f, 0.15f)) * half.x * 0.85f, Random.Range(-0.4f, 0.3f) * half.y);
                        break;
                    default:
                        direction = outward != Vector2.zero ? Rotate(outward, Random.Range(-70f, 70f)) : Rotate(Vector2.right, Random.Range(0f, 360f));
                        position = center + Vector2.Scale(direction, half) * 0.7f;
                        break;
                }
                pieces.Add(new Piece
                {
                    burst = burst,
                    position = position,
                    velocity = direction * Pick(burst.speed),
                    size = Pick(burst.size) * list.scale,
                    life = Mathf.Max(0.05f, Pick(burst.life)),
                    angle = burst.spin > 0f ? Random.Range(0f, 360f) : 0f,
                    spin = burst.spin * Random.Range(0.5f, 1f) * (Random.value < 0.5f ? -1f : 1f),
                    sway = Random.Range(0f, Mathf.PI * 2f),
                    age = -burst.delay - burst.interval * i,
                    color = Color.Lerp(burst.colorA, burst.colorB, Random.value)
                });
            }
        }

        void LateUpdate()
        {
            if (mesh == null || (pieces.Count == 0 && mesh.vertexCount == 0)) return;
            float deltaTime = Mathf.Min(Time.deltaTime, 0.05f);
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                Piece piece = pieces[i];
                piece.age += deltaTime;
                if (piece.age >= piece.life)
                {
                    // 순서는 상관없으므로 맨 뒤의 것을 옮겨 와 빠르게 지운다.
                    pieces[i] = pieces[pieces.Count - 1];
                    pieces.RemoveAt(pieces.Count - 1);
                    continue;
                }
                if (piece.age > 0f)
                {
                    Move(ref piece, deltaTime);
                    Draw(piece);
                }
                pieces[i] = piece;
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            vertices.Clear();
            colors.Clear();
            uvs.Clear();
            triangles.Clear();
        }

        static void Move(ref Piece piece, float deltaTime)
        {
            FoodBurst_HTY burst = piece.burst;
            piece.velocity *= Mathf.Exp(-burst.drag * deltaTime);
            piece.velocity.y -= burst.gravity * deltaTime;
            if (burst.pattern == FxPattern_HTY.Rise) piece.velocity.x += Mathf.Cos(piece.age * SwaySpeed + piece.sway) * SwayPower * deltaTime;
            piece.position += piece.velocity * deltaTime;
            if (burst.faceVelocity && piece.velocity != Vector2.zero)
                piece.angle = Mathf.Atan2(piece.velocity.y, piece.velocity.x) * Mathf.Rad2Deg + 90f; // 그림의 아래쪽이 앞을 향한다
            else piece.angle += piece.spin * deltaTime;
        }

        void Draw(Piece piece)
        {
            float progress = piece.age / piece.life;
            float size = piece.size * Mathf.Lerp(1f, piece.burst.grow, progress) * Mathf.Clamp01(piece.age / PopTime);
            Color color = piece.color.linear; // 메시의 색은 SpriteRenderer와 달리 자동으로 변환되지 않는다
            color.a *= Mathf.Clamp01((1f - progress) / 0.35f);

            Vector2 right = Rotate(Vector2.right, piece.angle) * (size * 0.5f);
            Vector2 up = new Vector2(-right.y, right.x);
            int index = (int)piece.burst.shape;
            var uv = new Vector2(index % AtlasSize, AtlasSize - 1 - index / AtlasSize) / AtlasSize;
            const float Cell = 1f / AtlasSize;

            int first = vertices.Count;
            AddVertex(piece.position - right - up, uv, color);
            AddVertex(piece.position - right + up, uv + new Vector2(0f, Cell), color);
            AddVertex(piece.position + right + up, uv + new Vector2(Cell, Cell), color);
            AddVertex(piece.position + right - up, uv + new Vector2(Cell, 0f), color);
            triangles.Add(first);
            triangles.Add(first + 1);
            triangles.Add(first + 2);
            triangles.Add(first);
            triangles.Add(first + 2);
            triangles.Add(first + 3);
        }

        void AddVertex(Vector2 position, Vector2 uv, Color color)
        {
            vertices.Add(new Vector3(position.x, position.y, -FrontDistance));
            uvs.Add(uv);
            colors.Add(color);
        }

        static float Pick(Vector2 range) => Random.Range(range.x, range.y);

        static Vector2 Rotate(Vector2 vector, float degrees) => Quaternion.Euler(0f, 0f, degrees) * vector;
    }
}
