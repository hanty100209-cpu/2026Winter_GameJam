using System.Collections.Generic;
using HTY.Sound;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JCY
{
    /// <summary>
    /// 균사가 뻗고, 음식이 썩고, 포자가 터지는 소리를 낸다. 음량은 설정 창의 효과음 음량을 따른다.
    /// 균사가 있는 씬이면 자동으로 붙으므로 씬에 없어도 된다. 소리와 음량은 Resources/MyceliumSound_JCY 에셋에서 바꾼다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(KTH_MyceliumNetwork))]
    public class MyceliumSound_JCY : MonoBehaviour
    {
        private const string SoundSetName = "MyceliumSound_JCY";
        private const float FadeInTime = 0.08f;
        private const float FadeOutTime = 0.4f;
        private const float FreshRotTime = 1.5f;  // 닿은 직후 이만큼은 썩는 소리가 크게 난다
        private const float QuietRotLevel = 0.35f; // 그 뒤 천천히 번지는 동안의 크기

        private static MyceliumSound_JCY instance;

        private readonly Dictionary<MyceliumSfx_JCY, float> nextTimes = new Dictionary<MyceliumSfx_JCY, float>();
        private MyceliumSoundSO_JCY sounds;
        private KTH_MyceliumNetwork network;
        private KTH_MoldBurst moldBurst;
        private KTH_FoodManager foods;
        private BranchBurst_JCY branchBurst;
        private AudioSource growSource, rotSource;
        private float growLevel, rotLevel;
        private float lastInfectTime = float.NegativeInfinity;

        /// <summary>효과음을 한 번 낸다. 균사가 없는 씬에서는 아무 일도 없다.</summary>
        public static void Play(MyceliumSfx_JCY kind)
        {
            if (instance != null) instance.PlaySfx(kind);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AttachToEveryScene()
        {
            SceneManager.sceneLoaded -= Attach;
            SceneManager.sceneLoaded += Attach;
        }

        private static void Attach(Scene scene, LoadSceneMode mode)
        {
            var target = FindFirstObjectByType<KTH_MyceliumNetwork>();
            if (target != null && !target.TryGetComponent(out MyceliumSound_JCY _)) target.gameObject.AddComponent<MyceliumSound_JCY>();
        }

        private void Awake()
        {
            sounds = Resources.Load<MyceliumSoundSO_JCY>(SoundSetName);
            if (sounds == null)
            {
                Debug.LogWarning($"Resources에 {SoundSetName} 에셋이 없어 균사 소리가 나지 않습니다.", this);
                enabled = false;
                return;
            }
            instance = this;
            network = GetComponent<KTH_MyceliumNetwork>();
            growSource = CreateLoop(sounds.Grow);
            rotSource = CreateLoop(sounds.Rot);
        }

        // KTH_MoldBurst는 네트워크의 Awake에서 붙으므로 그 뒤에 연결한다.
        private void Start()
        {
            network.Shot += OnShot;
            network.FoodTouched += OnFoodTouched;
            if (TryGetComponent(out moldBurst))
            {
                moldBurst.SporeLaunched += OnSporeLaunched;
                moldBurst.SporeExploded += OnSporeExploded;
                moldBurst.Bloomed += OnBloomed;
            }
            foods = KTH_FoodManager.Instance;
            if (foods != null) foods.FullyInfected += OnFullyInfected;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            if (network != null)
            {
                network.Shot -= OnShot;
                network.FoodTouched -= OnFoodTouched;
            }
            if (moldBurst != null)
            {
                moldBurst.SporeLaunched -= OnSporeLaunched;
                moldBurst.SporeExploded -= OnSporeExploded;
                moldBurst.Bloomed -= OnBloomed;
            }
            if (foods != null) foods.FullyInfected -= OnFullyInfected;
        }

        private void Update()
        {
            SoundManager_HTY manager = SoundManager_HTY.Instance;
            if (manager == null) return;

            // 능력을 얻으면 그때 붙으므로 계속 찾는다.
            if (branchBurst == null) TryGetComponent(out branchBurst);

            bool paused = Time.timeScale == 0f;
            bool growing = network.IsGrowing || (branchBurst != null && branchBurst.IsGrowing);
            UpdateLoop(growSource, ref growLevel, !paused && growing ? 1f : 0f, sounds.Grow.volume * manager.SfxVolume);
            UpdateLoop(rotSource, ref rotLevel, paused ? 0f : GetRotLevel(), sounds.Rot.volume * manager.SfxVolume);
        }

        private float GetRotLevel()
        {
            if (foods == null) return 0f;
            foreach (KTH_Food food in foods.Foods)
            {
                if (!food.IsInfected || food.IsFullyInfected) continue;
                return Time.time - lastInfectTime < FreshRotTime ? 1f : QuietRotLevel;
            }
            return 0f;
        }

        private static void UpdateLoop(AudioSource source, ref float level, float target, float volume)
        {
            float fadeTime = target > level ? FadeInTime : FadeOutTime;
            level = Mathf.MoveTowards(level, target, Time.unscaledDeltaTime / fadeTime);
            source.volume = level * volume;

            if (level <= 0f)
            {
                if (source.isPlaying) source.Pause();
            }
            else if (!source.isPlaying && source.clip != null)
            {
                source.Play();
            }
        }

        private void PlaySfx(MyceliumSfx_JCY kind)
        {
            MyceliumSoundSO_JCY.Sfx sfx = sounds.Get(kind);
            if (sfx.clips == null || sfx.clips.Length == 0) return;
            if (nextTimes.TryGetValue(kind, out float next) && Time.unscaledTime < next) return;
            nextTimes[kind] = Time.unscaledTime + sfx.minInterval;

            SoundManager_HTY manager = SoundManager_HTY.Instance;
            if (manager != null) manager.PlaySfx(sfx.clips[Random.Range(0, sfx.clips.Length)], sfx.volume);
        }

        private AudioSource CreateLoop(MyceliumSoundSO_JCY.Loop loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.clip = loop.clip;
            return source;
        }

        private void OnShot(Vector2 position) => PlaySfx(MyceliumSfx_JCY.Shoot);

        private void OnFoodTouched(KTH_Food food, Vector2 position)
        {
            if (food.IsFullyInfected) return; // 이미 다 썩은 음식을 지나가는 것뿐이다
            lastInfectTime = Time.time;
            PlaySfx(MyceliumSfx_JCY.Infect);
        }

        private void OnFullyInfected(KTH_Food food) => PlaySfx(MyceliumSfx_JCY.RotDone);
        private void OnSporeLaunched(Vector2 position) => PlaySfx(MyceliumSfx_JCY.SporeRelease);
        private void OnSporeExploded(Vector2 position) => PlaySfx(MyceliumSfx_JCY.SporePop);
        private void OnBloomed(Vector2 position) => PlaySfx(MyceliumSfx_JCY.FoodBurst);
    }
}
