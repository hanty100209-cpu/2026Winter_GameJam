using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>현재 씬에 증강 UI를 넣고 여닫는 버튼을 연결한다.</summary>
public static class KTH_AugmentMenu
{
    private const string PrefabName = "KTH_AugmentUI";

    /// <summary>선택한 버튼을 여닫는 버튼으로 연결한다. 선택이 없으면 씬에 하나뿐인 버튼을 쓴다. 여러 번 눌러도 안전하다.</summary>
    [MenuItem("KTH/증강 UI 씬에 넣기")]
    public static void AddToScene()
    {
        var upgrade = Object.FindFirstObjectByType<KTH_OnUpgrade>(FindObjectsInactive.Include);
        if (upgrade == null)
        {
            string guid = AssetDatabase.FindAssets($"{PrefabName} t:Prefab").FirstOrDefault();
            if (guid == null)
            {
                Debug.LogError($"{PrefabName} 프리팹을 찾지 못했습니다.");
                return;
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            var ui = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(ui, "증강 UI 넣기");
            upgrade = ui.GetComponent<KTH_OnUpgrade>();
        }

        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            Undo.RegisterCreatedObjectUndo(eventSystem, "EventSystem 만들기");
        }

        ConnectToggleButton(upgrade);
        KTH_MyceliumDemoMenu.Connect(); // 진화에 쓸 재화 매니저까지 준비한다.
        Selection.activeGameObject = upgrade.gameObject;
    }

    private static void ConnectToggleButton(KTH_OnUpgrade upgrade)
    {
        var serialized = new SerializedObject(upgrade);
        SerializedProperty property = serialized.FindProperty("toggleButton");

        Button button = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<Button>() : null;
        if (button == null)
        {
            if (property.objectReferenceValue != null) return;
            Button[] candidates = Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .Where(candidate => !candidate.transform.IsChildOf(upgrade.transform)).ToArray();
            if (candidates.Length == 1) button = candidates[0];
        }
        if (button == null)
        {
            Debug.LogWarning("증강 창을 여닫을 버튼을 정하지 못했습니다. 버튼을 선택하고 메뉴를 다시 누르거나, KTH_OnUpgrade의 Toggle Button에 직접 넣어 주세요.", upgrade);
            return;
        }
        property.objectReferenceValue = button;
        serialized.ApplyModifiedProperties();
    }
}
