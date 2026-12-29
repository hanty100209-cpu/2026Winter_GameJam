using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

/// <summary>
/// 증강 노드 에디터. 왼쪽에서 노드를 배치하고 잇고, 오른쪽에서 이름, 설명, 가격, 능력을 고친다.
/// </summary>
public class KTH_AugmentTreeWindow : EditorWindow
{
    private const float InspectorWidth = 330f;
    private const float MinZoom = 0.3f;
    private const float MaxZoom = 2f;
    private const float HandleRadius = 7f;
    private static readonly Vector2 ChildOffset = new Vector2(200f, 0f);

    private static readonly Color BackgroundColor = new Color(0.10f, 0.13f, 0.14f);
    private static readonly Color GridColor = new Color(1f, 1f, 1f, 0.05f);
    private static readonly Color LineColor = new Color(0.70f, 0.75f, 0.70f);
    private static readonly Color NodeColor = new Color(0.20f, 0.26f, 0.27f);
    private static readonly Color StartNodeColor = new Color(0.25f, 0.42f, 0.28f);
    private static readonly Color SelectedColor = new Color(1f, 0.80f, 0.35f);
    private static readonly Color OutlineColor = new Color(0.95f, 0.93f, 0.85f);

    [SerializeField] private KTH_AugmentTree tree;
    [SerializeField] private string selectedId;
    [SerializeField] private Vector2 pan;
    [SerializeField] private float zoom = 0.7f;

    private Rect canvasRect;
    private Vector2 inspectorScroll;
    private string linkFromId;
    private bool draggingNode;
    private GUIStyle nameStyle;
    private GUIStyle priceStyle;

    private KTH_AugmentNode Selected => tree != null ? tree.Find(selectedId) : null;

    [MenuItem("KTH/증강 노드 에디터")]
    public static void OpenWindow() => Open(null);

    /// <summary>창을 연다. target이 null이면 프로젝트에서 첫 번째 트리를 찾는다.</summary>
    public static KTH_AugmentTreeWindow Open(KTH_AugmentTree target)
    {
        var window = GetWindow<KTH_AugmentTreeWindow>("증강 노드 에디터");
        window.minSize = new Vector2(860f, 420f);
        if (target != null) window.tree = target;
        if (window.tree == null)
        {
            string guid = AssetDatabase.FindAssets($"t:{nameof(KTH_AugmentTree)}").FirstOrDefault();
            if (guid != null) window.tree = AssetDatabase.LoadAssetAtPath<KTH_AugmentTree>(AssetDatabase.GUIDToAssetPath(guid));
        }
        window.Repaint();
        return window;
    }

    [OnOpenAsset]
    private static bool OnOpenAsset(EntityId entityId, int line)
    {
        if (EditorUtility.EntityIdToObject(entityId) is not KTH_AugmentTree target) return false;
        Open(target);
        return true;
    }

    private void OnEnable() => Undo.undoRedoPerformed += Repaint;
    private void OnDisable() => Undo.undoRedoPerformed -= Repaint;

    private void OnGUI()
    {
        DrawToolbar();
        if (tree == null)
        {
            EditorGUILayout.HelpBox("위에서 KTH_AugmentTree 에셋을 고르세요. 없으면 Project 창에서 우클릭 > Create > KTH > Augment Tree로 만듭니다.", MessageType.Info);
            return;
        }

        float top = EditorStyles.toolbar.fixedHeight;
        canvasRect = new Rect(0f, top, position.width - InspectorWidth, position.height - top);
        DrawCanvas();
        GUILayout.BeginArea(new Rect(canvasRect.xMax + 8f, top + 8f, InspectorWidth - 16f, canvasRect.height - 16f));
        DrawInspector();
        GUILayout.EndArea();
    }

