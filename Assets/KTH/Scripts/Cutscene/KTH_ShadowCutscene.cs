using System;
using System.Collections.Generic;
using System.Linq;
using HTY.Fridge;
using HTY.Sound;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using Random = UnityEngine.Random;

/// <summary>
/// 냉장고에 드리운 그림자로 보여 주는 컷신. 어둠에 문틈의 빛이 갈라져 들어오고, 큰 그림자가 다가와 음식을 집어 간다.
/// 음식을 다 챙긴 사람이 걸어 나가면 게임으로 돌아온다. 재생하는 동안 게임 시간, 조작, UI를 멈추고 끝나면 모두 되돌린다.
/// </summary>
[DefaultExecutionOrder(2000)] // 다른 스크립트가 카메라와 음식을 다 움직인 뒤에 덮어쓴다
public class KTH_ShadowCutscene : MonoBehaviour
{
    private const int OverlayOrder = 20000;
    private const float WallZ = 4f;
    private const float DoorWidth = 54f, DoorHeight = 112f, DoorZ = -4f;
    private const float FullFridgeHeight = 104f;
    // 냉장고 모델을 게임 속 내부에 맞추는 값. 이 크기와 높이에서 모델의 입구가 게임의 바닥(-49.2), 천장(37), 양옆 벽과 겹친다.
    private const float FridgeFit = 1.05f, FridgeCenterY = -9.9f;
    private const float OpeningWidth = 48.2f, OpeningHeight = 86f, OpeningCenterY = -6.2f;
    private const string SurroundName = "Maris_Surround"; // 게임에서 냉장고 테두리만 보여 주는 메시. 모델과 겹친다
    private const float AreaScale = 1.3f; // 그림자 텍스처가 화면보다 넓게 덮는 비율
    private const float MaxStep = 0.05f;  // 잠깐 끊겨도 동작을 건너뛰지 않는다

    /// <summary>지금 재생 중인 컷신이 있는지.</summary>
    public static bool IsPlaying { get; private set; }
    /// <summary>0보다 크면 실제 시간 대신 매 프레임 이만큼 나아간다. 영상을 뽑을 때 쓴다.</summary>
    public static float FixedStep;

    /// <summary>재생한 시간 (초).</summary>
    public float Clock { get; private set; }
    public KTH_ShadowTimeline Line { get; private set; }

    private KTH_ShadowCutsceneSettings settings;
    private Camera view;
    private UniversalAdditionalCameraData viewData;
    private bool requiredDepth;
    private Vector3 cameraHome, cameraFar;
    private float frameHeight, aspect, timeScale;
    private bool keepFoods, returning;
    private float returnClock, stoppedAt = float.MaxValue; // 넘기면 빛과 그림자는 그 순간에 머문다
    private Action finished;

    private readonly List<KTH_ShadowFoodPull> pulls = new List<KTH_ShadowFoodPull>();
    private readonly List<KTH_ShadowFoodVanish> vanishes = new List<KTH_ShadowFoodVanish>();
    private readonly List<KTH_ShadowBody.Bone> bones = new List<KTH_ShadowBody.Bone>();
    private readonly List<KTH_ShadowGiant.Shot> shots = new List<KTH_ShadowGiant.Shot>();
    private readonly Vector4[] boneEnds = new Vector4[48], boneSizes = new Vector4[48];
    private MaterialPropertyBlock[] shapeBlocks;
    private Vector2[] looks;

    private Material shapesMaterial, overlayMaterial, wallMaterial, doorMaterial, dustMaterial;
    private RenderTexture giantTexture;
    private Mesh screenMesh, wallMesh, doorMesh;
    private Transform door;
    // Jun 씬에서만 연출용 모델을 사용한다. 모델은 겉모습만 맡고, 내부는 게임의 선반과 음식이 그대로 보인다.
    private GameObject fridge;
    private Renderer surround;
    private Quaternion closedDoor;
    private CommandBuffer commands;
    private Texture2D dustTexture;
    private ParticleSystem dust;

    private readonly List<Behaviour> pausedBehaviours = new List<Behaviour>();
    private readonly List<(VisualElement root, Vector3 translate, float opacity)> hiddenRoots = new List<(VisualElement, Vector3, float)>();
    private readonly List<(float time, AudioClip clip, float volume)> sounds = new List<(float, AudioClip, float)>();
    private int nextSound, nextDust;

