using DG.Tweening;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JCY.EditorTools
{
    /// <summary>
    /// FridgeDoor의 Inspector에 열기/닫기 테스트 버튼을 그린다.
    /// 편집 중에는 미리보기로만 움직이며, 선택 해제·씬 저장·플레이 시작 전에 원래 회전으로 되돌린다.
    /// </summary>
    [CustomEditor(typeof(FridgeDoor))]
    public class FridgeDoorEditor : Editor
    {
        private const float MaxDeltaTime = 0.05f;

        private FridgeDoor door;
        private bool isPreviewing;
        private bool previewOpen;
        private Quaternion originalRotation;
        private float currentAngle;
        private float fromAngle;
        private float elapsed;
        private double lastTime;

        private void OnEnable()
        {
            door = (FridgeDoor)target;
            EditorSceneManager.sceneSaving += OnSceneSaving;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private void OnDisable()
        {
            EditorSceneManager.sceneSaving -= OnSceneSaving;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            StopPreview();
        }

        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("테스트", EditorStyles.boldLabel);

            if (Mathf.Approximately(serializedObject.FindProperty("openAngle").floatValue, 0f))
            {
                EditorGUILayout.HelpBox("Open Angle이 0이라 문이 움직이지 않습니다. -100 정도로 설정하세요.", MessageType.Warning);
            }

            bool isOpen = Application.isPlaying ? door.IsOpen : previewOpen;

            // Project 창의 프리팹 에셋은 직접 움직이지 않는다.
            using (new EditorGUI.DisabledScope(EditorUtility.IsPersistent(door)))
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(isOpen))
                {
                    if (GUILayout.Button("열기", GUILayout.Height(28f))) SetOpen(true);
                }

                using (new EditorGUI.DisabledScope(!isOpen))
                {
                    if (GUILayout.Button("닫기", GUILayout.Height(28f))) SetOpen(false);
                }
            }
        }

        private void SetOpen(bool open)
        {
            if (Application.isPlaying)
            {
                if (open) door.Open();
                else door.Close();
                return;
            }

            if (!isPreviewing) StartPreview();
            previewOpen = open;
            fromAngle = currentAngle;
            elapsed = 0f;
        }

        private void StartPreview()
        {
            isPreviewing = true;
            originalRotation = door.transform.localRotation;
            currentAngle = 0f;
            lastTime = EditorApplication.timeSinceStartup;
            EditorApplication.update += UpdatePreview;
        }

        private void StopPreview()
        {
            if (!isPreviewing) return;

            EditorApplication.update -= UpdatePreview;
            isPreviewing = false;
            previewOpen = false;
            if (door != null) door.transform.localRotation = originalRotation;
            SceneView.RepaintAll();
        }

        private void UpdatePreview()
        {
            if (door == null)
            {
                StopPreview();
                return;
            }

            double now = EditorApplication.timeSinceStartup;
            float deltaTime = Mathf.Min((float)(now - lastTime), MaxDeltaTime);
            if (deltaTime <= 0f) return;
            lastTime = now;

            // 실제 플레이와 같은 시간과 Ease로 움직인다. 열린 채로 Open Angle을 바꾸면 바로 반영된다.
            elapsed += deltaTime;
            float progress = Mathf.Clamp01(elapsed / serializedObject.FindProperty("duration").floatValue);
            float targetAngle = previewOpen ? serializedObject.FindProperty("openAngle").floatValue : 0f;
            var ease = (Ease)serializedObject.FindProperty("ease").intValue;

            if (!previewOpen && progress >= 1f)
            {
                StopPreview();
                return;
            }

            currentAngle = progress >= 1f ? targetAngle : DOVirtual.EasedValue(fromAngle, targetAngle, progress, ease);
            door.transform.localRotation = originalRotation * Quaternion.Euler(0f, currentAngle, 0f);

            // 편집 중에는 화면이 저절로 갱신되지 않으므로 Scene 뷰와 Game 뷰를 직접 갱신한다.
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
        }

        private void OnSceneSaving(Scene scene, string path) => StopPreview();

        private void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode) StopPreview();
        }
    }
}
