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

    // Bulkhead.asset의 중앙을 포함한 31개 독립 패널. 간이 선반은 폭에 따라 나눈다.
    const int FloorPanels = 31;
    const string Format = "T1:";
    const int Broken = 255;
    readonly List<BoxCollider2D> boxes = new List<BoxCollider2D>();
    readonly List<Vector2> spans = new List<Vector2>();
    Vector2 size, offset;
    float step;
    int hits;
    byte[] wear, origins;
    MeshFilter model;
    Mesh cut;
    JunFractures marks;

    public void Initialize(Material material, int strength, float width, string saved)
    {
        var box = GetComponent<BoxCollider2D>();
        boxes.Add(box);
        size = box.size;
        offset = box.offset;
        model = GetComponentInChildren<MeshFilter>();
        hits = Mathf.Clamp(strength, 2, 100);
        int count = isFloor ? FloorPanels : Mathf.Max(1, Mathf.RoundToInt(size.x / width));
        wear = new byte[count];
        origins = new byte[count];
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

    public void Strike(Vector2 world)
    {
        float x = transform.InverseTransformPoint(world).x - offset.x + size.x * .5f;
        int index = Mathf.Clamp(Mathf.FloorToInt(x / step), 0, wear.Length - 1);
        // 열린 틈 쪽에서 모서리를 때리면 실제로 맞은 쪽의 타일을 선택한다.
        if (wear[index] == Broken)
        {
            index += x < (index + .5f) * step ? -1 : 1;
            if (index < 0 || index >= wear.Length || wear[index] == Broken) return;
        }
        if (wear[index] == 0)
            origins[index] = (byte)Mathf.RoundToInt(255f * Mathf.Clamp(x / step - index, .15f, .85f));
        wear[index] = (byte)Mathf.Min(Broken, wear[index] + Mathf.CeilToInt((float)Broken / hits));
        bool opened = wear[index] == Broken;
        Damaged = true;
        Refresh(opened);
        marks.Scatter(world, opened);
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
