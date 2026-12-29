using System;
using System.Collections.Generic;
using UnityEngine;

// 음식 배치가 Awake에서 벽을 조회하기 전에 통로부터 복원한다.
// 칸마다의 단단함은 JunBalance의 층 표에 있다.
[DefaultExecutionOrder(-1000)]
public sealed class JunShelfSystem : MonoBehaviour
{
    [SerializeField] GameObject cutsceneFridge;
    public GameObject CutsceneFridge => cutsceneFridge;
    [SerializeField] Material fractureMaterial;
    [SerializeField, Min(.25f)] float openingWidth = 1.6f;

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
            panel.Initialize(fractureMaterial, openingWidth, saved?.damage);
        }
        Physics2D.SyncTransforms();
    }

    /// <summary>지금까지 길이 뚫린 가장 깊은 층. 맨 위가 0이다.</summary>
    public int OpenFloor
    {
        get
        {
            int open = 0;
            while (true)
            {
                bool isOpened = false;
                foreach (var panel in panels)
                {
                    if (!panel.IsFloor || !panel.IsOpened) continue;
                    if (JunZones.FloorAt(panel.transform.position.y - 1f) == open + 1) isOpened = true;
                }
                if (!isOpened) return open;
                open++;
            }
        }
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
