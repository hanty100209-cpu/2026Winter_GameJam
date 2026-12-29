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
    int w, h;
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
        w = cells * 2;
        h = Mathf.Max(6, Mathf.RoundToInt(size.y * 25f));
        image = new Texture2D(w, h, TextureFormat.RGBA32, false) {
            filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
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
        if (x >= 0 && y >= 0 && x < w && y < h) pixels[y * w + x] = ink;
    }

    void Crack(int x, int y, int dx, int dy, int length, int seed)
    {
        for (int i = 0; i < length; i++)
        {
            Pixel(x + 1, y, Light);
            Pixel(x, y, Dark);
            if (((seed >> (i % 13)) & 1) != 0) x += dx;
            if (i % 4 == 2) x -= dx;
            y += dy;
        }
    }

    public void Draw(byte[] damage)
    {
        if (image == null) Create(damage.Length);
        System.Array.Clear(pixels, 0, pixels.Length);
        for (int i = 0; i < damage.Length; i++)
        {
            int d = damage[i];
            if (d == 0 || d == 255) continue;
            int seed = (i + 31) * 17539;
            for (int y = 0; y < h; y++)
            {
                int grain = ((seed ^ (y * 4729)) >> 3) & 255;
                if (grain < d) Pixel(i * 2 + (y & 1), y, new Color32(27, 34, 39, (byte)(d / 2)));
            }
            if (i % 4 == 0 && d >= 36)
                Crack(i * 2, h - 1, (seed & 8) == 0 ? 1 : -1, -1, Mathf.Min(h, 2 + h * d / 200), seed);
            if (i % 5 == 1 && d > 80) Crack(i * 2, 0, -1, 1, h * d / 245 + 1, seed);
            if (i > 0 && damage[i - 1] == 255 || i + 1 < damage.Length && damage[i + 1] == 255)
            {
                int side = i > 0 && damage[i - 1] == 255 ? 1 : -1;
                for (int y = 0; y < h; y++)
                {
                    int k = (seed >> (y % 16)) & 3;
                    int x = 2 * i + (side < 0 ? 1 : 0);
                    for (int j = 0; j <= k; j++) Pixel(x + side * j, y, Dark);
                    Pixel(x + side * (k + 1), y, Light);
                }
            }
        }
        for (int x = 0; x < w; x++)
            if (damage[x / 2] == 255)
                for (int y = 0; y < h; y++) Pixel(x, y, default);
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
