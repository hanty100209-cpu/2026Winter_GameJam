using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider2D))]
public sealed class JunShelf : MonoBehaviour
{
    [SerializeField] string id;
    [SerializeField] bool isFloor;
    [Tooltip("원본 FBX의 읽기 설정을 건드리지 않고 절단할 수 있는 동일 형상")]
    [SerializeField] Mesh cutSource;
    public bool IsFloor => isFloor;
    public string Id => id;
    public bool Damaged { get; private set; }

    /// <summary>뿌리가 파는 동안 가끔 (위치, 칸이 닳은 정도 0~1).</summary>
    public static event Action<Vector2, float> Dug;
    /// <summary>한 칸이 뚫렸을 때 (선반, 위치, 이 선반에 처음 난 구멍인지).</summary>
    public static event Action<JunShelf, Vector2, bool> Opened;

    // Bulkhead.asset의 중앙을 포함한 31개 독립 패널. 간이 선반은 폭에 따라 나눈다.
    const int FloorPanels = 31;
    const string Format = "T1:";
    const int Broken = 255;
    readonly List<BoxCollider2D> boxes = new List<BoxCollider2D>();
    readonly List<Vector2> spans = new List<Vector2>();
    Vector2 size, offset;
    float step;
    byte[] wear, origins; // 금 간 정도. 255면 뚫린 칸이다
    float[] hurt;         // 칸마다 지금까지 받은 피해
    float nextChips;
    MeshFilter model;
    Mesh cut;
    JunFractures marks;

    public void Initialize(Material material, float width, string saved)
    {
        var box = GetComponent<BoxCollider2D>();
        boxes.Add(box);
        size = box.size;
        offset = box.offset;
        model = GetComponentInChildren<MeshFilter>();
        int count = isFloor ? FloorPanels : Mathf.Max(1, Mathf.RoundToInt(size.x / width));
        wear = new byte[count];
        origins = new byte[count];
        hurt = new float[count];
        step = size.x / wear.Length;
        marks = new JunFractures(transform, material, size, offset,
            transform.InverseTransformPoint(model.GetComponent<Renderer>().bounds.min).z - .012f);
        if (string.IsNullOrEmpty(saved)) return;
        try
        {
            if (saved.StartsWith(Format, StringComparison.Ordinal))
            {
                byte[] data = Convert.FromBase64String(saved.Substring(Format.Length));
                if (data.Length != 2 * count) return;
                Array.Copy(data, wear, count);
                Array.Copy(data, count, origins, 0, count);
            }
            else ImportOldDamage(Convert.FromBase64String(saved));
            for (int i = 0; i < count; i++) hurt[i] = Hp * wear[i] / Broken;
            Damaged = true;
            Refresh(Array.IndexOf(wear, (byte)Broken) >= 0);
        }
        catch (FormatException) { Debug.LogWarning("잘못된 선반 기록 " + id, this); }
    }

    public string Encode()
    {
        var data = new byte[wear.Length * 2];
        wear.CopyTo(data, 0);
        origins.CopyTo(data, wear.Length);
        return Format + Convert.ToBase64String(data);
    }

    // 예전 저장은 타격 바깥에 약한 피해가 퍼진다. 구멍 옆의 잔여 피해는 옮기지 않는다.
    void ImportOldDamage(byte[] old)
    {
        if (old.Length != Mathf.CeilToInt(size.x / .08f)) return;
        int i = 0;
        while (i < old.Length)
        {
            if (old[i] == 0) { i++; continue; }
            int start = i;
            byte max = 0;
            while (i < old.Length && old[i] != 0)
            {
                if (old[i] > max) max = old[i];
                i++;
            }
            int first = Array.IndexOf(old, max, start, i - start);
            int last = Array.LastIndexOf(old, max, i - 1, i - start);
            float pitch = (float)old.Length / wear.Length;
            int middle = (int)((first + last + 1) * .5f / pitch);
            for (int t = 0; t < wear.Length; t++)
            {
                int sample = (int)((t + .5f) * pitch);
                if (t != middle && old[sample] < max) continue;
                wear[t] = max;
                origins[t] = 128;
            }
        }
    }

