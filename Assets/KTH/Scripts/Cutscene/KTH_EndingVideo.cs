using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// 게임이 끝날 때 엔딩 컷신 영상을 화면 가득 튼다. 영상은 Assets/StreamingAssets/KTH_Ending.mp4이고, 파일만 바꾸면 컷신이 바뀐다.
/// 게임 시간이 멈춰 있어도 재생된다. Space나 Esc로 넘길 수 있다.
/// </summary>
public class KTH_EndingVideo : MonoBehaviour
{
    private const string FileName = "KTH_Ending.mp4";
    private const float PrepareLimit = 10f; // 이 시간 안에 영상이 준비되지 않으면 건너뛴다 (초)
    private const float SkipDelay = 0.5f;  // 앞 장면에서 누른 키로 바로 넘어가지 않게 한다
    private const float CoverTime = 1.1f;  // 엔딩 화면이 다 나타날 때까지 마지막 장면으로 가려 둔다
    private const float FadeTime = 0.5f;

    private VideoPlayer player;
    private RawImage picture;
    private CanvasGroup group;
    private bool isOver;

    /// <summary>영상을 튼다. 끝나거나 넘기면 finished를 부르고 서서히 사라진다. 영상을 틀 수 없으면 바로 부른다.</summary>
    public static void Play(Action finished)
    {
        var video = new GameObject(nameof(KTH_EndingVideo)).AddComponent<KTH_EndingVideo>();
        video.Build();
        video.StartCoroutine(video.Run(finished));
    }

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;
        gameObject.AddComponent<GraphicRaycaster>(); // 뒤쪽 버튼이 눌리지 않게 한다
        group = gameObject.AddComponent<CanvasGroup>();

        AddImage<Image>("Back").color = Color.black;
        picture = AddImage<RawImage>("Picture");
        picture.enabled = false;
        var fitter = picture.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = 16f / 9f;

        player = gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.source = VideoSource.Url;
        player.url = Path.Combine(Application.streamingAssetsPath, FileName);
        player.renderMode = VideoRenderMode.APIOnly;
        player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime; // 엔딩에서는 게임 시간이 멈춰 있다
        player.skipOnDrop = false; // 켜 두면 첫 장면에서 그림이 멈춘 채 시간만 흐를 때가 있다
        player.loopPointReached += _ => isOver = true;
        player.errorReceived += (_, message) =>
        {
            Debug.LogWarning($"엔딩 영상을 틀지 못해 건너뜁니다: {message}");
            isOver = true;
        };
    }

    private T AddImage<T>(string label) where T : Graphic
    {
        var image = new GameObject(label).AddComponent<T>();
        RectTransform rect = image.rectTransform;
        rect.SetParent(transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return image;
    }

    private IEnumerator Run(Action finished)
    {
        player.Prepare();
        for (float wait = 0f; !player.isPrepared && !isOver && wait < PrepareLimit; wait += Time.unscaledDeltaTime) yield return null;
        if (player.isPrepared)
        {
            player.Play();
            for (float wait = 0f; player.frame < 0 && !isOver && wait < PrepareLimit; wait += Time.unscaledDeltaTime) yield return null; // 첫 장면이 나오기 전에는 검게 둔다
            picture.texture = player.texture;
            picture.enabled = true;
            for (float clock = 0f; !isOver && !(clock > SkipDelay && SkipPressed()); clock += Time.unscaledDeltaTime) yield return null;
            player.Pause();
        }

        finished?.Invoke();
        yield return new WaitForSecondsRealtime(CoverTime);
        for (float time = 0f; time < FadeTime; time += Time.unscaledDeltaTime)
        {
            group.alpha = 1f - time / FadeTime;
            yield return null;
        }
        Destroy(gameObject);
    }

    private static bool SkipPressed()
    {
        Keyboard keyboard = Keyboard.current;
        return keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame);
    }
}
