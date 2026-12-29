using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 그림자 컷신만 바로 재생해 보는 창. 메뉴 KTH > 그림자 컷신 미리보기.
/// 게임 씬을 열지 않아도 버튼을 누르면 게임 씬으로 플레이를 시작해 바로 재생한다. 씬 파일은 바뀌지 않는다.
/// </summary>
public class KTH_ShadowCutsceneWindow : EditorWindow
{
    private const string GameScene = "Assets/YIS/98.SceneMerge/SecoundMerge/MainGame.unity";
    private const string PendingKey = "KTH_ShadowCutscene.Pending";

    [SerializeField] private int foodCount = 3;
    [SerializeField] private bool infect = true;
    [SerializeField] private int falls = 3;
    private double playAt;

    [MenuItem("KTH/그림자 컷신 미리보기")]
    private static void Open() => GetWindow<KTH_ShadowCutsceneWindow>("그림자 컷신");

    private void OnEnable() => EditorApplication.playModeStateChanged += OnPlayModeChanged;
    private void OnDisable() => EditorApplication.playModeStateChanged -= OnPlayModeChanged;

    private void OnGUI()
    {
        foodCount = EditorGUILayout.IntSlider("가져가는 음식", foodCount, 1, 8);
        infect = EditorGUILayout.Toggle("음식을 감염시키기", infect);
        falls = EditorGUILayout.IntSlider("쓰러지는 사람 (썩은 음식 수)", falls, 0, KTH_ShadowOthers.Max + 1);
        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(KTH_ShadowCutscene.IsPlaying))
        {
            if (GUILayout.Button("재생", GUILayout.Height(36))) Play();
        }
        EditorGUILayout.HelpBox("플레이 중이 아니면 게임 씬으로 플레이를 시작한 뒤 재생합니다. 음식은 냉장고에서 무작위로 고르고, 끝나면 제자리로 돌아옵니다.\n빛의 색과 소리는 Resources/KTH_ShadowCutscene에서 바꿉니다.", MessageType.Info);
    }

    private void Play()
    {
        if (EditorApplication.isPlaying)
        {
            PlayNow();
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(GameScene);
        SessionState.SetBool(PendingKey, true);
        EditorApplication.EnterPlaymode();
    }

    private void OnPlayModeChanged(PlayModeStateChange state)
    {
        // 다음에 누르는 보통 플레이 버튼은 원래대로 지금 열린 씬에서 시작해야 한다.
        if (state == PlayModeStateChange.ExitingPlayMode || state == PlayModeStateChange.EnteredEditMode)
        {
            EditorSceneManager.playModeStartScene = null;
            SessionState.EraseBool(PendingKey);
        }
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(PendingKey, false)) return;
        SessionState.EraseBool(PendingKey);
        playAt = EditorApplication.timeSinceStartup + 0.7; // 냉장고와 HUD가 준비될 때까지 기다린다
    }

    private void Update()
    {
        if (playAt <= 0 || EditorApplication.timeSinceStartup < playAt) return;
        playAt = 0;
        if (EditorApplication.isPlaying) PlayNow();
    }

    private void PlayNow()
    {
        var foods = new List<KTH_Food>(FindObjectsByType<KTH_Food>(FindObjectsSortMode.None));
        foods.RemoveAll(food => !food.enabled);
        while (foods.Count > foodCount) foods.RemoveAt(Random.Range(0, foods.Count));
        if (foods.Count == 0)
        {
            Debug.LogWarning("이 씬에는 음식이 없어 컷신을 재생할 수 없습니다. 게임 씬에서 다시 눌러 주세요.");
            return;
        }
        if (infect)
            foreach (KTH_Food food in foods)
                for (int i = 0; i < 6; i++) food.Infect((Vector2)food.transform.position + Random.insideUnitCircle * food.Radius);
        KTH_ShadowCutscene.Play(foods, falls, true);
        Repaint();
    }
}
