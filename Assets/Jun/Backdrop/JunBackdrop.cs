using System;
using UnityEngine;

/// <summary>
/// 냉장고 안쪽 벽. 텍스처 없이 큰 삼각형의 꼭짓점마다 색을 주고 그 사이를 부드럽게 섞는다.
/// 일부러 흐릿하고 어둡게 두어서 음식과 곰팡이가 앞으로 나와 보이게 한다. 조명은 받지 않는다.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class JunBackdrop : MonoBehaviour
{
    [Serializable]
    struct Floor
    {
        [JunLabel("색")] public Color color;
        [JunLabel("아래 끝 높이", "이 층 바닥의 월드 y. 두꺼운 칸막이 높이에 맞춘다")] public float bottom;
    }

    static readonly int BrightnessId = Shader.PropertyToID("_Brightness");

    [SerializeField, JunLabel("밝기", "0이면 완전히 검다")] float brightness = 1f;
    [SerializeField, JunLabel("얼룩 세기", "0이면 층마다 단색이 된다. 0~1")] float variation = 0.42f;
    [SerializeField, JunLabel("얼룩 모양 번호", "숫자를 바꾸면 얼룩의 모양이 바뀐다")] int seed = 21;
    [SerializeField, JunLabel("면 크기", "삼각형 하나의 대략적인 크기 (월드 단위)")] float cellSize = 4.2f;
    [SerializeField, JunLabel("층 (위에서부터)")] Floor[] floors =
    {
        new Floor { color = new Color32(38, 50, 49, 255), bottom = 14.25f },
        new Floor { color = new Color32(32, 47, 46, 255), bottom = -6.64f },
        new Floor { color = new Color32(33, 41, 46, 255), bottom = -30.15f },
        new Floor { color = new Color32(33, 46, 58, 255), bottom = -49.6f },
    };
    [SerializeField, JunLabel("벽 너비")] float width = 49.2f;
    [SerializeField, JunLabel("맨 위 높이")] float top = 38f;
    [SerializeField, JunLabel("앞쪽 z")] float front = 0.05f;
    [SerializeField, JunLabel("뒤쪽 z")] float back = 2.85f;

    Mesh mesh;
    MaterialPropertyBlock block;

    void OnEnable()
    {
        mesh = new Mesh { name = "Backdrop", hideFlags = HideFlags.HideAndDontSave };
        GetComponent<MeshFilter>().sharedMesh = mesh;
        Build();
    }

    void OnDisable()
    {
        if (Application.isPlaying) Destroy(mesh);
        else DestroyImmediate(mesh);
    }

    void OnValidate()
    {
        brightness = Mathf.Max(0f, brightness);
        variation = Mathf.Clamp01(variation);
        cellSize = Mathf.Clamp(cellSize, 2f, 25f);
        if (mesh != null) Build();
    }

    void Build()
    {
        block ??= new MaterialPropertyBlock();
        block.SetFloat(BrightnessId, brightness);
        GetComponent<MeshRenderer>().SetPropertyBlock(block);
        mesh.Clear();
        if (floors == null || floors.Length == 0) return;

        // 바깥 한 줄은 앞으로 꺾여서 옆벽, 천장, 바닥이 된다.
        int columns = Mathf.Max(2, Mathf.RoundToInt(width / cellSize)) + 2;
        float[] heights = RowHeights(out int[] floorOf, out bool[] isEdge);
        int rows = heights.Length - 1;
        var vertices = new Vector3[(columns + 1) * (rows + 1)];
        var colors = new Color[vertices.Length];
        var random = new System.Random(seed);
        float Roll(float range) => ((float)random.NextDouble() * 2f - 1f) * range;

        for (int row = 0; row <= rows; row++)
        for (int column = 0; column <= columns; column++)
        {
            bool isFront = row == 0 || row == rows || column == 0 || column == columns;
            bool isCorner = !isFront && (row == 1 || row == rows - 1 || column == 1 || column == columns - 1);
            float x = (Mathf.Clamp(column - 1, 0, columns - 2) / (float)(columns - 2) - 0.5f) * width;
            float y = heights[row];
            float shiftX = Roll(cellSize * 0.25f), shiftY = Roll(cellSize * 0.15f), shade = 1f + Roll(variation);
            if (!isFront && !isCorner)
            {
                x += shiftX;
                y += shiftY;
            }

            int floor = floorOf[row];
            Color color = floors[floor].color;
            if (isEdge[row]) color = Color.Lerp(color, floors[Mathf.Min(floor + 1, floors.Length - 1)].color, 0.5f) * 0.8f;
            color *= shade * (isFront ? 0.4f : isCorner ? 0.65f : 1f);
            color.a = 1f;

            int index = row * (columns + 1) + column;
            vertices[index] = new Vector3(x, y, isFront ? front : back);
            colors[index] = color;
        }

        var triangles = new int[rows * columns * 6];
        int next = 0;
        for (int row = 0; row < rows; row++)
        for (int column = 0; column < columns; column++)
        {
            int a = row * (columns + 1) + column, b = a + 1, d = a + columns + 1, c = d + 1;
            // 대각선 방향을 번갈아 바꿔서 한쪽으로 쏠린 결이 생기지 않게 한다.
            bool flip = (row + column) % 2 == 0;
            foreach (int index in flip ? new[] { a, b, d, b, c, d } : new[] { a, b, c, a, c, d }) triangles[next++] = index;
        }

        mesh.vertices = vertices;
        mesh.colors = colors;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
    }

    /// <summary>위에서부터 꼭짓점 줄의 높이. 층이 바뀌는 높이에는 꼭 한 줄을 두어 경계가 칸막이 뒤에 오게 한다.</summary>
    float[] RowHeights(out int[] floorOf, out bool[] isEdge)
    {
        var heights = new System.Collections.Generic.List<float> { top, top };
        var floorList = new System.Collections.Generic.List<int> { 0, 0 };
        var edges = new System.Collections.Generic.List<bool> { false, false };
        float start = top;
        for (int floor = 0; floor < floors.Length; floor++)
        {
            float end = floors[floor].bottom;
            int steps = Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(start - end) / cellSize));
            for (int step = 1; step <= steps; step++)
            {
                heights.Add(Mathf.Lerp(start, end, step / (float)steps));
                floorList.Add(floor);
                edges.Add(step == steps && floor < floors.Length - 1);
            }
            start = end;
        }
        heights.Add(start);
        floorList.Add(floors.Length - 1);
        edges.Add(false);
        floorOf = floorList.ToArray();
        isEdge = edges.ToArray();
        return heights.ToArray();
    }
}
