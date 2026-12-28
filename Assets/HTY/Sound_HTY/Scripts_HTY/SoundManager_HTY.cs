using System;
using System.Collections.Generic;
using UnityEngine;

namespace HTY.Sound
{
    [Serializable]
    public class Sound_HTY
    {
        [Tooltip("코드에서 부를 이름")] public string name;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
    }

    /// <summary>
    /// 배경음악과 효과음을 재생하는 싱글톤. 씬에 놓지 않아도 SoundManager_HTY.Instance를 처음 부를 때
    /// Resources/SoundManager_HTY 프리팹으로 생기고, 씬이 바뀌어도 사라지지 않는다.
    /// 전체 음량은 HUD 설정 창이 AudioListener.volume으로 조절하고, 여기서는 배경음악과 효과음의 비율만 다룬다.
    /// </summary>
    public class SoundManager_HTY : MonoBehaviour
    {
        const string PrefabName = "SoundManager_HTY";
        const string BgmVolumeKey = "HTY.Sound.BgmVolume";
        const string SfxVolumeKey = "HTY.Sound.SfxVolume";

        static SoundManager_HTY instance;
        static bool quitting;

        [Header("배경음악")]
        [SerializeField] List<Sound_HTY> bgmList = new List<Sound_HTY>();
        [Header("효과음")]
        [SerializeField] List<Sound_HTY> sfxList = new List<Sound_HTY>();

        AudioSource bgmSource, sfxSource;
        float bgmVolume, sfxVolume;

        // 배경음악은 지금 곡을 줄인 뒤 다음 곡을 키운다. nextClip이 null이면 멈추는 중이다.
        AudioClip nextClip;
        bool changing;
        float nextClipVolume, clipVolume, fade, fadeTime;

        /// <summary>게임이 꺼지는 중에는 null이다. OnDestroy 등에서 부를 때는 Instance?.PlaySfx(...)처럼 쓴다.</summary>
        public static SoundManager_HTY Instance
        {
            get
            {
                if (instance != null) return instance;
                if (quitting) return null;

                instance = FindFirstObjectByType<SoundManager_HTY>();
                if (instance == null)
                {
                    var prefab = Resources.Load<SoundManager_HTY>(PrefabName);
                    instance = prefab != null
                        ? Instantiate(prefab)
                        : new GameObject(PrefabName).AddComponent<SoundManager_HTY>();
                    instance.name = PrefabName;
                }
                // 씬에 놓은 매니저는 Awake보다 먼저 불릴 수 있다.
                instance.Initialize();
                return instance;
            }
        }

        /// <summary>배경음악 음량 0~1. 저장된다.</summary>
        public float BgmVolume
        {
            get => bgmVolume;
            set
            {
                bgmVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(BgmVolumeKey, bgmVolume);
                ApplyBgmVolume();
            }
        }

        /// <summary>효과음 음량 0~1. 저장된다.</summary>
        public float SfxVolume
        {
            get => sfxVolume;
            set
            {
                sfxVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(SfxVolumeKey, sfxVolume);
                sfxSource.volume = sfxVolume;
            }
        }

        /// <summary>목록에 등록한 배경음악을 반복 재생한다. 이미 나오는 곡이면 끊지 않는다.</summary>
        public void PlayBgm(string soundName, float fadeSeconds = 0.5f)
        {
            Sound_HTY sound = Find(bgmList, soundName, "배경음악");
            if (sound != null) PlayBgm(sound.clip, sound.volume, fadeSeconds);
        }

        public void PlayBgm(AudioClip clip, float volume = 1f, float fadeSeconds = 0.5f)
        {
            if (clip == null) return;
            ChangeBgm(clip, volume, fadeSeconds);
        }

        public void StopBgm(float fadeSeconds = 0.5f) => ChangeBgm(null, 0f, fadeSeconds);

        /// <summary>목록에 등록한 효과음을 한 번 재생한다. 여러 개가 겹쳐 나올 수 있다.</summary>
        public void PlaySfx(string soundName)
        {
            Sound_HTY sound = Find(sfxList, soundName, "효과음");
            if (sound != null) PlaySfx(sound.clip, sound.volume);
        }

        public void PlaySfx(AudioClip clip, float volume = 1f)
        {
            if (clip != null) sfxSource.PlayOneShot(clip, volume);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            quitting = false;
        }

        void Awake()
        {
            // 씬에 직접 놓은 것이 또 있으면 먼저 생긴 하나만 남긴다.
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            Initialize();
        }

        void Initialize()
        {
            if (bgmSource != null) return;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);

            bgmSource = AddSource();
            bgmSource.loop = true;
            sfxSource = AddSource();

            bgmVolume = PlayerPrefs.GetFloat(BgmVolumeKey, 1f);
            sfxVolume = PlayerPrefs.GetFloat(SfxVolumeKey, 1f);
            sfxSource.volume = sfxVolume;
        }

        // Inspector의 +로 추가한 첫 항목은 음량이 0이라 소리가 안 난다. 아직 비어 있는 항목은 1로 채운다.
        void OnValidate()
        {
            foreach (List<Sound_HTY> list in new[] { bgmList, sfxList })
                foreach (Sound_HTY sound in list)
                    if (string.IsNullOrEmpty(sound.name) && sound.clip == null && sound.volume == 0f) sound.volume = 1f;
        }

        void OnApplicationQuit() => quitting = true;

        void Update()
        {
            // 일시정지(timeScale 0) 중에도 음악 전환이 멈추지 않게 실제 시간을 쓴다.
            float step = fadeTime > 0f ? Time.unscaledDeltaTime / fadeTime : 1f;

            if (changing)
            {
                fade = bgmSource.isPlaying ? Mathf.MoveTowards(fade, 0f, step) : 0f;
                if (fade <= 0f) StartNextBgm();
            }
            else if (fade < 1f && bgmSource.isPlaying)
            {
                fade = Mathf.MoveTowards(fade, 1f, step);
            }
            else
            {
                return;
            }
            ApplyBgmVolume();
        }

        void ChangeBgm(AudioClip clip, float volume, float fadeSeconds)
        {
            fadeTime = Mathf.Max(0f, fadeSeconds);
            nextClip = clip;
            nextClipVolume = Mathf.Clamp01(volume);

            // 이미 나오는 곡이면 처음부터 다시 틀지 않는다. 멈추던 중이었다면 다시 커진다.
            changing = clip == null || !bgmSource.isPlaying || bgmSource.clip != clip;
            if (!changing)
            {
                clipVolume = nextClipVolume;
                ApplyBgmVolume();
            }
        }

        void StartNextBgm()
        {
            changing = false;
            bgmSource.Stop();
            bgmSource.clip = nextClip;
            clipVolume = nextClipVolume;
            fade = fadeTime > 0f ? 0f : 1f;
            ApplyBgmVolume();
            if (nextClip != null) bgmSource.Play();
        }

        void ApplyBgmVolume() => bgmSource.volume = bgmVolume * clipVolume * fade;

        AudioSource AddSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }

        Sound_HTY Find(List<Sound_HTY> list, string soundName, string kind)
        {
            Sound_HTY sound = list.Find(s => s.name == soundName);
            if (sound == null) Debug.LogWarning($"{kind} 목록에 '{soundName}'이(가) 없습니다.", this);
            else if (sound.clip == null) Debug.LogWarning($"{kind} '{soundName}'에 오디오 파일이 비어 있습니다.", this);
            return sound;
        }
    }
}
