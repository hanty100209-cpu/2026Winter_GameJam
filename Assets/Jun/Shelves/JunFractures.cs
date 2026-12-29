using System.Collections;
using UnityEngine;
using Object = UnityEngine.Object;

// 금은 저장된 손상 분포에서 다시 그린다. 무작위 음식 배치용 난수 상태는 건드리지 않는다.
internal sealed class JunFractures
{
    readonly JunShelf owner;
    readonly Material material;
    readonly Vector2 size, offset;
    readonly float front;
    SpriteRenderer face;
    Texture2D image;
    Sprite sprite, chip;
    Color32[] pixels;
    int w, h, start, end;
    const int TilePixels = 96;
    static readonly Color32 Dark = new Color32(25, 31, 36, 255);
    static readonly Color32 Light = new Color32(227, 233, 194, 255);

    public JunFractures(Transform parent, Material shared, Vector2 size, Vector2 offset, float z)
    {
        owner = parent.GetComponent<JunShelf>();
        material = shared;
        this.size = size;
        this.offset = offset;
        front = z;
    }

    SpriteRenderer NewSprite(string name, Sprite data)
    {
        var go = new GameObject(name);
        go.transform.SetParent(owner.transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sharedMaterial = material;
        r.sprite = data;
        r.sortingOrder = 8;
        return r;
    }

    void Create(int cells)
    {
        w = cells * TilePixels;
        h = Mathf.Max(14, Mathf.RoundToInt(size.y * 60f));
        image = new Texture2D(w, h, TextureFormat.RGBA32, false) {
            filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
        };
        pixels = new Color32[w * h];
        sprite = Sprite.Create(image, new Rect(0, 0, w, h), Vector2.one * .5f, 1f, 0, SpriteMeshType.FullRect);
        face = NewSprite("Stress", sprite);
        face.transform.localPosition = new Vector3(offset.x, offset.y, front);
        face.transform.localScale = new Vector3(size.x / w, size.y / h, 1);
        chip = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one * .5f, 1f, 0, SpriteMeshType.FullRect);
    }

    void Pixel(int x, int y, Color32 ink)
    {
        if (x >= start && y >= 0 && x < end && y < h) pixels[y * w + x] = ink;
    }

    void Line(Vector2 a, Vector2 b, bool thick)
    {
        int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b)));
        for (int i = 0; i <= n; i++)
        {
            Vector2 p = Vector2.Lerp(a, b, (float)i / n);
            int x = Mathf.RoundToInt(p.x), y = Mathf.RoundToInt(p.y);
            Pixel(x + 1, y, new Color32(245, 250, 232, 165));
            Pixel(x, y, Dark);
            if (thick) Pixel(x - 1, y, Dark);
        }
    }

    // 같은 금이 점차 갈라진다. 모든 픽셀은 해당 타일 안에서만 그린다.
    public void Draw(byte[] damage, byte[] origins)
    {
        if (image == null) Create(damage.Length);
        System.Array.Clear(pixels, 0, pixels.Length);
        bool visible = false;
        for (int i = 0; i < damage.Length; i++)
        {
            if (damage[i] == 0 || damage[i] == byte.MaxValue) continue;
            visible = true;
            start = i * TilePixels + 3;
            end = (i + 1) * TilePixels - 3;
            float t = damage[i] / 255f;
            float x = (i + origins[i] / 255f) * TilePixels;
            int side = origins[i] < 128 ? 1 : -1;
            var rng = new System.Random(617 * i + origins[i]);
            Vector2 p = new Vector2(x, h - 1);
            for (int j = 0; j < 7; j++)
            {
                float progress = Mathf.Clamp01(t * 7.5f + .85f - j);
                if (progress <= 0f) break;
                float shift = side * (j % 2 == 0 ? rng.Next(5, 10) : -rng.Next(2, 6));
                Vector2 q = p + new Vector2(shift, -h / 7f);
                Line(p, Vector2.Lerp(p, q, progress), true);
                if (j == 1 || j == 3 || j == 5)
                {
                    int sign = j == 3 ? -side : side;
                    float branch = Mathf.Clamp01(t * 2.8f - j * .32f);
                    Vector2 fork = p + new Vector2(sign * 8, -2);
                    if (branch > 0) Line(p, Vector2.Lerp(p, fork, branch), false);
                    if (branch >= 1f)
                    {
                        Vector2 bend = fork + new Vector2(sign * 4, -5);
                        Line(fork, bend, false);
                        Line(bend, bend + new Vector2(sign * 9f, -2), false);
                    }
                }
                p = q;
            }
        }
        face.enabled = visible;
        if (!visible) return;
        image.SetPixels32(pixels);
        image.Apply(false);
    }

    public void Scatter(Vector2 world, bool opened) => owner.StartCoroutine(Chips(world, opened));

    IEnumerator Chips(Vector2 world, bool opened)
    {
        int count = opened ? 11 : 5;
        var pieces = new Transform[count];
        var speeds = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            var r = NewSprite("Chip", chip);
            r.color = i % 3 == 0 ? Light : new Color32(107, 140, 139, 255);
            pieces[i] = r.transform;
            pieces[i].position = new Vector3(world.x, world.y, face.transform.position.z - .04f);
            pieces[i].localScale = new Vector3(.05f + i % 4 * .04f, .075f, 1f) * (opened ? 1.4f : 1f);
            speeds[i] = new Vector2(Mathf.Sin(i * 4f) * 3f, 1.2f + i % 4 * .7f);
        }
        for (float t = 0; t < .44f; t += Time.deltaTime)
        {
            for (int i = 0; i < count; i++)
            {
                speeds[i].y -= 18f * Time.deltaTime;
                pieces[i].position += (Vector3)speeds[i] * Time.deltaTime;
                pieces[i].Rotate(0, 0, (i % 2 == 0 ? 470 : -340) * Time.deltaTime);
                if (t > .22f) pieces[i].localScale *= Mathf.Exp(-10f * Time.deltaTime);
            }
            yield return null;
        }
        foreach (var piece in pieces) Object.Destroy(piece.gameObject);
    }

    public void Dispose()
    {
        if (sprite != null) Object.Destroy(sprite);
        if (image != null) Object.Destroy(image);
        if (chip != null) Object.Destroy(chip);
    }
}