    /// <summary>컷신을 재생한다.</summary>
    /// <param name="foods">사람이 가져가는 음식. 몇 개만 집어 가는 모습을 보여 주고 나머지는 그늘 속에서 사라진다.</param>
    /// <param name="falls">쓰러지는 사람 수. 0이면 걸어 나가고 끝난다.</param>
    /// <param name="keepFoods">미리보기처럼 음식을 다시 보이게 할지. false면 뽑힌 음식은 보이지 않는 채로 남는다.</param>
    public static KTH_ShadowCutscene Play(IReadOnlyList<KTH_Food> foods, int falls, bool keepFoods, Action finished = null)
    {
        KTH_ShadowCutsceneSettings settings = KTH_ShadowCutsceneSettings.Load();
        if (settings == null || Camera.main == null || foods.Count == 0 || IsPlaying)
        {
            finished?.Invoke();
            return null;
        }
        var cutscene = new GameObject(nameof(KTH_ShadowCutscene)).AddComponent<KTH_ShadowCutscene>();
        cutscene.settings = settings;
        cutscene.keepFoods = keepFoods;
        cutscene.finished = finished;
        cutscene.Begin(foods, falls);
        return cutscene;
    }

    /// <summary>집어 가는 모습을 보여 줄 음식을 고른다. 종류가 겹치지 않게, 많이 썩은 것부터 고른다.</summary>
    public static List<KTH_Food> PickPulled(IEnumerable<KTH_Food> foods, int max) =>
        foods.OrderByDescending(food => food.InfectionRatio)
            .GroupBy(food => food.FoodId)
            .SelectMany(kind => kind.Select((food, order) => (food, order)))
            .OrderBy(pick => pick.order)
            .Take(max)
            .Select(pick => pick.food)
            .ToList();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => IsPlaying = false;

    private void Begin(IReadOnlyList<KTH_Food> taken, int falls)
    {
        List<KTH_Food> foods = PickPulled(taken, settings.maxPulls);
        IsPlaying = true;
        view = Camera.main;
        aspect = view.aspect;
        Line = new KTH_ShadowTimeline(foods.Count, falls);
        PauseGame();
        var shelves = FindFirstObjectByType<JunShelfSystem>();
        if (shelves != null && shelves.CutsceneFridge != null)
        {
            fridge = Instantiate(shelves.CutsceneFridge, transform);
            float scale = DoorWidth / 1.273f * FridgeFit;
            fridge.transform.localScale = Vector3.one * scale;
            fridge.transform.position = new Vector3(0f, FridgeCenterY - 1.1425f * scale, DoorZ + .549f * scale);
            foreach (Transform part in fridge.GetComponentsInChildren<Transform>(true))
                if (part.name == "Door") door = part;
            closedDoor = door.rotation;
            fridge.SetActive(false);
            GameObject frame = GameObject.Find(SurroundName);
            if (frame != null) surround = frame.GetComponent<Renderer>();
        }
        FrameFridge(foods);

        // 고개가 이리저리 흔들리지 않게 한쪽에서 반대쪽으로 훑으며 뽑는다.
        var sorted = new List<KTH_Food>(foods);
        sorted.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
        int layer = SortingLayer.layers[SortingLayer.layers.Length - 1].id;
        looks = new Vector2[sorted.Count];
        for (int i = 0; i < sorted.Count; i++)
        {
            Vector3 at = sorted[i].transform.position;
            looks[i] = new Vector2(Mathf.Clamp(at.x / 22f, -1f, 1f), Mathf.Clamp((at.y - cameraFar.y) / (frameHeight * 0.5f), -1f, 1f));
            pulls.Add(new KTH_ShadowFoodPull(sorted[i], Line.PullStart(i), OverlayOrder + 10 + i, layer));
        }

        // 나머지는 같은 방향으로 훑으며, 사람이 음식을 집는 동안 하나씩 사라진다.
        List<KTH_Food> rest = taken.Except(foods).OrderBy(food => food.transform.position.x).ToList();
        float firstVanish = Line.PullStart(0), lastVanish = Line.leaveStart - KTH_ShadowFoodVanish.FadeTime;
        for (int i = 0; i < rest.Count; i++)
            vanishes.Add(new KTH_ShadowFoodVanish(rest[i], Mathf.Lerp(firstVanish, lastVanish, i / Mathf.Max(1f, rest.Count - 1f))));

        CreateVisuals(layer);
        ScheduleSounds();
        Evaluate(0f);
    }

