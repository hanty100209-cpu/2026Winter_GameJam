using System.IO;
using JCY;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HTY.Title
{
    /// <summary>
    /// 이 버튼을 누르면 저장된 게임을 모두 지워서 처음부터 시작하게 한다.
    /// 타이틀의 시작하기 버튼(StartButton)에는 저절로 붙는다. 다른 버튼에도 쓰려면 직접 붙이면 된다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public class NewGameTrigger_HTY : MonoBehaviour
    {
        Button button;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= Attach;
            SceneManager.sceneLoaded += Attach;
        }

        static void Attach(Scene scene, LoadSceneMode mode)
        {
            foreach (StartButton start in FindObjectsByType<StartButton>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!start.TryGetComponent(out NewGameTrigger_HTY _)) start.gameObject.AddComponent<NewGameTrigger_HTY>();
        }

        void Awake() => button = GetComponent<Button>();
        void OnEnable() => button.onClick.AddListener(ResetGame);
        void OnDisable() => button.onClick.RemoveListener(ResetGame);

        /// <summary>일차, 생존 인간 수, 영양과 수분, 찍은 증강, 튜토리얼 기록을 지운다. 소리 설정은 남긴다.</summary>
        public static void ResetGame()
        {
            // 진행 상태는 씬 이름마다 따로 저장된다.
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
                SaveData_JCY.Delete(Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i)));
            Tutorial_JCY.ClearRecord();
        }
    }
}
