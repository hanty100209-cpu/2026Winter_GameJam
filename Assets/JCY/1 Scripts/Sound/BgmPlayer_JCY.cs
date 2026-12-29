using System.Collections.Generic;
using HTY.Hud;
using HTY.Sound;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JCY
{
    /// <summary>
    /// 게임이 켜지면 배경음악을 틀고, 일차가 바뀔 때마다 다른 곡을 무작위로 고른다.
    /// 저절로 생기므로 씬에 놓을 필요가 없다. 반복과 곡 사이의 전환은 SoundManager_HTY가 한다.
    /// </summary>
    public class BgmPlayer_JCY : MonoBehaviour
    {
        // 곡을 늘리려면 Resources/Bgm에 파일을 넣고 이름을 여기에 적는다.
        private static readonly string[] Songs = { "Bgm_SneakyGroove_JCY", "Bgm_QuirkyJazz_JCY", "Bgm_Indie_JCY" };
        private const string Folder = "Bgm/";
        private const float Volume = 0.25f; // 원본이 커서 효과음이 묻히지 않게 줄인다
        private const float FadeTime = 1.5f;

        private readonly List<AudioClip> clips = new List<AudioClip>();
        private AudioClip current;
        private DishOrder_HTY order; // 일차가 없는 씬에서는 null
        private int day; // 마지막으로 확인한 일차. 씬이 막 열렸으면 0

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            DontDestroyOnLoad(new GameObject(nameof(BgmPlayer_JCY)).AddComponent<BgmPlayer_JCY>().gameObject);
        }

        private void Awake()
        {
            foreach (string song in Songs)
            {
                var clip = Resources.Load<AudioClip>(Folder + song);
                if (clip != null) clips.Add(clip);
                else Debug.LogWarning($"Resources에 {Folder + song} 파일이 없어 이 배경음악은 빼고 재생합니다.");
            }
            SceneManager.sceneLoaded += OnSceneLoaded;
            FindOrder();
            PlayNext();
        }

        private void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => FindOrder();

        private void FindOrder()
        {
            order = FindFirstObjectByType<DishOrder_HTY>();
            day = 0;
        }

        // 일차 숫자는 화면이 덮여 있는 동안 바뀐다.
        private void Update()
        {
            if (order == null || order.Day == day) return;
            // 씬에 들어올 때는 저장한 일차를 읽기만 하고, 나오던 곡을 그대로 이어 간다.
            bool isNextDay = day > 0;
            day = order.Day;
            if (isNextDay) PlayNext();
        }

        // 방금 나온 곡은 빼고 고른다. 곡이 하나뿐이면 그 곡을 계속 튼다.
        private void PlayNext()
        {
            List<AudioClip> choices = clips.FindAll(clip => clip != current);
            if (choices.Count == 0) return;
            current = choices[Random.Range(0, choices.Count)];
            SoundManager_HTY manager = SoundManager_HTY.Instance;
            if (manager != null) manager.PlayBgm(current, Volume, FadeTime);
        }
    }
}
