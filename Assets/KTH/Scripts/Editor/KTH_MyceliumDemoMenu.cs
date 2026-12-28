using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>KTH 메뉴. 균사 테스트용 오브젝트를 만들고, 음식 매니저와 설정 SO와 벽 레이어를 연결한다.</summary>
public static class KTH_MyceliumDemoMenu
{
    private const string RewardCsvPath = "Assets/KTH/Data/KTH_FoodRewards.csv";
    private const string SettingsFolder = "Assets/KTH/So";
    private const string TagManagerPath = "ProjectSettings/TagManager.asset";
    private const string WallLayerName = "Wall";
    private const int FirstUserLayer = 6;

    /// <summary>현재 씬에 음식·재화 매니저가 없으면 만들고, 비어 있는 보상 CSV, 설정 SO와 벽 레이어를 채운다. 여러 번 눌러도 안전하다.</summary>
    [MenuItem("KTH/매니저와 설정 연결하기")]
    public static void Connect()
    {
        FillRewardCsv(FindOrCreateManager<KTH_FoodManager>());
        FindOrCreateManager<KTH_CurrencyManager>();

        int wallLayer = GetOrCreateWallLayer();
        MoveOldWalls(wallLayer);

        var myceliumSettings = GetOrCreateSettings<KTH_MyceliumSettings>();
        if (wallLayer >= 0) FillWallLayers(myceliumSettings, wallLayer);
        FillSettings<KTH_MyceliumNetwork>(myceliumSettings);
        FillSettings<KTH_MyceliumShooter>(GetOrCreateSettings<KTH_ShooterSettings>());

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    private static T FindOrCreateManager<T>() where T : MonoBehaviour
    {
        var manager = Object.FindFirstObjectByType<T>();
        if (manager != null) return manager;
        var go = new GameObject(typeof(T).Name);
        Undo.RegisterCreatedObjectUndo(go, $"{typeof(T).Name} 만들기");
        return go.AddComponent<T>();
    }

    private static void FillRewardCsv(KTH_FoodManager manager)
    {
        var serialized = new SerializedObject(manager);
        SerializedProperty property = serialized.FindProperty("rewardCsv");
        if (property.objectReferenceValue != null) return;
        var csv = AssetDatabase.LoadAssetAtPath<TextAsset>(RewardCsvPath);
        if (csv == null) Debug.LogError($"{RewardCsvPath}를 찾지 못했습니다. KTH_FoodManager의 Reward Csv에 직접 넣어 주세요.", manager);
        property.objectReferenceValue = csv;
        serialized.ApplyModifiedProperties();
    }

    /// <summary>settings 칸이 빈 컴포넌트에만 SO를 넣는다.</summary>
    private static void FillSettings<T>(ScriptableObject settings) where T : MonoBehaviour
    {
        foreach (T target in Object.FindObjectsByType<T>(FindObjectsSortMode.None))
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty("settings");
            if (property.objectReferenceValue != null) continue;
            property.objectReferenceValue = settings;
            serialized.ApplyModifiedProperties();
        }
    }

    private static void FillWallLayers(KTH_MyceliumSettings settings, int wallLayer)
    {
        var serialized = new SerializedObject(settings);
        SerializedProperty property = serialized.FindProperty("wallLayers");
        if (property.intValue != 0) return;
        property.intValue = 1 << wallLayer;
        serialized.ApplyModifiedProperties();
    }

