using System;
using UnityEngine;

/// <summary>모든 버튼이 같이 쓰는 소리. Resources/KTH_ButtonSound 하나만 쓴다.</summary>
[CreateAssetMenu(fileName = AssetName, menuName = "KTH/버튼 소리")]
public class KTH_ButtonSound : ScriptableObject
{
    [Serializable]
    public struct Sound
    {
        public AudioClip clip;
        [Range(0f, 1f)] public float volume;
    }

    private const string AssetName = "KTH_ButtonSound";
    private static KTH_ButtonSound loaded;

    [Tooltip("마우스를 올렸을 때")]
    [SerializeField] private Sound hover;
    [Tooltip("눌렀을 때")]
    [SerializeField] private Sound press;

    public Sound Hover => hover;
    public Sound Press => press;

    /// <summary>에셋이 없으면 null이다.</summary>
    public static KTH_ButtonSound Load()
    {
        if (loaded == null) loaded = Resources.Load<KTH_ButtonSound>(AssetName);
        return loaded;
    }
}
