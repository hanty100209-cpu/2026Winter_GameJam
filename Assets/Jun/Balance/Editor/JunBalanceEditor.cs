using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>밸런스를 한곳에서 고치는 인스펙터. 플레이 중에 고친 값도 바로 적용되고 그대로 저장된다.</summary>
[CustomEditor(typeof(JunBalance))]
public class JunBalanceEditor : Editor
{
    private static readonly (string field, string title)[] Sections =
    {
        (nameof(JunBalance.day), "하루: 수분, 사람, 메뉴"),
        (nameof(JunBalance.mold), "줄기"),
        (nameof(JunBalance.root), "뿌리"),
        (nameof(JunBalance.infect), "감염"),
        (nameof(JunBalance.spore), "포자"),
        (nameof(JunBalance.mushroom), "버섯"),
        (nameof(JunBalance.chain), "연쇄"),
        (nameof(JunBalance.events), "이벤트")
    };

    private static readonly string[] ZoneFields = { "name", "floorHp", "shelfHp", "reward", "grow", "infect" };
    private static readonly string[] ZoneTitles = { "층", "층 벽 단단함", "선반 단단함", "영양 (배)", "성장 (배)", "감염 (배)" };
    private static readonly string[] FoodFields = { "id", "name", "nutrition", "moisture", "lost", "shell", "range" };
    private static readonly string[] FoodTitles = { "ID", "이름", "영양", "수분", "승객 피해", "껍질", "감염 범위 (배)" };

    private readonly HashSet<string> openNodes = new HashSet<string>(); // 펼쳐 둔 노드
    private string search = "";

    [MenuItem("Jun/밸런스 열기")]
    private static void Open()
    {
        Selection.activeObject = JunBalance.Current;
        EditorGUIUtility.PingObject(JunBalance.Current);
    }

