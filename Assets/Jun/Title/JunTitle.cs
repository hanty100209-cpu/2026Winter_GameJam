using System.Collections;
using HTY.Sound;
using HTY.Title;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// 타이틀 화면. 냉장고가 웅웅거리다 가끔 덜컹하고, 마우스를 올리면 문이 살짝 열린다.
/// 누르면 문이 눌렸다가 활짝 열리고, 빛 속으로 들어가 게임 씬을 연다.
/// 문에 붙은 제목 글자와 설정 포스트잇의 입력도 여기서 나눠 준다.
/// </summary>
public class JunTitle : MonoBehaviour
{
    [Header("연결")]
    [SerializeField] Camera view;
    [SerializeField] Transform fridge;
    [SerializeField] Transform door;
    [Tooltip("문 앞면. 오른쪽이 x, 위쪽이 y")]
    [SerializeField] Transform doorFace;
    [Tooltip("이 상자 안에 마우스가 있으면 냉장고를 가리킨 것으로 본다")]
    [SerializeField] Collider fridgeArea;
    [SerializeField] JunTitleNote note;
    [SerializeField] GameObject settings;

    [Header("시작")]
    [Tooltip("시작하면 열리는 씬의 경로. 빌드에서도 열리려면 Build Settings에 들어 있어야 한다")]
    [SerializeField] string gameScenePath = "Assets/Jun/SecoundMerge/MainGame.unity";
    [Tooltip("시작할 때 저장된 진행을 지운다. 지금 타이틀의 시작하기 버튼과 같다")]
    [SerializeField] bool resetSave = true;

    [Header("웅웅과 덜컹")]
    [SerializeField, Min(0f)] float humShake = 0.0012f;
    [SerializeField] Vector2 rattleEvery = new Vector2(5f, 9f);
    [SerializeField, Min(0f)] float rattleAngle = 0.9f;

    [Header("문")]
    [SerializeField] float ajarAngle = 24f;
    [SerializeField] float openAngle = 118f;
    [Tooltip("다 열렸을 때 카메라가 도착하는 곳")]
    [SerializeField] Transform inside;

    [Header("빛과 냉기")]
    [SerializeField] Light coldLight;
    [SerializeField] Renderer glow;
    [SerializeField] Renderer gapGlow;
    [SerializeField] ParticleSystem mist;

    [Header("소리")]
    [SerializeField] AudioSource hum;
    [SerializeField, Range(0f, 1f)] float humVolume = 0.35f;
    [SerializeField] AudioClip rattleSound, ajarSound, closeSound, pressSound, openSound, pickSound, stickSound, paperSound;

    static readonly int ColorId = Shader.PropertyToID("_Color");

    JunTitleMagnet[] magnets;
    JunTitleMagnet dragged, hoveredMagnet;
    bool pressedFridge, pressedNote, hoveringFridge, starting, hurry;
    Vector3 fridgeHome;
    Quaternion fridgeRotation, doorRotation;
    float angle, angleSpeed, nextRattle, rattleTime = 10f, push;
    MaterialPropertyBlock block;
    Color glowColor, gapColor;

    void Awake()
    {
        magnets = doorFace.GetComponentsInChildren<JunTitleMagnet>();
        fridgeHome = fridge.localPosition;
        fridgeRotation = fridge.localRotation;
        doorRotation = door.localRotation;
        block = new MaterialPropertyBlock();
        glowColor = glow.sharedMaterial.GetColor(ColorId);
        gapColor = gapGlow.sharedMaterial.GetColor(ColorId);
        nextRattle = Random.Range(2f, 4f);
        ShowLight();
    }

    void Update()
    {
        if (!starting)
        {
            ReadPointer();
            MoveDoor();
        }
        else if (Pointer.current != null && Pointer.current.press.wasPressedThisFrame) hurry = true;

        Shake();
        ShowLight();
    }

    // ───── 입력 ─────

    void ReadPointer()
    {
        Pointer pointer = Pointer.current;
        if (pointer == null || settings.activeSelf)
        {
            Release();
            SetHover(null, false, false);
            pressedFridge = pressedNote = false;
            return;
        }

        Ray ray = view.ScreenPointToRay(pointer.position.ReadValue());
        if (dragged != null)
        {
            if (pointer.press.isPressed) dragged.DragTo(OnDoor(ray));
            else Release();
            SetHover(dragged, false, true);
            return;
        }

        // 포스트잇이 맨 위에 있고, 글자끼리 겹치면 앞에 있는 것을 고른다.
        JunTitleMagnet magnet = null;
        float nearest = float.MaxValue;
        bool onNote = note.Area.Raycast(ray, out _, 100f);
        foreach (JunTitleMagnet m in magnets)
            if (!onNote && m.Area.Raycast(ray, out RaycastHit hit, 100f) && hit.distance < nearest)
            {
                nearest = hit.distance;
                magnet = m;
            }
        bool onFridge = magnet != null || onNote || fridgeArea.Raycast(ray, out _, 100f);
        SetHover(magnet, onNote, onFridge);

        if (pointer.press.wasPressedThisFrame)
        {
            pressedNote = onNote;
            pressedFridge = onFridge && !onNote && magnet == null;
            if (magnet != null)
            {
                dragged = magnet;
                dragged.Pick(OnDoor(ray));
                Play(pickSound, 0.6f);
            }
        }
        if (pointer.press.wasReleasedThisFrame)
        {
            if (pressedNote && onNote)
            {
                Play(paperSound, 0.8f);
                settings.SetActive(true);
            }
            else if (pressedFridge && onFridge && !onNote && magnet == null) Begin();
            pressedNote = pressedFridge = false;
        }
    }