    /// <summary>SO를 다른 폴더로 옮겼어도 찾아 쓰고, 하나도 없을 때만 만든다.</summary>
    private static T GetOrCreateSettings<T>() where T : ScriptableObject
    {
        string[] guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}");
        if (guids.Length > 0) return AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[0]));

        Directory.CreateDirectory(SettingsFolder);
        AssetDatabase.Refresh();
        var settings = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(settings, $"{SettingsFolder}/{typeof(T).Name}.asset");
        return settings;
    }

    /// <summary>Wall 레이어 번호. 없으면 빈 칸에 만들고, 빈 칸도 없으면 -1.</summary>
    private static int GetOrCreateWallLayer()
    {
        int existing = LayerMask.NameToLayer(WallLayerName);
        if (existing >= 0) return existing;

        var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath(TagManagerPath)[0]);
        SerializedProperty layers = tagManager.FindProperty("layers");
        for (int i = FirstUserLayer; i < layers.arraySize; i++)
        {
            SerializedProperty layer = layers.GetArrayElementAtIndex(i);
            if (!string.IsNullOrEmpty(layer.stringValue)) continue;
            layer.stringValue = WallLayerName;
            tagManager.ApplyModifiedProperties();
            return i;
        }
        Debug.LogError("빈 레이어가 없어 Wall 레이어를 만들지 못했습니다.");
        return -1;
    }

    /// <summary>예전 KTH_Wall 스크립트로 만든 벽을 레이어 방식으로 옮긴다.</summary>
    private static void MoveOldWalls(int wallLayer)
    {
        if (wallLayer < 0) return;
        foreach (var wall in Object.FindObjectsByType<Collider2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            GameObject go = wall.gameObject;
            if (!go.name.StartsWith("KTH_Wall")) continue;
            if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go) == 0) continue;
            Undo.RegisterCompleteObjectUndo(go, "벽 레이어로 옮기기");
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
            go.layer = wallLayer;
        }
    }

    [MenuItem("KTH/균사 테스트 오브젝트 만들기")]
    public static void Create()
    {
        var root = new GameObject("KTH_MyceliumDemo");
        Undo.RegisterCreatedObjectUndo(root, "균사 테스트 오브젝트 만들기");
        root.transform.position = new Vector3(0f, 1f, 0f);

        // Reset()이 자식의 캔버스와 네트워크를 찾아 연결하므로 붙이는 순서가 중요하다.
        var canvas = new GameObject("KTH_MyceliumCanvas");
        canvas.transform.SetParent(root.transform, false);
        canvas.AddComponent<KTH_MyceliumCanvas>();
        root.AddComponent<KTH_MyceliumNetwork>();
        root.AddComponent<KTH_MyceliumShooter>();

        var box = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
        var circle = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        var wallColor = new Color(0.35f, 0.5f, 0.55f);

        AddWall(root, box, wallColor, new Vector2(-3f, 2.2f), new Vector2(5f, 0.4f));
        AddWall(root, box, wallColor, new Vector2(4f, -2.5f), new Vector2(5f, 0.4f));
        AddWall(root, box, wallColor, new Vector2(-4.5f, -1.5f), new Vector2(0.4f, 3f));
        AddFood(root, circle, new Color(0.88f, 0.36f, 0.26f), new Vector2(3f, 1.5f), 2f);
        AddFood(root, circle, new Color(0.95f, 0.75f, 0.3f), new Vector2(-1.5f, -2.8f), 1.8f);

        Connect();
        Selection.activeGameObject = root;
    }

    private static void AddWall(GameObject root, Sprite sprite, Color color, Vector2 position, Vector2 size)
    {
        GameObject wall = AddSprite("KTH_Wall", root, sprite, color, position, size);
        wall.AddComponent<BoxCollider2D>().size = sprite.bounds.size;
        wall.layer = GetOrCreateWallLayer();
    }

    private static void AddFood(GameObject root, Sprite sprite, Color color, Vector2 position, float diameter)
    {
        GameObject food = AddSprite("KTH_Food", root, sprite, color, position, Vector2.one * diameter);
        food.AddComponent<CircleCollider2D>().radius = sprite.bounds.extents.x;
        food.AddComponent<KTH_Food>();
    }

    private static GameObject AddSprite(string name, GameObject root, Sprite sprite, Color color, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        go.transform.localPosition = position;
        go.transform.localScale = new Vector3(size.x / sprite.bounds.size.x, size.y / sprite.bounds.size.y, 1f);
        var spriteRenderer = go.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = sprite;
        spriteRenderer.color = color;
        return go;
    }
}