    public override void OnInspectorGUI()
    {
        EditorGUILayout.HelpBox("플레이 중에 고쳐도 바로 적용되고, 멈춰도 값이 남습니다.", MessageType.Info);
        serializedObject.Update();
        foreach ((string field, string title) in Sections)
        {
            if (!Fold(field, title)) continue;
            DrawChildren(serializedObject.FindProperty(field));
        }
        if (Fold("zones", "층마다 다른 값 (위에서부터)"))
            DrawTable(serializedObject.FindProperty("zones"), ZoneFields, ZoneTitles, null);
        if (Fold("foods", "음식"))
        {
            search = EditorGUILayout.TextField("찾기", search);
            DrawTable(serializedObject.FindProperty("foods"), FoodFields, FoodTitles, search);
        }
        bool showNodes = Fold("nodes", "노드와 가격");
        if (showNodes)
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty("tree"), new GUIContent("노드 트리"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("priceScale"), new GUIContent("모든 가격에 곱하기"));
        }
        serializedObject.ApplyModifiedProperties();
        var tree = ((JunBalance)target).tree;
        if (showNodes && tree != null) DrawNodes(tree);
    }

    private static bool Fold(string key, string title)
    {
        key = "JunBalance." + key;
        bool isOpen = SessionState.GetBool(key, false);
        bool next = EditorGUILayout.Foldout(isOpen, title, true, EditorStyles.foldoutHeader);
        if (next != isOpen) SessionState.SetBool(key, next);
        return next;
    }

    private static void DrawChildren(SerializedProperty parent)
    {
        float width = EditorGUIUtility.labelWidth;
        EditorGUIUtility.labelWidth = Mathf.Max(width, 230f);
        EditorGUI.indentLevel++;
        SerializedProperty end = parent.GetEndProperty();
        SerializedProperty child = parent.Copy();
        for (bool isNext = child.NextVisible(true); isNext && !SerializedProperty.EqualContents(child, end); isNext = child.NextVisible(false))
            EditorGUILayout.PropertyField(child, true);
        EditorGUI.indentLevel--;
        EditorGUIUtility.labelWidth = width;
        EditorGUILayout.Space(6f);
    }

    /// <summary>한 줄에 하나씩 표로 그린다. filter가 있으면 이름이나 ID에 그 글자가 든 줄만 보인다.</summary>
    private static void DrawTable(SerializedProperty list, string[] fields, string[] titles, string filter)
    {
        Rect header = EditorGUILayout.GetControlRect();
        for (int i = 0; i < titles.Length; i++) GUI.Label(GetCell(header, i, titles.Length), titles[i], EditorStyles.miniBoldLabel);
        for (int i = 0; i < list.arraySize; i++)
        {
            SerializedProperty row = list.GetArrayElementAtIndex(i);
            if (!string.IsNullOrEmpty(filter) && !row.FindPropertyRelative("name").stringValue.Contains(filter)
                && row.FindPropertyRelative("id").stringValue.IndexOf(filter, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            Rect line = EditorGUILayout.GetControlRect();
            for (int k = 0; k < fields.Length; k++) EditorGUI.PropertyField(GetCell(line, k, fields.Length), row.FindPropertyRelative(fields[k]), GUIContent.none);
            if (!GUI.Button(new Rect(line.xMax - RemoveWidth, line.y, RemoveWidth, line.height), "-")) continue;
            list.DeleteArrayElementAtIndex(i);
            break;
        }
        if (GUILayout.Button("줄 추가")) list.InsertArrayElementAtIndex(list.arraySize);
        EditorGUILayout.Space(6f);
    }

    private const float RemoveWidth = 22f;

    private static Rect GetCell(Rect line, int index, int count)
    {
        float width = (line.width - RemoveWidth - 4f) / count;
        return new Rect(line.x + width * index, line.y, width - 3f, line.height);
    }

    private void DrawNodes(KTH_AugmentTree tree)
    {
        var serialized = new SerializedObject(tree);
        SerializedProperty nodes = serialized.FindProperty(nameof(KTH_AugmentTree.nodes));
        string lastGroup = null;
        for (int i = 0; i < tree.nodes.Count && i < nodes.arraySize; i++)
        {
            KTH_AugmentNode node = tree.nodes[i];
            if (node.unlockedAtStart || node.IsEmpty) continue;
            string group = FindGroup(tree, node);
            if (group != lastGroup) DrawNodeHeader(group);
            lastGroup = group;

            SerializedProperty row = nodes.GetArrayElementAtIndex(i);
            bool isOpen = openNodes.Contains(node.id);
            using (new EditorGUILayout.HorizontalScope())
            {
                bool next = GUILayout.Toggle(isOpen, node.displayName, EditorStyles.foldout, GUILayout.Width(130f));
                if (next && !isOpen) openNodes.Add(node.id);
                else if (!next) openNodes.Remove(node.id);
                EditorGUILayout.PropertyField(row.FindPropertyRelative("price"), GUIContent.none, GUILayout.Width(55f));
                using (new EditorGUI.DisabledScope(!node.IsUpgrade))
                {
                    EditorGUILayout.PropertyField(row.FindPropertyRelative("priceGrowth"), GUIContent.none, GUILayout.Width(45f));
                    EditorGUILayout.PropertyField(row.FindPropertyRelative("maxLevel"), GUIContent.none, GUILayout.Width(40f));
                }
                GUILayout.Label(GetPrices(node), EditorStyles.miniLabel);
            }
            if (isOpen) DrawNodeDetail(row);
        }
        serialized.ApplyModifiedProperties();
        EditorGUILayout.HelpBox("노드를 새로 만들거나 선으로 잇는 것은 메뉴 KTH > 증강 노드 에디터에서 합니다.", MessageType.None);
    }

    private static void DrawNodeHeader(string group)
    {
        EditorGUILayout.Space(4f);
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label(group, EditorStyles.boldLabel, GUILayout.Width(130f));
            GUILayout.Label("가격", EditorStyles.miniBoldLabel, GUILayout.Width(55f));
            GUILayout.Label("단계 배", EditorStyles.miniBoldLabel, GUILayout.Width(45f));
            GUILayout.Label("단계", EditorStyles.miniBoldLabel, GUILayout.Width(40f));
            GUILayout.Label("단계마다 드는 영양", EditorStyles.miniBoldLabel);
        }
    }

    private static void DrawNodeDetail(SerializedProperty row)
    {
        EditorGUI.indentLevel++;
        EditorGUILayout.PropertyField(row.FindPropertyRelative("displayName"), new GUIContent("이름"));
        EditorGUILayout.PropertyField(row.FindPropertyRelative("description"), new GUIContent("설명 ({n} = 단계별 %)"));
        SerializedProperty ability = row.FindPropertyRelative("ability");
        SerializedProperty effects = ability.FindPropertyRelative("effects");
        if (effects != null)
        {
            EditorGUILayout.PropertyField(effects, new GUIContent("능력"), true);
            EditorGUILayout.PropertyField(ability.FindPropertyRelative("steps"), new GUIContent("단계별 %"), true);
        }
        EditorGUI.indentLevel--;
    }

    private static string GetPrices(KTH_AugmentNode node)
    {
        var prices = new List<string>();
        for (int level = 0; level < node.MaxLevel; level++) prices.Add(node.GetPrice(level).ToString());
        return string.Join(" → ", prices);
    }

    /// <summary>시작 노드에서 갈라진 첫 노드의 이름. 갈래끼리 묶어 보여 줄 때 쓴다.</summary>
    private static string FindGroup(KTH_AugmentTree tree, KTH_AugmentNode node)
    {
        for (int i = 0; i < tree.nodes.Count; i++) // 서로 부모인 노드가 있어도 맴돌지 않게
        {
            KTH_AugmentNode parent = node.parentIds.Count > 0 ? tree.Find(node.parentIds[0]) : null;
            if (parent == null || parent.unlockedAtStart) break;
            node = parent;
        }
        return node.displayName + " 갈래";
    }
}