    Vector2 OnDoor(Ray ray)
    {
        var plane = new Plane(doorFace.forward, doorFace.position);
        return plane.Raycast(ray, out float distance)
            ? (Vector2)doorFace.InverseTransformPoint(ray.GetPoint(distance))
            : (Vector2)dragged.transform.localPosition;
    }

    void Release()
    {
        if (dragged == null) return;
        dragged.Drop();
        dragged = null;
        Stack();
        Play(stickSound, 0.8f);
    }

    // 겹친 글자는 나중에 붙인 것이 위에 얹힌다.
    void Stack()
    {
        System.Array.Sort(magnets, (a, b) => a.DropOrder.CompareTo(b.DropOrder));
        for (int i = 0; i < magnets.Length; i++)
        {
            float height = 0f;
            for (int j = 0; j < i; j++)
                if (magnets[i].Overlaps(magnets[j])) height = Mathf.Max(height, magnets[j].BaseHeight + magnets[j].Thickness);
            magnets[i].BaseHeight = height;
        }

        // 포스트잇은 늘 맨 위에 둬서 설정이 가려지지 않게 한다.
        float top = 0f;
        foreach (JunTitleMagnet magnet in magnets)
            if (magnet.Overlaps(note.transform.localPosition, note.transform.localScale.x)) top = Mathf.Max(top, magnet.BaseHeight + magnet.Thickness);
        note.BaseHeight = top;
    }

    void SetHover(JunTitleMagnet magnet, bool onNote, bool onFridge)
    {
        if (magnet != hoveredMagnet)
        {
            if (hoveredMagnet != null) hoveredMagnet.Hovered = false;
            hoveredMagnet = magnet;
            if (magnet != null) magnet.Hovered = true;
        }
        if (onNote && !note.Hovered) Play(paperSound, 0.35f);
        note.Hovered = onNote;

        if (onFridge == hoveringFridge) return;
        hoveringFridge = onFridge;
        if (onFridge)
        {
            Play(ajarSound, 0.7f);
            mist.Play();
        }
        else mist.Stop();
    }

    // ───── 냉장고 ─────

    void MoveDoor()
    {
        float target = hoveringFridge ? ajarAngle : 0f;
        float before = angle;
        float dt = Mathf.Min(Time.deltaTime, 0.03f);
        // 열릴 때는 부드럽게, 닫힐 때는 자석에 끌리듯 빠르게.
        angleSpeed += ((target - angle) * (hoveringFridge ? 70f : 160f) - angleSpeed * (hoveringFridge ? 11f : 14f)) * dt;
        angle += angleSpeed * dt;
        if (angle >= 0f) return;

        angle = 0f;
        angleSpeed = 0f;
        if (before <= 0f) return;
        Play(closeSound, 0.7f);
        Jiggle(25f);
    }

    void Shake()
    {
        float time = Time.time;
        var offset = new Vector3(Mathf.Sin(time * 91f), Mathf.Sin(time * 117f) * 0.5f, 0f) * humShake;

        nextRattle -= Time.deltaTime;
        if (nextRattle <= 0f && !starting)
        {
            nextRattle = Random.Range(rattleEvery.x, rattleEvery.y);
            rattleTime = 0f;
            Play(rattleSound, 0.8f);
            Jiggle(70f);
        }

        // 덜컹, 덜컹. 두 번 흔들리고 잦아든다.
        rattleTime += Time.deltaTime;
        float first = Mathf.Exp(-rattleTime * 9f);
        float second = rattleTime > 0.2f ? 0.6f * Mathf.Exp(-(rattleTime - 0.2f) * 9f) : 0f;
        float rattle = first + second;
        float roll = Mathf.Sin(rattleTime * 55f) * rattle * rattleAngle;
        offset.y += Mathf.Abs(Mathf.Sin(rattleTime * 31f)) * rattle * 0.018f;
        offset.z += push;

        fridge.localPosition = fridgeHome + offset;
        fridge.localRotation = fridgeRotation * Quaternion.Euler(0f, 0f, roll);
        float doorRattle = Mathf.Abs(Mathf.Sin(rattleTime * 40f)) * rattle * 1.6f;
        door.localRotation = doorRotation * Quaternion.Euler(0f, angle + doorRattle, 0f);
    }

