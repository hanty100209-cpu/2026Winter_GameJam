using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace HTY.EditorTools
{
    /// <summary>사용자가 등록한 씬 목록을 보여주고 버튼으로 씬을 여는 에디터 창.</summary>
    public class SceneSwitcherWindow : EditorWindow
    {
        private ObjectField sceneField;
        private Button addButton;
        private ScrollView sceneList;
        private Label emptyMessage;

        [MenuItem("HTY/Scene Switcher")]
        public static void Open()
        {
            var window = GetWindow<SceneSwitcherWindow>("Scene Switcher");
            window.minSize = new Vector2(200, 100);
        }

        private void OnEnable()
        {
            EditorApplication.projectChanged += Refresh;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorSceneManager.activeSceneChangedInEditMode += OnActiveSceneChanged;
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= Refresh;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorSceneManager.activeSceneChangedInEditMode -= OnActiveSceneChanged;
        }

        public void CreateGUI()
        {
            // 스크립트 위치를 기준으로 찾으므로 폴더를 통째로 옮겨도 동작한다.
            string scriptPath = AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(this));
            var uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Path.ChangeExtension(scriptPath, ".uxml"));
            var uss = AssetDatabase.LoadAssetAtPath<StyleSheet>(Path.ChangeExtension(scriptPath, ".uss"));

            if (uxml == null || uss == null)
            {
                rootVisualElement.Add(new HelpBox(
                    "SceneSwitcherWindow.uxml / .uss 파일을 스크립트와 같은 폴더에 두세요.",
                    HelpBoxMessageType.Error));
                return;
            }

            uxml.CloneTree(rootVisualElement);
            rootVisualElement.styleSheets.Add(uss);

            sceneField = rootVisualElement.Q<ObjectField>("scene-field");
            sceneField.objectType = typeof(SceneAsset);
            sceneField.RegisterValueChangedCallback(evt => addButton.SetEnabled(evt.newValue != null));

            addButton = rootVisualElement.Q<Button>("add-button");
            addButton.clicked += AddSelectedScene;
            addButton.SetEnabled(false);

            sceneList = rootVisualElement.Q<ScrollView>("scene-list");
            emptyMessage = rootVisualElement.Q<Label>("empty-message");
            Refresh();
        }

        private void OnPlayModeStateChanged(PlayModeStateChange _) => Refresh();

        private void OnActiveSceneChanged(Scene previous, Scene next) => Refresh();

        private void Refresh()
        {
            if (sceneList == null) return;

            string currentPath = SceneManager.GetActiveScene().path;
            IReadOnlyList<string> guids = SceneSwitcherRegistry.instance.SceneGuids;

            sceneList.Clear();
            foreach (string guid in guids)
            {
                sceneList.Add(CreateRow(guid, currentPath));
            }

            bool isEmpty = guids.Count == 0;
            sceneList.style.display = isEmpty ? DisplayStyle.None : DisplayStyle.Flex;
            emptyMessage.style.display = isEmpty ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void AddSelectedScene()
        {
            string path = AssetDatabase.GetAssetPath(sceneField.value);
            if (string.IsNullOrEmpty(path)) return;

            if (!SceneSwitcherRegistry.instance.Add(AssetDatabase.AssetPathToGUID(path)))
            {
                ShowNotification(new GUIContent("이미 등록된 씬입니다."));
                return;
            }

            sceneField.value = null;
            Refresh();
        }

        private void RemoveScene(string guid)
        {
            // 목록에서만 뺀다. 씬 파일은 건드리지 않는다.
            SceneSwitcherRegistry.instance.Remove(guid);
            Refresh();
        }

        private VisualElement CreateRow(string guid, string currentPath)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            bool exists = AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(SceneAsset);
            bool isCurrent = exists && path == currentPath;

            var row = new VisualElement { tooltip = exists ? path : "씬 파일이 삭제되었거나 현재 브랜치에 없습니다." };
            row.AddToClassList("scene-row");
            row.EnableInClassList("scene-row--current", isCurrent);
            row.EnableInClassList("scene-row--missing", !exists);

            string sceneName = exists ? Path.GetFileNameWithoutExtension(path) : "(찾을 수 없는 씬)";
            var label = new Label(isCurrent ? $"{sceneName} (현재)" : sceneName) { enableRichText = false };
            label.AddToClassList("scene-name");
            row.Add(label);

            var moveButton = new Button(() => MoveTo(path)) { text = "이동" };
            moveButton.AddToClassList("row-button");
            moveButton.SetEnabled(exists && !isCurrent && !EditorApplication.isPlayingOrWillChangePlaymode);
            row.Add(moveButton);

            var removeButton = new Button(() => RemoveScene(guid))
            {
                text = "삭제",
                tooltip = "목록에서만 제거합니다. 씬 파일은 삭제되지 않습니다."
            };
            removeButton.AddToClassList("row-button");
            row.Add(removeButton);

            return row;
        }

        private static void MoveTo(string path)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            // 저장하지 않은 변경이 있으면 묻고, 취소하면 이동하지 않는다.
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(path);
            }
        }
    }
}