    // ---- 게임 멈추기와 되돌리기 ----

    private void PauseGame()
    {
        timeScale = Time.timeScale;
        Time.timeScale = 0f;

        Pause(view.GetComponent<FridgeCamera_HTY>());
        foreach (KTH_MyceliumShooter shooter in FindObjectsByType<KTH_MyceliumShooter>(FindObjectsSortMode.None)) Pause(shooter);
        foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (canvas.isRootCanvas && canvas.renderMode != RenderMode.WorldSpace) Pause(canvas);
        foreach (UIDocument document in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
        {
            VisualElement root = document.rootVisualElement;
            if (root == null) continue;
            // 배치는 두고 화면 밖으로 옮긴다.
            hiddenRoots.Add((root, root.resolvedStyle.translate, root.resolvedStyle.opacity));
            root.style.opacity = 0f;
            root.style.translate = new Translate(0f, Length.Percent(300f));
        }

        viewData = view.GetUniversalAdditionalCameraData();
        requiredDepth = viewData.requiresDepthTexture;
        viewData.requiresDepthTexture = true;
        cameraHome = view.transform.position;
    }

    private void Pause(Behaviour behaviour)
    {
        if (behaviour == null || !behaviour.enabled) return;
        behaviour.enabled = false;
        pausedBehaviours.Add(behaviour);
    }

    private void OnDestroy()
    {
        // 도중에 씬이 바뀌거나 꺼져도 게임이 멈춘 채로 남지 않게 여기서 되돌린다.
        if (!IsPlaying) return;
        IsPlaying = false;
        Time.timeScale = timeScale;
        foreach (KTH_ShadowFoodPull pull in pulls) pull.Restore(keepFoods);
        foreach (KTH_ShadowFoodVanish vanish in vanishes) vanish.Restore(keepFoods);
        foreach (Behaviour behaviour in pausedBehaviours)
            if (behaviour != null) behaviour.enabled = true;
        foreach ((VisualElement root, Vector3 translate, float opacity) in hiddenRoots)
        {
            root.style.translate = new Translate(translate.x, translate.y, translate.z);
            root.style.opacity = opacity;
        }
        if (surround != null) surround.forceRenderingOff = false;
        if (view != null)
        {
            view.transform.position = cameraHome;
            viewData.requiresDepthTexture = requiredDepth;
        }

        commands?.Release();
        if (giantTexture != null) giantTexture.Release();
        foreach (UnityEngine.Object made in new UnityEngine.Object[] { giantTexture, dustTexture, shapesMaterial, overlayMaterial, wallMaterial, dustMaterial, screenMesh, wallMesh, doorMaterial, doorMesh })
            if (made != null) Destroy(made);
        finished?.Invoke();
    }

    // ---- 준비 ----

    // 냉장고가 거의 다 보이되, 뽑힐 음식이 모여 있으면 그만큼 다가간다.
    private void FrameFridge(IReadOnlyList<KTH_Food> foods)
    {
        float min = float.MaxValue, max = float.MinValue;
        foreach (KTH_Food food in foods)
        {
            min = Mathf.Min(min, food.transform.position.y);
            max = Mathf.Max(max, food.transform.position.y);
        }
        frameHeight = Mathf.Clamp(max - min + 34f, 78f, FullFridgeHeight);
        float room = (FullFridgeHeight + 6f - frameHeight) * 0.5f;
        float centerY = Mathf.Clamp((min + max) * 0.5f, -room, room);
        if (fridge != null)
        {
            centerY = FridgeCenterY;
            frameHeight = Mathf.Max(128f, 130f / aspect) * FridgeFit;
        }
        float distance = frameHeight * 0.5f / Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);
        cameraFar = new Vector3(0f, centerY, -distance);
    }

