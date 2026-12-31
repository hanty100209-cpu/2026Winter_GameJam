using JCY;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>강공, 바닥 뚫기, 이벤트 소리. Resources/KTH_Event 폴더의 소리를 이름으로 부른다. 음량은 설정 창의 효과음 음량을 따른다.</summary>
public static class KTH_EventSound
{
    public const string Break = "Break", Charge = "Charge", Heavy = "Heavy", Big = "Big", Wind = "Wind", PowerDown = "PowerDown";

    private const string Folder = "KTH_Event/";
    private const int DigCount = 2;

    /// <summary>소리 파일. 없으면 null.</summary>
    public static AudioClip Load(string clipName) => Resources.Load<AudioClip>(Folder + clipName);

    public static void Play(string clipName, float volume = 1f, float pitch = 1f)
    {
        AudioClip clip = Load(clipName);
        if (clip != null) MyceliumSound_JCY.Play(clip, volume, pitch);
    }

    /// <summary>벽을 파는 소리. worn(0~1)이 클수록 높고 급하게 들린다.</summary>
    public static void Dig(float worn) =>
        Play("Dig_" + Random.Range(1, DigCount + 1), Mathf.Lerp(0.35f, 0.6f, worn), Mathf.Lerp(0.8f, 1.25f, worn) * Random.Range(0.95f, 1.05f));
}
