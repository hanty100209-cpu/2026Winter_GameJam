using System;
using System.Collections.Generic;
using UnityEngine;

// 음식 배치가 Awake에서 벽을 조회하기 전에 통로부터 복원한다.
[DefaultExecutionOrder(-1000)]
public sealed class JunShelfSystem : MonoBehaviour
{
    [SerializeField] KTH_MyceliumNetwork network;
    [SerializeField] GameObject cutsceneFridge;
    public GameObject CutsceneFridge => cutsceneFridge;
    [SerializeField] Material fractureMaterial;
    [SerializeField, Min(2)] int innerHits = 2;
    [SerializeField, Min(2)] int floorHits = 5;
    [SerializeField, Min(.25f)] float openingWidth = 1.6f;
    [SerializeField] bool enableRoot = true;

    [Serializable]
    class Record
    {
        public string id;
        public string damage;
    }

    [Serializable]
    class State { public List<Record> panels = new List<Record>(); }

    JunShelf[] panels;

    void Awake()
    {
        panels = GetComponentsInChildren<JunShelf>();
        string json = JCY.SaveData_JCY.Load(gameObject.scene.name)?.shelfDamage;
        State state = null;
        if (!string.IsNullOrEmpty(json))
        {
            try { state = JsonUtility.FromJson<State>(json); }
            catch (ArgumentException) { Debug.LogWarning("선반 기록을 읽지 못했습니다.", this); }
        }

        foreach (var panel in panels)
        {
            var saved = state?.panels?.Find(entry => entry.id == panel.Id);
            panel.Initialize(fractureMaterial, panel.IsFloor ? floorHits : innerHits, openingWidth, saved?.damage);
        }
        Physics2D.SyncTransforms();
    }

    void OnEnable()
    {
        if (enableRoot && network != null) network.RootHit += OnRootHit;
    }

    void OnDisable()
    {
        if (network != null) network.RootHit -= OnRootHit;
    }

    void OnRootHit(RaycastHit2D hit)
    {
        if (hit.collider.TryGetComponent(out JunShelf panel) && panel.transform.IsChildOf(transform))
            panel.Strike(hit.point);
    }

    public string Capture()
    {
        var state = new State();
        foreach (var panel in panels)
            if (panel.Damaged)
                state.panels.Add(new Record { id = panel.Id, damage = panel.Encode() });
        return JsonUtility.ToJson(state);
    }
}
