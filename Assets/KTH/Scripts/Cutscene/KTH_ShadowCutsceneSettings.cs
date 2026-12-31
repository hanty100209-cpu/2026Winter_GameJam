using UnityEngine;

/// <summary>그림자 컷신의 셰이더, 빛의 색, 소리. Resources/KTH_ShadowCutscene.asset 하나만 쓴다.</summary>
[CreateAssetMenu(menuName = "KTH/Shadow Cutscene Settings", fileName = "KTH_ShadowCutscene")]
public class KTH_ShadowCutsceneSettings : ScriptableObject
{
    [Tooltip("끄면 게임에서 컷신이 나오지 않고 원래 연출이 그대로 나온다")]
    public bool playInGame = true;
    [Tooltip("켜면 스페이스나 ESC로 컷신을 넘길 수 있다")]
    public bool canSkip = true;

    [Header("셰이더 (빌드에 들어가도록 여기서 연결한다)")]
    public Shader shapesShader;
    public Shader overlayShader;
    public Shader wallShader;
    public Shader doorShader;

    [Header("음식")]
    [Tooltip("그림자가 실제로 집어 가는 음식 수. 가져가는 음식이 더 많으면 나머지는 그동안 그늘 속에서 사라진다")]
    [Min(1)] public int maxPulls = 4;

    [Header("배경")]
    [Tooltip("냉장고 연출에만 붙이는 주방 메시. 조명과 타이틀은 제외한다.")]
    public GameObject galleyBackground;

    [Header("빛")]
    [Tooltip("문틈으로 들어오는 빛")]
    public Color lightColor = new Color(0.93f, 0.64f, 0.30f);
    [Tooltip("그림자의 색")]
    public Color inkColor = new Color(0.03f, 0.045f, 0.06f);
    [Tooltip("빛줄기 바깥의 밝기"), Range(0f, 1f)]
    public float edgeLight = 0.05f;
    public Color wallColor = new Color(0.27f, 0.30f, 0.33f);
    public Color groutColor = new Color(0.245f, 0.27f, 0.30f);

    public Color doorColor = new Color(0.62f, 0.63f, 0.60f);

    [Header("소리")]
    [Range(0f, 1f)] public float volume = 1f;
    [Tooltip("냉장고 문이 열리는 소리")]
    public AudioClip doorSound;
    public AudioClip shadowSound;
    public AudioClip[] stepSounds;
    public AudioClip[] pullSounds;
    [Tooltip("곰팡이를 먹은 사람이 쓰러지기 시작할 때 내는 \"엑\" 소리. 쓰러지는 사람마다 한 번씩 난다")]
    public AudioClip crySound;
    [Tooltip("사람이 쓰러져 바닥에 닿는 소리. 쓰러지는 사람마다 한 번씩 난다")]
    public AudioClip fallSound;
    [Tooltip("불이 꺼지는 소리")]
    public AudioClip lightSound;

    private static KTH_ShadowCutsceneSettings loaded;

    public static KTH_ShadowCutsceneSettings Load()
    {
        if (loaded == null) loaded = Resources.Load<KTH_ShadowCutsceneSettings>("KTH_ShadowCutscene");
        if (loaded == null) Debug.LogError("Resources/KTH_ShadowCutscene.asset이 없어 그림자 컷신을 재생할 수 없습니다.");
        return loaded;
    }
}