    private void DrawToolbar()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            tree = (KTH_AugmentTree)EditorGUILayout.ObjectField(tree, typeof(KTH_AugmentTree), false, GUILayout.Width(220f));
            using (new EditorGUI.DisabledScope(tree == null))
            {
                if (GUILayout.Button("노드 추가", EditorStyles.toolbarButton)) AddNode(ToTree(CanvasCenter), null, KTH_AugmentNodeType.Evolve);
                if (GUILayout.Button("업그레이드 노드 추가", EditorStyles.toolbarButton)) AddNode(ToTree(CanvasCenter), null, KTH_AugmentNodeType.Upgrade);
                if (GUILayout.Button("빈 노드 추가", EditorStyles.toolbarButton)) AddNode(ToTree(CanvasCenter), null, KTH_AugmentNodeType.Empty);
                using (new EditorGUI.DisabledScope(Selected == null))
                {
                    if (GUILayout.Button("자식 노드 추가", EditorStyles.toolbarButton)) AddNode(Selected.position + ChildOffset, Selected, KTH_AugmentNodeType.Evolve);
                    if (GUILayout.Button("자식 업그레이드 노드 추가", EditorStyles.toolbarButton)) AddNode(Selected.position + ChildOffset, Selected, KTH_AugmentNodeType.Upgrade);
                }
                if (GUILayout.Button("화면 맞추기", EditorStyles.toolbarButton)) FrameAll();
            }
            GUILayout.FlexibleSpace();
        }
    }

    // ---------- 캔버스 ----------

    private Vector2 CanvasCenter => canvasRect.size * 0.5f;
    private Vector2 ToCanvas(Vector2 treePosition) => CanvasCenter + pan + new Vector2(treePosition.x, -treePosition.y) * zoom;

    private Vector2 ToTree(Vector2 canvasPosition)
    {
        Vector2 offset = (canvasPosition - CanvasCenter - pan) / zoom;
        return new Vector2(offset.x, -offset.y);
    }

    private void DrawCanvas()
    {
        GUI.BeginClip(canvasRect);
        HandleCanvasEvents(Event.current);

        if (Event.current.type == EventType.Repaint)
        {
            EditorGUI.DrawRect(new Rect(Vector2.zero, canvasRect.size), BackgroundColor);
            DrawGrid();
            foreach (KTH_AugmentNode node in tree.nodes) DrawLinks(node);
            KTH_AugmentNode linkFrom = tree.Find(linkFromId);
            if (linkFrom != null) DrawLine(ToCanvas(linkFrom.position), Event.current.mousePosition, SelectedColor);
            KTH_AugmentNode linkTarget = linkFrom != null ? NodeAt(Event.current.mousePosition) : null;
            foreach (KTH_AugmentNode node in tree.nodes) DrawNode(node, node.id == selectedId || node == linkTarget);
            GUI.Label(new Rect(10f, canvasRect.height - 44f, canvasRect.width - 20f, 36f),
                "노드 드래그: 이동   |   노란 점을 다른 노드로 드래그: 자식으로 잇기 (한 번 더 하면 끊기)   |   우클릭: 메뉴\n빈 곳 드래그: 화면 이동   |   휠: 확대/축소   |   Delete: 삭제",
                EditorStyles.miniLabel);
        }
        GUI.EndClip();
    }

    private void DrawGrid()
    {
        float step = 100f * zoom;
        Vector2 origin = CanvasCenter + pan;
        for (float x = Mathf.Repeat(origin.x, step); x < canvasRect.width; x += step)
            EditorGUI.DrawRect(new Rect(x, 0f, 1f, canvasRect.height), GridColor);
        for (float y = Mathf.Repeat(origin.y, step); y < canvasRect.height; y += step)
            EditorGUI.DrawRect(new Rect(0f, y, canvasRect.width, 1f), GridColor);
    }

    private void DrawLinks(KTH_AugmentNode node)
    {
        foreach (string parentId in node.parentIds)
        {
            KTH_AugmentNode parent = tree.Find(parentId);
            if (parent != null) DrawLine(ToCanvas(parent.position), ToCanvas(node.position), LineColor);
        }
    }

    private static void DrawLine(Vector2 from, Vector2 to, Color color)
    {
        Handles.color = color;
        Handles.DrawAAPolyLine(4f, from, to);

        // 부모에서 자식으로 향하는 화살표
        Vector2 direction = (to - from).normalized;
        Vector2 side = new Vector2(-direction.y, direction.x) * 6f;
        Vector2 middle = (from + to) * 0.5f;
        Handles.DrawAAConvexPolygon(middle + direction * 8f, middle - direction * 5f + side, middle - direction * 5f - side);
    }

    private void DrawNode(KTH_AugmentNode node, bool highlighted)
    {
        Vector2 center = ToCanvas(node.position);
        float radius = node.size * 0.5f * zoom;
        Handles.color = highlighted ? SelectedColor : OutlineColor;
        DrawShape(center, radius + (highlighted ? 4f : 2f), node.IsUpgrade);
        Handles.color = node.unlockedAtStart && !node.IsEmpty ? StartNodeColor : NodeColor;
        DrawShape(center, radius, node.IsUpgrade);

        Handles.color = BackgroundColor;
        Handles.DrawSolidDisc(HandlePosition(node), Vector3.forward, HandleRadius + 2f);
        Handles.color = SelectedColor;
        Handles.DrawSolidDisc(HandlePosition(node), Vector3.forward, HandleRadius);

        if (node.icon != null && !node.IsEmpty)
        {
            float iconSize = radius * 1.1f;
            Rect uv = node.icon.textureRect;
            Texture2D texture = node.icon.texture;
            uv = new Rect(uv.x / texture.width, uv.y / texture.height, uv.width / texture.width, uv.height / texture.height);
            GUI.DrawTextureWithTexCoords(new Rect(center.x - iconSize * 0.5f, center.y - iconSize * 0.5f, iconSize, iconSize), texture, uv);
        }

        nameStyle ??= new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
        priceStyle ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, normal = { textColor = SelectedColor } };
        GUI.Label(new Rect(center.x - 90f, center.y + radius + 4f, 180f, 18f), node.displayName, nameStyle);
        if (node.IsEmpty) return;
        string info = node.unlockedAtStart ? "시작 노드" : $"영양 {node.price}";
        if (node.IsUpgrade) info += $" · 최대 Lv.{node.MaxLevel}";
        if (node.ability == null) info += " · 능력 없음";
        GUI.Label(new Rect(center.x - 90f, center.y + radius + 20f, 180f, 16f), info, priceStyle);
    }

    // 게임 UI와 같이 진화 노드는 원, 업그레이드 노드는 네모로 그린다.
    private static void DrawShape(Vector2 center, float radius, bool square)
    {
        if (square) EditorGUI.DrawRect(new Rect(center - Vector2.one * radius, Vector2.one * (radius * 2f)), Handles.color);
        else Handles.DrawSolidDisc(center, Vector3.forward, radius);
    }

    private void HandleCanvasEvents(Event current)
    {
        int control = GUIUtility.GetControlID(FocusType.Passive);
        bool inside = new Rect(Vector2.zero, canvasRect.size).Contains(current.mousePosition);

        switch (current.GetTypeForControl(control))
        {
            case EventType.MouseDown when inside:
                KTH_AugmentNode handle = HandleAt(current.mousePosition);
                KTH_AugmentNode pressed = handle ?? NodeAt(current.mousePosition);
                GUI.FocusControl(null);
                if (current.button != 2) selectedId = pressed?.id;
                if (current.button == 1)
                {
                    ShowMenu(pressed, ToTree(current.mousePosition));
                }
                else
                {
                    GUIUtility.hotControl = control;
                    bool onNode = current.button == 0 && pressed != null;
                    bool linking = onNode && (handle != null || current.shift);
                    linkFromId = linking ? pressed.id : null;
                    draggingNode = onNode && !linking;
                }
                current.Use();
                break;

            case EventType.MouseDrag when GUIUtility.hotControl == control:
                if (draggingNode) Edit("노드 이동", () => Selected.position += new Vector2(current.delta.x, -current.delta.y) / zoom);
                else if (string.IsNullOrEmpty(linkFromId)) pan += current.delta;
                current.Use();
                Repaint();
                break;

            case EventType.MouseUp when GUIUtility.hotControl == control:
                GUIUtility.hotControl = 0;
                if (!string.IsNullOrEmpty(linkFromId)) ToggleLink(tree.Find(linkFromId), NodeAt(current.mousePosition));
                linkFromId = null;
                draggingNode = false;
                current.Use();
                Repaint();
                break;

            case EventType.ScrollWheel when inside:
                Vector2 before = ToTree(current.mousePosition);
                zoom = Mathf.Clamp(zoom * (1f - current.delta.y * 0.04f), MinZoom, MaxZoom);
                pan += current.mousePosition - ToCanvas(before); // 마우스 위치를 기준으로 확대
                current.Use();
                Repaint();
                break;

            case EventType.KeyDown when current.keyCode == KeyCode.Delete && !EditorGUIUtility.editingTextField && Selected != null:
                DeleteNode(Selected);
                current.Use();
                break;
        }
    }

    /// <summary>끌어서 다른 노드와 잇는 노란 점의 위치.</summary>
    private Vector2 HandlePosition(KTH_AugmentNode node) => ToCanvas(node.position) + Vector2.right * (node.size * 0.5f * zoom + 3f);

    private KTH_AugmentNode HandleAt(Vector2 canvasPosition)
    {
        return tree.nodes.FindLast(node => Vector2.Distance(HandlePosition(node), canvasPosition) <= HandleRadius + 3f);
    }

    private KTH_AugmentNode NodeAt(Vector2 canvasPosition)
    {
        Vector2 point = ToTree(canvasPosition);
        return tree.nodes.FindLast(node => Vector2.Distance(node.position, point) <= node.size * 0.5f);
    }

    private void ShowMenu(KTH_AugmentNode node, Vector2 treePosition)
    {
        var menu = new GenericMenu();
        if (node == null)
        {
            menu.AddItem(new GUIContent("여기에 노드 추가"), false, () => AddNode(treePosition, null, KTH_AugmentNodeType.Evolve));
            menu.AddItem(new GUIContent("여기에 업그레이드 노드 추가"), false, () => AddNode(treePosition, null, KTH_AugmentNodeType.Upgrade));
            menu.AddItem(new GUIContent("여기에 빈 노드 추가"), false, () => AddNode(treePosition, null, KTH_AugmentNodeType.Empty));
        }
        else
        {
            menu.AddItem(new GUIContent("자식 노드 추가"), false, () => AddNode(node.position + ChildOffset, node, KTH_AugmentNodeType.Evolve));
            menu.AddItem(new GUIContent("자식 업그레이드 노드 추가"), false, () => AddNode(node.position + ChildOffset, node, KTH_AugmentNodeType.Upgrade));
            menu.AddItem(new GUIContent("자식 빈 노드 추가"), false, () => AddNode(node.position + ChildOffset, node, KTH_AugmentNodeType.Empty));
            menu.AddItem(new GUIContent("부모와 연결 모두 끊기"), false, () => Edit("연결 끊기", node.parentIds.Clear));
            menu.AddSeparator(string.Empty);
            menu.AddItem(new GUIContent("삭제"), false, () => DeleteNode(node));
        }
        menu.ShowAsContext();
    }

    private void FrameAll()
    {
        if (tree.nodes.Count == 0) return;
        var bounds = new Bounds(tree.nodes[0].position, Vector3.zero);
        foreach (KTH_AugmentNode node in tree.nodes) bounds.Encapsulate(new Bounds(node.position, Vector3.one * (node.size + 120f)));
        zoom = Mathf.Clamp(Mathf.Min(canvasRect.width / bounds.size.x, canvasRect.height / bounds.size.y), MinZoom, 1f);
        pan = new Vector2(-bounds.center.x, bounds.center.y) * zoom;
    }

    // ---------- 데이터 수정 ----------

    private void Edit(string undoName, Action change)
    {
        Undo.RecordObject(tree, undoName);
        change();
        EditorUtility.SetDirty(tree);
        Repaint();
    }

    private void AddNode(Vector2 treePosition, KTH_AugmentNode parent, KTH_AugmentNodeType type)
    {
        var node = new KTH_AugmentNode { id = Guid.NewGuid().ToString("N"), position = treePosition, type = type };
        if (node.IsUpgrade) node.displayName = "새 업그레이드";
        if (node.IsEmpty) node.displayName = "빈 노드";
        if (parent != null) node.parentIds.Add(parent.id);
        Edit("노드 추가", () => tree.nodes.Add(node));
        selectedId = node.id;
    }

    private void DeleteNode(KTH_AugmentNode node)
    {
        Edit("노드 삭제", () =>
        {
            tree.nodes.Remove(node);
            foreach (KTH_AugmentNode other in tree.nodes)
            {
                // 가운데 노드를 지워도 자식이 떨어져 나가지 않도록 윗 노드에 이어 준다.
                if (other.parentIds.Remove(node.id)) other.parentIds.AddRange(node.parentIds.Except(other.parentIds).ToList());
            }
        });
        selectedId = null;
    }

    private void ToggleLink(KTH_AugmentNode parent, KTH_AugmentNode child)
    {
        if (parent == null || child == null || parent == child) return;
        if (child.parentIds.Contains(parent.id)) Edit("연결 끊기", () => child.parentIds.Remove(parent.id));
        else if (parent.parentIds.Contains(child.id)) Edit("연결 끊기", () => parent.parentIds.Remove(child.id));
        else if (IsAncestor(child, parent)) ShowNotification(new GUIContent("서로 꼬리를 무는 연결은 만들 수 없습니다"));
        else Edit("노드 연결", () => child.parentIds.Add(parent.id));
    }

    private bool IsAncestor(KTH_AugmentNode ancestor, KTH_AugmentNode node)
    {
        return node.parentIds.Select(tree.Find).Any(parent => parent != null && (parent == ancestor || IsAncestor(ancestor, parent)));
    }

    // ---------- 노드 정보 ----------

    private void DrawInspector()
    {
        if (SerializationUtility.HasManagedReferencesWithMissingTypes(tree))
            EditorGUILayout.HelpBox("이름이 바뀌거나 삭제된 능력 스크립트가 있습니다. 해당 노드의 능력을 다시 골라 주세요.", MessageType.Warning);

        int index = tree.nodes.FindIndex(node => node.id == selectedId);
        if (index < 0)
        {
            EditorGUILayout.HelpBox("노드를 선택하면 여기에서 수정할 수 있습니다.", MessageType.Info);
            return;
        }

        inspectorScroll = EditorGUILayout.BeginScrollView(inspectorScroll);
        DrawParents(tree.nodes[index]);
        EditorGUILayout.Space(12f);

        var serialized = new SerializedObject(tree);
        SerializedProperty node = serialized.FindProperty("nodes").GetArrayElementAtIndex(index);
        EditorGUILayout.LabelField("노드", EditorStyles.boldLabel);
        DrawField(node, nameof(KTH_AugmentNode.displayName), "이름");
        if (tree.nodes[index].IsEmpty)
        {
            DrawField(node, nameof(KTH_AugmentNode.type), "종류");
            DrawField(node, nameof(KTH_AugmentNode.size), "크기");
            EditorGUILayout.HelpBox("이름만 보이는 노드입니다. 살 수 없고, 부모가 열리면 저절로 열려 자식 노드로 이어집니다.", MessageType.Info);
            EditorGUILayout.EndScrollView();
            if (serialized.ApplyModifiedProperties()) Repaint();
            return;
        }
        DrawField(node, nameof(KTH_AugmentNode.description), "설명");
        DrawField(node, nameof(KTH_AugmentNode.icon), "아이콘");
        DrawField(node, nameof(KTH_AugmentNode.type), "종류");
        DrawField(node, nameof(KTH_AugmentNode.price), "가격 (영양)");
        if (tree.nodes[index].IsUpgrade)
        {
            DrawField(node, nameof(KTH_AugmentNode.maxLevel), "최대 레벨");
            DrawField(node, nameof(KTH_AugmentNode.priceGrowth), "레벨당 가격 배율");
            IEnumerable<int> prices = Enumerable.Range(0, Mathf.Min(tree.nodes[index].MaxLevel, 10)).Select(tree.nodes[index].GetPrice);
            EditorGUILayout.HelpBox($"레벨별 가격: {string.Join(" → ", prices)}\n레벨이 오를 때마다 아래 능력이 한 번씩 더 적용됩니다.", MessageType.None);
        }
        DrawField(node, nameof(KTH_AugmentNode.size), "크기");
        DrawField(node, nameof(KTH_AugmentNode.unlockedAtStart), "처음부터 진화됨");

        EditorGUILayout.Space(12f);
        EditorGUILayout.LabelField("능력 (KTH_NodeUpGrade)", EditorStyles.boldLabel);
        DrawAbility(node.FindPropertyRelative(nameof(KTH_AugmentNode.ability)));

        EditorGUILayout.EndScrollView();
        if (serialized.ApplyModifiedProperties()) Repaint();
    }

    /// <summary>부모 노드를 목록에서 골라 잇거나 끊는다.</summary>
    private void DrawParents(KTH_AugmentNode node)
    {
        EditorGUILayout.LabelField("연결 (부모 노드)", EditorStyles.boldLabel);
        foreach (KTH_AugmentNode parent in node.parentIds.Select(tree.Find).Where(parent => parent != null).ToList())
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(parent.displayName);
                if (GUILayout.Button("끊기", GUILayout.Width(50f))) ToggleLink(parent, node);
            }
        }
        if (node.parentIds.Count == 0 && !node.unlockedAtStart && !node.IsEmpty)
            EditorGUILayout.HelpBox("부모가 없어서 처음부터 살 수 있습니다.", MessageType.Info);

        List<KTH_AugmentNode> candidates = tree.nodes
            .Where(other => other != node && !node.parentIds.Contains(other.id) && !IsAncestor(node, other)).ToList();
        string[] names = candidates.Select(other => other.displayName).Prepend("노드 고르기...").ToArray();
        int chosen = EditorGUILayout.Popup("부모 추가", 0, names);
        if (chosen > 0) ToggleLink(candidates[chosen - 1], node);
    }

    private static void DrawField(SerializedProperty node, string field, string label)
    {
        EditorGUILayout.PropertyField(node.FindPropertyRelative(field), new GUIContent(label));
    }

    private static void DrawAbility(SerializedProperty ability)
    {
        List<Type> types = TypeCache.GetTypesDerivedFrom<KTH_NodeUpGrade>()
            .Where(type => !type.IsAbstract && !type.IsGenericType && type.GetConstructor(Type.EmptyTypes) != null)
            .OrderBy(type => type.Name).ToList();
        string[] names = types.Select(type => type.Name).Prepend("없음").ToArray();
        int current = types.IndexOf(ability.managedReferenceValue?.GetType()) + 1;

        int chosen = EditorGUILayout.Popup("스크립트", current, names);
        if (chosen != current) ability.managedReferenceValue = chosen == 0 ? null : Activator.CreateInstance(types[chosen - 1]);
        if (chosen == 0) return;

        if (!types[chosen - 1].IsSerializable)
            EditorGUILayout.HelpBox($"{names[chosen]} 클래스 위에 [System.Serializable]을 붙여야 값이 저장됩니다.", MessageType.Error);

        // 능력 스크립트가 가진 값들을 그대로 보여 준다.
        SerializedProperty child = ability.Copy();
        SerializedProperty end = ability.GetEndProperty();
        bool enterChildren = true;
        while (child.NextVisible(enterChildren) && !SerializedProperty.EqualContents(child, end))
        {
            EditorGUILayout.PropertyField(child, true);
            enterChildren = false;
        }
    }
}

/// <summary>트리 에셋을 고르면 노드 에디터로 가는 버튼을 보여 준다.</summary>
[CustomEditor(typeof(KTH_AugmentTree))]
public class KTH_AugmentTreeInspector : Editor
{
    public override void OnInspectorGUI()
    {
        var tree = (KTH_AugmentTree)target;
        EditorGUILayout.LabelField($"노드 {tree.nodes.Count}개");
        if (GUILayout.Button("노드 에디터 열기", GUILayout.Height(32f))) KTH_AugmentTreeWindow.Open(tree);
    }
}
