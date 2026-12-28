using UnityEditor;
using UnityEngine;

namespace JCY.EditorTools
{
    /// <summary>플레이 중에 시야 확장을 시험하는 버튼을 그린다.</summary>
    [CustomEditor(typeof(TinyWorldCamera))]
    public class TinyWorldCameraEditor : Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var tinyCamera = (TinyWorldCamera)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("테스트", EditorStyles.boldLabel);

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("플레이를 시작하면 버튼을 쓸 수 있습니다.", MessageType.Info);
            }

            using (new EditorGUI.DisabledScope(!Application.isPlaying || tinyCamera.HasBegun))
            {
                if (GUILayout.Button("시작 연출 실행", GUILayout.Height(28f))) tinyCamera.Begin();
            }

            bool canReveal = Application.isPlaying && tinyCamera.HasBegun && tinyCamera.Stage < TinyWorldCamera.LastStage;
            using (new EditorGUI.DisabledScope(!canReveal))
            {
                string label = Application.isPlaying
                    ? $"다음 시야 열기 (현재 {tinyCamera.Stage} / {TinyWorldCamera.LastStage}단계)"
                    : "다음 시야 열기";
                if (GUILayout.Button(label, GUILayout.Height(28f))) tinyCamera.RevealNextStage();
            }
        }
    }
}