    private void CreateVisuals(int layer)
    {
        shapesMaterial = new Material(settings.shapesShader);
        overlayMaterial = new Material(settings.overlayShader);
        wallMaterial = new Material(settings.wallShader);
        commands = new CommandBuffer { name = "KTH Shadow Cutscene" };
        giantTexture = CreateTexture(720);

        var area = new Vector4(aspect * AreaScale, AreaScale, 0f, 0f);
        shapesMaterial.SetVector("_ShadowArea", area);
        overlayMaterial.SetVector("_ShadowArea", area);
        overlayMaterial.SetTexture("_BigShadow", giantTexture);
        overlayMaterial.SetVector("_LightSlope", new Vector4(-1.05f, 0.80f, 0f, 0f));
        overlayMaterial.SetVector("_FrameRect", new Vector4(cameraFar.x, cameraFar.y, frameHeight, WallZ));

        // 화면 전체를 덮는 삼각형. 셰이더가 자리를 정하므로 크기는 잘려 나가지 않을 만큼만 크게 잡는다.
        screenMesh = new Mesh { name = "KTH_ShadowScreen", vertices = new Vector3[3], triangles = new[] { 0, 1, 2 }, bounds = new Bounds(Vector3.zero, Vector3.one * 5000f) };
        MeshRenderer overlay = CreateRenderer("Overlay", screenMesh, overlayMaterial);
        overlay.sortingLayerID = layer;
        overlay.sortingOrder = OverlayOrder;

        const float Size = 400f;
        wallMesh = new Mesh
        {
            name = "KTH_ShadowWall",
            vertices = new[] { new Vector3(-Size, -Size), new Vector3(Size, -Size), new Vector3(-Size, Size), new Vector3(Size, Size) },
            triangles = new[] { 0, 2, 1, 1, 2, 3 },
        };
        wallMesh.RecalculateBounds();
        // 주방은 연출용 냉장고와 함께 나타나고 사라진다. 기존 타일 벽은 주방 뒤로 보낸다.
        float wallDepth = fridge != null ? 46f : WallZ;
        if (fridge != null && settings.galleyBackground != null)
        {
            var kitchen = Instantiate(settings.galleyBackground, fridge.transform, false);
            wallDepth = fridge.transform.TransformPoint(Vector3.forward).z;
            // 타이틀에서 구운 어두운 정점색만 보정한다. 컷신의 빛과 그림자는 그대로 쓴다.
            var paint = new MaterialPropertyBlock();
            paint.SetVector("_BaseColor", new Vector4(15f, 15f, 15f, 1f));
            foreach (var surface in kitchen.GetComponentsInChildren<MeshRenderer>())
                surface.SetPropertyBlock(paint);
        }
        CreateRenderer("Wall", wallMesh, wallMaterial).transform.position = new Vector3(0f, 0f, wallDepth);
        wallMaterial.SetColor("_WallColor", settings.wallColor);
        wallMaterial.SetColor("_GroutColor", settings.groutColor);
        wallMaterial.SetVector("_FridgeBox", fridge != null
            ? new Vector4(0f, FridgeCenterY, 27f * FridgeFit, 48.46f * FridgeFit)
            : new Vector4(0f, 0f, 27f, 56f));
        wallMaterial.SetVector("_FridgeCast", new Vector4(4.5f, -3.5f, 3f, 0f));
        wallMaterial.SetFloat("_TileSize", 13f);

        if (fridge == null) CreateDoor();
        shapeBlocks = new MaterialPropertyBlock[KTH_ShadowOthers.Max + 1];
        for (int i = 0; i < shapeBlocks.Length; i++) shapeBlocks[i] = new MaterialPropertyBlock();
        CreateDust(layer);
    }