    void Jiggle(float power)
    {
        foreach (JunTitleMagnet magnet in magnets) magnet.Jiggle(power);
        note.Jiggle(power);
    }

    void ShowLight()
    {
        float ajar = Mathf.Clamp01(angle / ajarAngle);
        float open = Mathf.InverseLerp(ajarAngle, openAngle, angle);
        coldLight.intensity = ajar * 2.2f + open * 10f;
        SetColor(glow, glowColor * (ajar * 0.8f + open * 1.6f));
        // 틈에서 번지는 빛은 문이 활짝 열리면 사라진다.
        SetColor(gapGlow, gapColor * (ajar * (1f - open) * (0.92f + 0.08f * Mathf.Sin(Time.time * 13f))));
        hum.volume = humVolume * SoundManager_HTY.Instance.SfxVolume * (1f + ajar * 0.6f);
        hum.pitch = 1f + ajar * 0.06f;
    }

    void SetColor(Renderer target, Color color)
    {
        block.SetColor(ColorId, color);
        target.SetPropertyBlock(block);
    }

    static void Play(AudioClip clip, float volume) => SoundManager_HTY.Instance.PlaySfx(clip, volume);

    // ───── 시작 ─────

    void Begin()
    {
#if !UNITY_EDITOR
        if (!Application.CanStreamedLevelBeLoaded(gameScenePath))
        {
            Debug.LogError($"JunTitle: '{gameScenePath}' 씬이 Build Settings에 없습니다.", this);
            return;
        }
#endif
        starting = true;
        SetHover(null, false, true);
        StartCoroutine(Enter());
    }

    AsyncOperation Load()
    {
#if UNITY_EDITOR
        // 에디터에서는 Build Settings에 없어도 열린다.
        return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(gameScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
        return SceneManager.LoadSceneAsync(gameScenePath);
#endif
    }

    IEnumerator Enter()
    {
        JunTitleCover cover = JunTitleCover.Create();
        AsyncOperation loading = Load();
        loading.allowSceneActivation = false;

        // 1. 꾹 눌린다.
        Play(pressSound, 0.9f);
        float from = angle;
        yield return Run(0.13f, t =>
        {
            angle = Mathf.Lerp(from, 0f, t * t);
            push = 0.035f * t;
        });
        yield return Run(0.09f, t => push = 0.035f);

        // 2. 쩍 하고 떨어진 뒤 활짝 열린다.
        Play(openSound, 1f);
        Jiggle(160f);
        float crackAngle = ajarAngle + 12f;
        // 냉기가 문틈이 아니라 안쪽 전체에서 앞으로 쏟아지게 한다.
        ParticleSystem.ShapeModule shape = mist.shape;
        shape.scale = new Vector3(1f, 1.9f, 0.05f);
        mist.transform.SetPositionAndRotation(inside.position + Vector3.forward * 0.15f, Quaternion.LookRotation(Vector3.back));
        mist.Emit(90);
        yield return Run(0.1f, t =>
        {
            angle = Mathf.Lerp(0f, crackAngle, 1f - (1f - t) * (1f - t));
            push = Mathf.Lerp(0.035f, -0.03f, t);
        });

        Vector3 startPosition = view.transform.position;
        Quaternion startRotation = view.transform.rotation;
        yield return Run(1.25f, t =>
        {
            float swing = Mathf.Clamp01(t * 1.7f);
            angle = Mathf.Lerp(crackAngle, openAngle, 1f - Mathf.Pow(1f - swing, 3f));
            push = Mathf.Lerp(-0.03f, 0f, swing);

            // 3. 빛 속으로 들어간다.
            float move = Mathf.Clamp01((t - 0.12f) / 0.88f);
            move = move * move * (3f - 2f * move) * Mathf.Lerp(0.75f, 1f, move);
            view.transform.SetPositionAndRotation(
                Vector3.Lerp(startPosition, inside.position, move),
                Quaternion.Slerp(startRotation, inside.rotation, move));
            cover.Alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.95f, t));
        });
        cover.Alpha = 1f;

        while (loading.progress < 0.9f) yield return null; // 활성화를 막아 두면 0.9에서 멈춘다.
        if (resetSave) NewGameTrigger_HTY.ResetGame();
        cover.OpenAfter(loading);
        loading.allowSceneActivation = true;
    }

    // 한 번 더 누르면 빨리 넘어간다.
    IEnumerator Run(float duration, System.Action<float> apply)
    {
        for (float time = 0f; time < duration; time += Time.deltaTime * (hurry ? 5f : 1f))
        {
            apply(time / duration);
            yield return null;
        }
        apply(1f);
    }
}