    /// <summary>칸 하나의 단단함. 층과 층 사이의 칸막이는 아래층의 값을 쓴다.</summary>
    float Hp
    {
        get
        {
            float hp = isFloor ? JunZones.At(transform.TransformPoint(offset).y - 1f).floorHp : JunZones.At(transform.TransformPoint(offset).y).shelfHp;
            return Mathf.Max(0.1f, hp);
        }
    }

    public bool IsOpened => Array.IndexOf(wear, (byte)Broken) >= 0;
    public bool IsSolid(int tile) => wear[tile] != Broken;
    /// <summary>칸이 닳은 정도 (0~1).</summary>
    public float GetWorn(int tile) => wear[tile] == Broken ? 1f : Mathf.Clamp01(hurt[tile] / Hp);

    /// <summary>world에 있는 칸. 이미 뚫린 칸의 모서리면 바로 옆의 남은 칸을 고른다.</summary>
    public int TileAt(Vector2 world)
    {
        float x = transform.InverseTransformPoint(world).x - offset.x + size.x * .5f;
        int tile = Mathf.Clamp(Mathf.FloorToInt(x / step), 0, wear.Length - 1);
        if (wear[tile] != Broken) return tile;
        int next = Mathf.Clamp(tile + (x < (tile + .5f) * step ? -1 : 1), 0, wear.Length - 1);
        return next;
    }

    /// <summary>한 칸을 amount만큼 깎는다. 단단함만큼 깎이면 뚫린다.</summary>
    public void Dig(int tile, float amount, Vector2 world)
    {
        if (wear[tile] == Broken) return;
        if (wear[tile] == 0)
        {
            float x = transform.InverseTransformPoint(world).x - offset.x + size.x * .5f;
            origins[tile] = (byte)Mathf.RoundToInt(255f * Mathf.Clamp(x / step - tile, .15f, .85f));
        }
        hurt[tile] += amount;
        bool opened = hurt[tile] >= Hp;
        bool isFirst = opened && !IsOpened;
        byte next = opened ? (byte)Broken : (byte)Mathf.Clamp(Mathf.FloorToInt(hurt[tile] / Hp * Broken), 1, Broken - 1);
        Damaged = true;
        if (opened || next - wear[tile] >= 4 || wear[tile] == 0)
        {
            wear[tile] = next;
            Refresh(opened);
        }
        if (!opened && Time.time < nextChips) return;
        nextChips = Time.time + .25f;
        marks.Scatter(world, opened);
        if (opened) Opened?.Invoke(this, world, isFirst);
        else Dug?.Invoke(world, GetWorn(tile));
    }

    float Edge(int index) => offset.x - size.x * .5f + index * step;

    void Refresh(bool changedShape)
    {
        if (changedShape)
        {
            spans.Clear();
            int i = 0;
            while (i < wear.Length)
            {
                if (wear[i] == Broken) { i++; continue; }
                int first = i;
                while (i < wear.Length && wear[i] < Broken) i++;
                spans.Add(new Vector2(Edge(first), Edge(i)));
            }
            while (boxes.Count < spans.Count) boxes.Add(gameObject.AddComponent<BoxCollider2D>());
            for (int n = 0; n < boxes.Count; n++)
            {
                var box = boxes[n];
                box.enabled = n < spans.Count;
                if (!box.enabled) continue;
                Vector2 span = spans[n];
                box.offset = new Vector2((span.x + span.y) * .5f, offset.y);
                box.size = new Vector2(span.y - span.x, size.y);
            }
            if (cut == null) cut = new Mesh { name = "Fracture " + id };
            if (isFloor) JunShelfCut.SelectPanels(cutSource, cut, wear);
            else JunShelfCut.Rebuild(cutSource, cut, transform.worldToLocalMatrix * model.transform.localToWorldMatrix, spans);
            model.sharedMesh = cut;
            model.GetComponent<Renderer>().enabled = spans.Count > 0;
            Physics2D.SyncTransforms();
        }
        marks.Draw(wear, origins);
    }

    void OnDestroy()
    {
        if (cut != null) Destroy(cut);
        marks?.Dispose();
    }
}