    // 왼쪽에 경첩이 있는 문과 손잡이. 문의 원점이 경첩이다.
    private void CreateDoor()
    {
        doorMaterial = new Material(settings.doorShader);
        doorMaterial.SetColor("_DoorColor", settings.doorColor);
        doorMaterial.SetVector("_DoorSize", new Vector4(DoorWidth, DoorHeight, 0f, 0f));
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var triangles = new List<int>();
        AddBox(new Vector3(0f, -DoorHeight * 0.5f, -3f), new Vector3(DoorWidth, DoorHeight * 0.5f, 0f));
        AddBox(new Vector3(DoorWidth - 5.5f, -16f, -6.2f), new Vector3(DoorWidth - 3.6f, 16f, -4.8f));
        AddBox(new Vector3(DoorWidth - 5.3f, 13f, -4.8f), new Vector3(DoorWidth - 3.8f, 15f, -3f));
        AddBox(new Vector3(DoorWidth - 5.3f, -15f, -4.8f), new Vector3(DoorWidth - 3.8f, -13f, -3f));
        doorMesh = new Mesh { name = "KTH_ShadowDoor" };
        doorMesh.SetVertices(vertices);
        doorMesh.SetNormals(normals);
        doorMesh.SetTriangles(triangles, 0);
        doorMesh.RecalculateBounds();
        door = CreateRenderer("Door", doorMesh, doorMaterial).transform;
        door.position = new Vector3(-DoorWidth * 0.5f, 0f, DoorZ);
        door.gameObject.SetActive(false);

        void AddBox(Vector3 min, Vector3 max)
        {
            Vector3 center = (min + max) * 0.5f, half = (max - min) * 0.5f;
            for (int face = 0; face < 6; face++)
            {
                Vector3 normal = Vector3.zero, u = Vector3.zero, v = Vector3.zero;
                int axis = face / 2;
                normal[axis] = face % 2 == 0 ? 1f : -1f;
                u[(axis + 1) % 3] = half[(axis + 1) % 3];
                v[(axis + 2) % 3] = half[(axis + 2) % 3];
                Vector3 middle = center + Vector3.Scale(normal, half);
                int first = vertices.Count;
                vertices.AddRange(new[] { middle - u - v, middle + u - v, middle - u + v, middle + u + v });
                for (int i = 0; i < 4; i++) normals.Add(normal);
                triangles.AddRange(new[] { first, first + 1, first + 2, first + 2, first + 1, first + 3 });
            }
        }
    }

    // 패킹이 떨어지며 살짝 벌어졌다가 활짝 열린다. 벌어진 틈으로 냉장고 불빛이 새어 나온다.
    private void MoveDoor()
    {
        float shown = KTH_ShadowTimeline.DoorShown, opened = KTH_ShadowTimeline.DoorOpened;
        if (fridge != null)
        {
            bool visible = Clock >= shown && (!returning || returnClock < KTH_ShadowTimeline.ReturnTime * .25f);
            fridge.SetActive(visible);
            if (surround != null) surround.forceRenderingOff = visible;
        }
        else door.gameObject.SetActive(Clock >= shown);
        float swing = Mathf.InverseLerp(shown + 0.16f, opened, Clock);
        swing = swing * swing * (3f - 2f * swing);
        float angle = 5f * KTH_ShadowEase.Out(Clock, shown + 0.04f, shown + 0.16f) + 99f * Mathf.Lerp(swing, 1f - (1f - swing) * (1f - swing), 0.6f);
        var swingRotation = Quaternion.Euler(0f, angle, 0f);
        door.rotation = fridge != null ? swingRotation * closedDoor : swingRotation;

        Vector3 edge = door.position + swingRotation * (Vector3.right * (fridge != null ? DoorWidth * FridgeFit : DoorWidth)), eye = view.transform.position;
        float across = eye.x + (edge.x - eye.x) * (-eye.z / Mathf.Max(1f, edge.z - eye.z));
        float room = Mathf.Lerp(0.20f, 1f, KTH_ShadowEase.Smooth(Clock, shown + 0.30f, opened));
        overlayMaterial.SetVector("_Door", new Vector4((across - cameraFar.x) / frameHeight, 1f - KTH_ShadowEase.Smooth(angle, 18f, 74f), room, DoorZ + 0.05f));
        float glow = KTH_ShadowEase.Smooth(Clock, shown + 0.02f, shown + 0.12f);
        overlayMaterial.SetVector("_Inside", fridge != null
            ? new Vector4(OpeningWidth * 0.5f, OpeningHeight * 0.5f, glow, OpeningCenterY)
            : new Vector4(DoorWidth * 0.5f, DoorHeight * 0.5f, glow, 0f));
    }

    private RenderTexture CreateTexture(int height)
    {
        var texture = new RenderTexture(Mathf.RoundToInt(height * aspect), height, 0, RenderTextureFormat.R8, RenderTextureReadWrite.Linear)
        {
            name = "KTH_ShadowTexture", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
        };
        texture.Create();
        return texture;
    }

