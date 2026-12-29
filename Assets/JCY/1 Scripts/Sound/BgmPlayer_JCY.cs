using HTY.Sound;
using UnityEngine;

namespace JCY
{
    /// <summary>게임이 켜지면 배경음악을 튼다. 씬이 바뀌어도 SoundManager_HTY가 끊지 않고 반복한다.</summary>
    public static class BgmPlayer_JCY
    {
        private const string ClipPath = "Bgm/Bgm_Main_JCY";
        private const float Volume = 0.35f; // 원본이 커서 효과음이 묻히지 않게 줄인다
        private const float FadeTime = 1.5f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Play()
        {
            var clip = Resources.Load<AudioClip>(ClipPath);
            if (clip == null)
            {
                Debug.LogWarning($"Resources에 {ClipPath} 파일이 없어 배경음악이 나지 않습니다.");
                return;
            }
            SoundManager_HTY manager = SoundManager_HTY.Instance;
            if (manager != null) manager.PlayBgm(clip, Volume, FadeTime);
        }
    }
}
