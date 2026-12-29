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

        private const float ComboHitTime = 3f;     // 같은 음식을 이 시간 안에 또 맞히면 소리가 한 음 높아진다
        private const int MaxHitStep = 7;
        private const int PitchSourceCount = 8;    // 높이를 바꾼 소리가 동시에 나는 최대 개수

        private static readonly float[] Scale = { 0f, 2f, 4f, 5f, 7f, 9f, 11f };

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
        private readonly AudioSource[] pitchSources = new AudioSource[PitchSourceCount];
        private int nextPitchSource;
        private KTH_Food lastHitFood;
        private float lastHitTime = float.NegativeInfinity;
        private int hitStep;

        /// <summary>효과음을 한 번 낸다. 균사가 없는 씬에서는 아무 일도 없다.</summary>
        public static void Play(MyceliumSfx_JCY kind)
        {
            if (instance != null) instance.PlaySfx(kind);
        }

        /// <summary>효과음을 pitch 높이로 한 번 낸다. 1보다 크면 높고 가볍게, 작으면 낮고 묵직하게 들린다.</summary>
        public static void Play(MyceliumSfx_JCY kind, float pitch)
        {
            if (instance != null) instance.PlaySfx(kind, pitch);
        }

        /// <summary>목록에 없는 소리를 한 번 낸다.</summary>
        public static void Play(AudioClip clip, float volume, float pitch = 1f)
        {
            if (instance != null) instance.PlayClip(clip, volume, pitch);
        }

        /// <summary>도레미파솔라시도로 step만큼 올라간 음높이. 0이면 원래 높이이다.</summary>
        public static float ToPitch(int step)
        {
            int octave = step / Scale.Length;
            return Mathf.Pow(2f, octave + Scale[step % Scale.Length] / 12f);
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
            for (int i = 0; i < PitchSourceCount; i++) pitchSources[i] = CreateSource();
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
            FoodPop_JCY.Popped += OnPopped;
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
            FoodPop_JCY.Popped -= OnPopped;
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

        private bool PlaySfx(MyceliumSfx_JCY kind, float pitch = 1f)
        {
            MyceliumSoundSO_JCY.Sfx sfx = sounds.Get(kind);
            if (sfx.clips == null || sfx.clips.Length == 0) return false;
            if (nextTimes.TryGetValue(kind, out float next) && Time.unscaledTime < next) return false;
            nextTimes[kind] = Time.unscaledTime + sfx.minInterval;

            PlayClip(sfx.clips[Random.Range(0, sfx.clips.Length)], sfx.volume, pitch);
            return true;
        }

        private void PlayClip(AudioClip clip, float volume, float pitch)
        {
            SoundManager_HTY manager = SoundManager_HTY.Instance;
            if (manager == null || sounds == null) return;
            if (pitch == 1f)
            {
                manager.PlaySfx(clip, volume);
                return;
            }
            // 높이를 바꾸면 그 AudioSource의 다른 소리까지 함께 바뀌므로 돌아가며 따로 쓴다.
            AudioSource source = pitchSources[nextPitchSource];
            nextPitchSource = (nextPitchSource + 1) % PitchSourceCount;
            source.clip = clip;
            source.pitch = pitch;
            source.volume = volume * manager.SfxVolume;
            source.Play();
        }

        private AudioSource CreateLoop(MyceliumSoundSO_JCY.Loop loop)
        {
            AudioSource source = CreateSource();
            source.loop = true;
            source.volume = 0f;
            source.clip = loop.clip;
            return source;
        }

        private AudioSource CreateSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }

        private void OnShot(Vector2 position) => PlaySfx(MyceliumSfx_JCY.Shoot);

        private void OnFoodTouched(KTH_Food food, Vector2 position)
        {
            if (food.IsFullyInfected) return; // 이미 다 썩은 음식을 지나가는 것뿐이다
            lastInfectTime = Time.time;

            // 같은 음식을 이어서 맞힐수록 한 음씩 높아진다.
            int step = food == lastHitFood && Time.time - lastHitTime < ComboHitTime ? Mathf.Min(hitStep + 1, MaxHitStep) : 0;
            if (!PlaySfx(MyceliumSfx_JCY.Infect, ToPitch(step))) return;
            hitStep = step;
            lastHitFood = food;
            lastHitTime = Time.time;
        }

        // 작은 음식은 톡, 큰 음식은 쾅. 연쇄가 이어지면 한 음씩 높아진다.
        private void OnPopped(KTH_Food food, float power)
        {
            float chain = ToPitch(Mathf.Clamp(RotChain_JCY.Count - 1, 0, MaxHitStep));
            PlaySfx(MyceliumSfx_JCY.RotDone, Mathf.Lerp(1.35f, 0.85f, power) * chain);
            PlaySfx(MyceliumSfx_JCY.SporePop, Mathf.Lerp(1.5f, 0.6f, power));
        }
        private void OnSporeLaunched(Vector2 position) => PlaySfx(MyceliumSfx_JCY.SporeRelease);
        private void OnSporeExploded(Vector2 position) => PlaySfx(MyceliumSfx_JCY.SporePop);
        private void OnBloomed(Vector2 position) => PlaySfx(MyceliumSfx_JCY.FoodBurst);
    }
}
