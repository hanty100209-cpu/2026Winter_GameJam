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

    const float Pitch = .08f;
    const int Broken = 255;
    readonly List<BoxCollider2D> boxes = new List<BoxCollider2D>();
    readonly List<Vector2> spans = new List<Vector2>();
    Vector2 size, offset;
    float step, radius;
    int hits;
    byte[] wear;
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
        radius = width * .5f;
        wear = new byte[Mathf.CeilToInt(size.x / Pitch)];
        step = size.x / wear.Length;
        marks = new JunFractures(transform, material, size, offset,
            transform.InverseTransformPoint(model.GetComponent<Renderer>().bounds.min).z - .012f);
        if (string.IsNullOrEmpty(saved)) return;
        try
        {
            byte[] restored = Convert.FromBase64String(saved);
            if (restored.Length != wear.Length) return;
            wear = restored;
            Damaged = true;
            Refresh(Array.IndexOf(wear, (byte)Broken) >= 0);
        }
        catch (FormatException) { Debug.LogWarning("잘못된 선반 기록 " + id, this); }
    }

    public string Encode() => Convert.ToBase64String(wear);

    // 직격부 주위에는 약한 피해가 누적되고, 이웃한 파손 부위는 합쳐진다.
    public void Strike(Vector2 world)
    {
        float x = transform.InverseTransformPoint(world).x - offset.x + size.x * .5f;
        bool opened = false;
        for (int i = 0; i < wear.Length; i++)
        {
            if (wear[i] == Broken) continue;
            float distance = Mathf.Abs((i + .5f) * step - x);
            float weight = 1f - Mathf.InverseLerp(radius, radius + .65f, distance);
            if (weight <= 0f) continue;
            int total = wear[i] + Mathf.CeilToInt(weight * Broken / hits);
            wear[i] = (byte)Mathf.Min(Broken, total);
            if (total >= Broken) opened = true;
        }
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
            JunShelfCut.Rebuild(cutSource, cut, transform.worldToLocalMatrix * model.transform.localToWorldMatrix, spans);
            model.sharedMesh = cut;
            model.GetComponent<Renderer>().enabled = spans.Count > 0;
            Physics2D.SyncTransforms();
        }
        marks.Draw(wear);
    }

    void OnDestroy()
    {
        if (cut != null) Destroy(cut);
        marks?.Dispose();
    }
}