    private MeshRenderer CreateRenderer(string objectName, Mesh mesh, Material material)
    {
        var part = new GameObject(objectName);
        part.transform.SetParent(transform, false);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        var made = part.AddComponent<MeshRenderer>();
        made.sharedMaterial = material;
        made.shadowCastingMode = ShadowCastingMode.Off;
        made.receiveShadows = false;
        made.lightProbeUsage = LightProbeUsage.Off;
        return made;
    }

    // 가장자리가 부드러운 작은 점.
    private static Texture2D CreateDot()
    {
        const int Side = 32;
        var pixels = new Color32[Side * Side];
        for (int i = 0; i < pixels.Length; i++)
        {
            var at = new Vector2(i % Side + 0.5f, i / Side + 0.5f) / Side * 2f - Vector2.one;
            pixels[i] = new Color32(255, 255, 255, (byte)(255f * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.35f, 1f, at.magnitude))));
        }
        var texture = new Texture2D(Side, Side, TextureFormat.RGBA32, false) { name = "KTH_ShadowDust", wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    private void CreateDust(int layer)
    {
        dustMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = dustTexture = CreateDot() };
        var part = new GameObject("Dust");
        part.transform.SetParent(transform, false);
        dust = part.AddComponent<ParticleSystem>();
        dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = dust.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = 0f;
        main.maxParticles = 400;
        ParticleSystem.EmissionModule emission = dust.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = dust.shape;
        shape.enabled = false;
        ParticleSystem.LimitVelocityOverLifetimeModule drag = dust.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.dampen = 0f;
        drag.drag = 4.5f;
        ParticleSystem.SizeOverLifetimeModule size = dust.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
        var dustRenderer = part.GetComponent<ParticleSystemRenderer>();
        dustRenderer.sharedMaterial = dustMaterial;
        dustRenderer.sortingLayerID = layer;
        dustRenderer.sortingOrder = OverlayOrder + 5;
    }

    // ---- 재생 ----

    private void LateUpdate()
    {
        float step = FixedStep > 0f ? FixedStep : Mathf.Min(Time.unscaledDeltaTime, MaxStep);
        Clock += step;
        if (!returning && (Clock >= Line.returnStart || SkipPressed()))
        {
            returning = true;
            stoppedAt = Clock;
        }
        else if (returning) returnClock += step;

        if (returnClock >= KTH_ShadowTimeline.ReturnTime)
        {
            DestroyImmediate(gameObject); // 되돌린 화면이 이 프레임에 바로 그려진다
            return;
        }
        PlaySounds();
        Evaluate(step);
    }

    private bool SkipPressed()
    {
        if (!settings.canSkip || Clock < 0.5f) return false;
        Keyboard keyboard = Keyboard.current;
        // 클릭은 균사를 쏘는 조작이라, 누르던 손에 컷신이 넘어가지 않게 뺀다.
        return keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame);
    }

    private void Evaluate(float step)
    {
        float back = KTH_ShadowEase.Smooth(returnClock, 0f, KTH_ShadowTimeline.ReturnTime);
        float away = Mathf.Min(1f - Mathf.Pow(1f - Mathf.InverseLerp(0f, KTH_ShadowTimeline.ZoomTime, Clock), 3f), 1f - back);
        MoveCamera(away);

        // 도중에 넘기면 그 순간의 그림자와 빛에 머문 채로 돌아간다.
        float acted = stoppedAt < Line.returnStart ? Mathf.Min(Clock, stoppedAt) : Clock;
        MoveDoor();
        shots.Clear();
        shots.Add(KTH_ShadowGiant.Evaluate(acted, Line, looks));
        if (Line.falls > 1)
            for (int i = 0; i < Line.falls - 1; i++) shots.Add(KTH_ShadowOthers.Evaluate(acted, Line, i));
        DrawShadows();

        float amount = KTH_ShadowEase.Smooth(Clock, 0f, 0.18f) * (1f - KTH_ShadowEase.Smooth(back, 0.25f, 1f));
        overlayMaterial.SetFloat("_Amount", amount);
        overlayMaterial.SetFloat("_BigStrength", 1f);
        // 사람이 무너지는 오른쪽 끝까지 빛이 닿게 한다.
        float wide = Line.dies ? KTH_ShadowEase.Smooth(acted, Line.leaveStart + 0.05f, Line.leaveStart + 0.70f) : 0f;
        overlayMaterial.SetVector("_Beam", new Vector4(0.72f + 0.10f * wide, 0.13f * wide, 0.17f, settings.edgeLight));
        overlayMaterial.SetFloat("_Light", Line.Light(acted));
        overlayMaterial.SetFloat("_Wash", 0.42f);
        overlayMaterial.SetFloat("_InsideWash", fridge != null ? 0.14f : 0.42f); // 모델 안의 음식은 빛에 묻히지 않고 또렷하게 보인다
        overlayMaterial.SetColor("_WashColor", settings.lightColor.linear);
        overlayMaterial.SetColor("_InkColor", settings.inkColor.linear);

        var chest = new Vector2(cameraFar.x, cameraFar.y - frameHeight * 0.12f);
        float shadow = Mathf.Lerp(1f, 0.24f, KTH_ShadowEase.Smooth(Clock, KTH_ShadowTimeline.DoorTime + 1.05f, KTH_ShadowTimeline.DoorTime + 1.35f));
        foreach (KTH_ShadowFoodPull pull in pulls) pull.Evaluate(returning ? Clock + 1000f : Clock, chest, shadow);
        foreach (KTH_ShadowFoodVanish vanish in vanishes) vanish.Evaluate(returning ? Clock + 1000f : Clock);
        EmitDust(step);
    }

    // 거리의 비율로 물러나야 시작이 튀지 않고 고르게 멀어진다.
    private void MoveCamera(float away)
    {
        float near = Mathf.Max(0.1f, -cameraHome.z);
        float push = 1f - 0.05f * KTH_ShadowEase.Smooth(Clock, KTH_ShadowTimeline.EnterEnd, Line.returnStart);
        float far = -cameraFar.z * push;
        float distance = near * Mathf.Pow(far / near, away);
        float along = Mathf.Approximately(far, near) ? away : Mathf.InverseLerp(near, far, distance);
        Vector3 position = Vector3.Lerp(cameraHome, cameraFar, along);
        position.z = -distance;
        view.transform.position = position;
    }

    // 사람마다 한 번씩 그리고, 겹친 곳은 더 짙은 쪽을 남긴다.
    private void DrawShadows()
    {
        const float HeadTop = 1.74f; // 이 높이가 화면 위쪽에 오게 한다
        const float Floor = 0.445f - HeadTop * KTH_ShadowGiant.Scale;
        commands.Clear();
        commands.SetRenderTarget(giantTexture);
        commands.ClearRenderTarget(false, true, Color.clear);
        for (int k = 0; k < shots.Count; k++)
        {
            KTH_ShadowGiant.Shot shot = shots[k];
            if (shot.strength <= 0f) continue;
            KTH_ShadowBody.Build(shot.pose, shot.shape, true, bones);
            float scale = shot.scale;
            Vector2 origin = shot.offset + new Vector2(0f, Floor - KTH_ShadowBody.LowestPoint(bones) * scale * shot.ground);
            int count = Mathf.Min(bones.Count, boneEnds.Length);
            bool first = true;
            for (int i = 0; i < count; i++)
            {
                KTH_ShadowBody.Bone bone = bones[i];
                boneEnds[i] = new Vector4(origin.x + bone.a.x * scale, origin.y + bone.a.y * scale, origin.x + bone.b.x * scale, origin.y + bone.b.y * scale);
                boneSizes[i] = new Vector4(bone.ra * scale, bone.rb * scale, !bone.head ? 0f : first ? 2f : 1f, 0f);
                if (bone.head) first = false;
            }
            MaterialPropertyBlock block = shapeBlocks[k];
            block.SetVectorArray("_BoneEnds", boneEnds);
            block.SetVectorArray("_BoneSizes", boneSizes);
            block.SetVector("_Figure", new Vector4(count, shot.softness, scale, shot.strength));
            commands.DrawProcedural(Matrix4x4.identity, shapesMaterial, 0, MeshTopology.Triangles, 3, 1, block);
        }
        Graphics.ExecuteCommandBuffer(commands);
    }

    // 집어 든 자리에서 포자나 부스러기가 조금 떨어진다.
    private void EmitDust(float step)
    {
        if (!returning && nextDust < pulls.Count && Clock >= pulls[nextDust].start)
        {
            KTH_ShadowFoodPull pull = pulls[nextDust++];
            for (int i = 0; i < 9; i++)
            {
                Vector2 direction = Random.insideUnitCircle;
                float bright = Random.Range(0.55f, 1f);
                Color color = pull.infected
                    ? Color.Lerp(new Color(0.46f, 0.62f, 0.40f), new Color(0.93f, 0.92f, 0.80f), Random.value)
                    : new Color(0.86f, 0.82f, 0.74f);
                dust.Emit(new ParticleSystem.EmitParams
                {
                    position = pull.Home + new Vector3(direction.x * pull.Size, (direction.y - 0.4f) * pull.Size * 0.8f, -0.5f),
                    velocity = new Vector3(direction.x * 5f, Random.Range(-9f, 3f), 0f),
                    startLifetime = Random.Range(0.25f, 0.65f),
                    startSize = Random.Range(0.35f, 0.8f),
                    startColor = new Color(color.r * bright, color.g * bright, color.b * bright, 1f),
                }, 1);
            }
        }
        dust.Simulate(step, false, false, false);
    }

    // ---- 소리 ----

    private void ScheduleSounds()
    {
        Schedule(KTH_ShadowTimeline.DoorShown, settings.doorSound, 1f);
        Schedule(KTH_ShadowTimeline.DoorTime + 0.05f, settings.shadowSound, 1f);
        Schedule(KTH_ShadowTimeline.DoorTime + 0.72f, Pick(settings.stepSounds, 0), 0.8f);
        Schedule(KTH_ShadowTimeline.DoorTime + 1.26f, Pick(settings.stepSounds, 1), 0.9f);
        for (int i = 0; i < Line.pulls; i++) Schedule(Line.PullStart(i), Pick(settings.pullSounds, i), 1f);
        Schedule(Line.leaveStart + 0.40f, Pick(settings.stepSounds, 1), 0.8f);
        Schedule(Line.leaveStart + 0.86f, Pick(settings.stepSounds, 0), 0.55f);
        if (Line.dies)
        {
            ScheduleFalls();
            Schedule(Line.lightsOut, settings.lightSound, 1f);
        }
        sounds.Sort((a, b) => a.time.CompareTo(b.time));
    }

    // 맨 먼저 쓰러지는 사람만 "엑" 하고 앓는 소리를 내고, 바닥에 닿는 쿵 소리는 사람마다 낸다.
    private void ScheduleFalls()
    {
        const float Lead = 0.04f;   // 소리가 커지는 데 걸리는 만큼 먼저 낸다
        const float CryLead = 0.75f; // 바닥에 닿기 이만큼 전, 몸이 막 무너질 때 앓는 소리를 낸다
        const float MinGap = 0.16f; // 거의 동시에 닿아도 몇 명인지 들리게 벌린다

        var lands = new List<float> { KTH_ShadowTimeline.FallTime };
        for (int i = 0; i < Line.falls - 1; i++) lands.Add(KTH_ShadowOthers.LandTime(i));
        lands.Sort();
        Schedule(Line.fallStart + lands[0] - CryLead, settings.crySound, 1f); // 같은 목소리가 겹치면 어색해서 몇 명이든 한 번만 낸다

        float volume = 1f / Mathf.Sqrt(Line.falls); // 여럿이 겹쳐도 소리가 찢어지지 않게 한다
        float time = float.NegativeInfinity;
        foreach (float land in lands)
        {
            time = Mathf.Max(land, time + MinGap);
            Schedule(Line.fallStart + time - Lead, settings.fallSound, volume);
        }
    }

    private static AudioClip Pick(AudioClip[] clips, int index) => clips == null || clips.Length == 0 ? null : clips[index % clips.Length];

    private void Schedule(float time, AudioClip clip, float volume)
    {
        if (clip != null) sounds.Add((time, clip, volume * settings.volume));
    }

    private void PlaySounds()
    {
        while (nextSound < sounds.Count && sounds[nextSound].time <= Clock)
        {
            (float _, AudioClip clip, float volume) = sounds[nextSound++];
            if (!returning) SoundManager_HTY.Instance?.PlaySfx(clip, volume);
        }
    }

    /// <summary>소리가 나는 때와 파일. 영상에 소리를 입힐 때 쓴다.</summary>
    public IEnumerable<(float time, AudioClip clip, float volume)> Sounds => sounds;
}
