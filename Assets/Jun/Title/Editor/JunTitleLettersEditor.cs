using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>도트 글꼴의 한 칸 한 칸을 두께 있는 블록으로 바꿔 자석 글자를 만든다.</summary>
[CustomEditor(typeof(JunTitleLetters))]
public class JunTitleLettersEditor : Editor
{
    const string Folder = "Assets/Jun/Title/Letters";
    const int FontSize = 12; // Galmuri11이 칸에 딱 맞는 크기

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        if (GUILayout.Button("글자 다시 만들기")) Build((JunTitleLetters)target);
    }

    public static void Build(JunTitleLetters letters)
    {
        for (int i = letters.transform.childCount - 1; i >= 0; i--)
            Undo.DestroyObjectImmediate(letters.transform.GetChild(i).gameObject);

        string[] lines = letters.title.Split(new[] { ' ', '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0) return;
        int longest = 0;
        foreach (string line in lines) longest = Mathf.Max(longest, line.Length);
        float size = Mathf.Min(letters.maxLetterSize, letters.area.width / longest, letters.area.height / lines.Length);

        Directory.CreateDirectory(Folder);
        var random = new System.Random(7);
        int index = 0;
        for (int row = 0; row < lines.Length; row++)
            for (int column = 0; column < lines[row].Length; column++)
            {
                char letter = lines[row][column];
                var center = new Vector2(
                    letters.area.center.x + (column - (lines[row].Length - 1) * 0.5f) * size,
                    letters.area.center.y - (row - (lines.Length - 1) * 0.5f) * size + ((float)random.NextDouble() - 0.5f) * size * 0.14f);
                float tilt = ((float)random.NextDouble() - 0.5f) * 13f;
                Create(letters, letter, center, tilt, size, letters.colors[index++ % letters.colors.Length]);
            }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(letters.gameObject.scene);
    }

    static void Create(JunTitleLetters letters, char letter, Vector2 center, float tilt, float size, Material color)
    {
        Mesh mesh = GetMesh(letters.font, letter);
        var magnet = new GameObject("Letter " + letter);
        Undo.RegisterCreatedObjectUndo(magnet, "Title Letters");
        magnet.transform.SetParent(letters.transform, false);
        // 메시의 원점은 글자 위쪽 가운데라, 거기를 축으로 달랑거린다.
        float scale = size * 0.98f / (FontSize + 2);
        magnet.transform.localScale = Vector3.one * scale;
        magnet.transform.localPosition = new Vector3(center.x, center.y - mesh.bounds.center.y * scale, 0f);
        magnet.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
        magnet.AddComponent<MeshFilter>().sharedMesh = mesh;
        magnet.AddComponent<MeshRenderer>().sharedMaterials = new[] { color, letters.backing };
        var box = magnet.AddComponent<BoxCollider>();
        box.center = mesh.bounds.center;
        box.size = mesh.bounds.size;
        magnet.AddComponent<JunTitleMagnet>().SetUp(box);
    }

    static Mesh GetMesh(Font font, char letter)
    {
        string path = $"{Folder}/Letter_{(int)letter:X4}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = mesh == null;
        if (isNew) mesh = new Mesh { name = $"Letter_{(int)letter:X4}" };

        // 뒤판은 글자보다 한 칸 넓어서, 떨어진 획도 한 덩어리로 이어 준다.
        bool[,] cells = Pad(ReadPixels(font, letter.ToString(), FontSize));
        bool[,] plate = Grow(cells);
        var vertices = new List<Vector3>();
        var front = new List<int>();
        var back = new List<int>();
        AddBlocks(cells, -2f, -0.8f, vertices, front);
        AddBlocks(plate, -0.8f, 0f, vertices, back);

        mesh.Clear();
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(front, 0);
        mesh.SetTriangles(back, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        if (isNew) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    /// <summary>글꼴로 그린 글을 칸으로 읽는다. [x, y]이고 y는 위로 갈수록 커진다.</summary>
    public static bool[,] ReadPixels(Font font, string text, int size)
    {
        font.RequestCharactersInTexture(text, size);
        Texture source = font.material.mainTexture;
        var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        var before = RenderTexture.active;
        Graphics.Blit(source, target);
        RenderTexture.active = target;
        var atlas = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, true);
        atlas.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
        atlas.Apply();
        RenderTexture.active = before;
        RenderTexture.ReleaseTemporary(target);

        int width = 0, bottom = int.MaxValue, top = int.MinValue;
        var infos = new List<CharacterInfo>();
        foreach (char c in text)
        {
            font.GetCharacterInfo(c, out CharacterInfo info, size);
            infos.Add(info);
            width += info.advance;
            bottom = Mathf.Min(bottom, info.minY);
            top = Mathf.Max(top, info.maxY);
        }
        var cells = new bool[width + 1, top - bottom];
        int pen = 0;
        foreach (CharacterInfo info in infos)
        {
            for (int x = 0; x < info.glyphWidth; x++)
                for (int y = 0; y < info.glyphHeight; y++)
                {
                    Vector2 uv = info.uvBottomLeft
                        + (info.uvBottomRight - info.uvBottomLeft) * ((x + 0.5f) / info.glyphWidth)
                        + (info.uvTopLeft - info.uvBottomLeft) * ((y + 0.5f) / info.glyphHeight);
                    int cx = pen + info.minX + x, cy = info.minY - bottom + y;
                    if (cx >= 0 && cx < cells.GetLength(0) && atlas.GetPixel((int)(uv.x * atlas.width), (int)(uv.y * atlas.height)).a > 0.5f)
                        cells[cx, cy] = true;
                }
            pen += info.advance;
        }
        DestroyImmediate(atlas);
        return cells;
    }

    static bool[,] Pad(bool[,] cells)
    {
        int width = cells.GetLength(0), height = cells.GetLength(1);
        var padded = new bool[width + 2, height + 2];
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++) padded[x + 1, y + 1] = cells[x, y];
        return padded;
    }

    static bool[,] Grow(bool[,] cells)
    {
        var grown = new bool[cells.GetLength(0), cells.GetLength(1)];
        for (int x = 0; x < grown.GetLength(0); x++)
            for (int y = 0; y < grown.GetLength(1); y++)
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        grown[x, y] |= Has(cells, x + dx, y + dy);
        return grown;
    }

    static bool Has(bool[,] cells, int x, int y) =>
        x >= 0 && y >= 0 && x < cells.GetLength(0) && y < cells.GetLength(1) && cells[x, y];

    // 앞면과, 옆 칸이 빈 옆면만 만든다. 앞은 -z.
    static void AddBlocks(bool[,] cells, float front, float back, List<Vector3> vertices, List<int> triangles)
    {
        int width = cells.GetLength(0), height = cells.GetLength(1);
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
            {
                if (!cells[x, y]) continue;
                float l = x - width * 0.5f, r = l + 1f, b = y - height, t = b + 1f;
                Quad(new Vector3(l, b, front), new Vector3(l, t, front), new Vector3(r, t, front), new Vector3(r, b, front));
                if (!Has(cells, x - 1, y)) Quad(new Vector3(l, b, back), new Vector3(l, t, back), new Vector3(l, t, front), new Vector3(l, b, front));
                if (!Has(cells, x + 1, y)) Quad(new Vector3(r, b, front), new Vector3(r, t, front), new Vector3(r, t, back), new Vector3(r, b, back));
                if (!Has(cells, x, y + 1)) Quad(new Vector3(l, t, front), new Vector3(l, t, back), new Vector3(r, t, back), new Vector3(r, t, front));
                if (!Has(cells, x, y - 1)) Quad(new Vector3(l, b, back), new Vector3(l, b, front), new Vector3(r, b, front), new Vector3(r, b, back));
            }

        void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
        {
            int start = vertices.Count;
            vertices.AddRange(new[] { p0, p1, p2, p3 });
            triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }
    }
}
