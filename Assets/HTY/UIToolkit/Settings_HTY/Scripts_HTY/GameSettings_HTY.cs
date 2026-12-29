using HTY.Sound;
using UnityEngine;

namespace HTY.Settings
{
    /// <summary>타이틀과 메인이 함께 쓰는 설정값. 바꾸면 바로 적용되고 PlayerPrefs에 저장된다.</summary>
    public static class GameSettings_HTY
    {
        const string SoundKey = "HTY.Hud.SoundOn";
        const string VolumeKey = "HTY.Hud.Volume";

        /// <summary>끄면 음량 값은 그대로 두고 게임의 모든 소리를 끈다.</summary>
        public static bool SoundOn
        {
            get => PlayerPrefs.GetInt(SoundKey, 1) == 1;
            set
            {
                PlayerPrefs.SetInt(SoundKey, value ? 1 : 0);
                ApplySound();
            }
        }

        /// <summary>게임의 모든 소리에 적용되는 전체 음량 0~100.</summary>
        public static float MasterVolume
        {
            get => PlayerPrefs.GetFloat(VolumeKey, 100f);
            set
            {
                PlayerPrefs.SetFloat(VolumeKey, value);
                ApplySound();
            }
        }

        /// <summary>배경음악 음량 0~100. 사운드 매니저가 저장한다.</summary>
        public static float BgmVolume
        {
            get => SoundManager_HTY.Instance.BgmVolume * 100f;
            set => SoundManager_HTY.Instance.BgmVolume = value / 100f;
        }

        /// <summary>효과음 음량 0~100. 사운드 매니저가 저장한다.</summary>
        public static float SfxVolume
        {
            get => SoundManager_HTY.Instance.SfxVolume * 100f;
            set => SoundManager_HTY.Instance.SfxVolume = value / 100f;
        }

        // 설정 창을 열지 않아도 첫 씬부터 저장된 음량으로 시작한다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ApplySound() => AudioListener.volume = SoundOn ? MasterVolume / 100f : 0f;
    }
}
