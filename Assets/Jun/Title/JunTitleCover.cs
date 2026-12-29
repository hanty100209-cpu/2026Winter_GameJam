using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>화면을 하얀 빛으로 덮어 씬이 바뀌는 순간을 가린다. 게임 씬이 열리면 걷히고 사라진다.</summary>
public class JunTitleCover : MonoBehaviour
{
    const float FadeTime = 0.8f;

    Image image;

    public float Alpha
    {
        set => image.color = new Color(0.93f, 0.98f, 1f, value);
    }

    public static JunTitleCover Create()
    {
        var cover = new GameObject("JunTitleCover").AddComponent<JunTitleCover>();
        DontDestroyOnLoad(cover.gameObject);
        var canvas = cover.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;

        cover.image = new GameObject("Light").AddComponent<Image>();
        cover.image.raycastTarget = false;
        RectTransform rect = cover.image.rectTransform;
        rect.SetParent(cover.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        cover.Alpha = 0f;
        return cover;
    }

    // sceneLoaded 이벤트는 다른 스크립트가 오류를 내면 끊기므로, 로딩이 끝났는지 직접 확인한다.
    public void OpenAfter(AsyncOperation loading) => StartCoroutine(Open(loading));

    IEnumerator Open(AsyncOperation loading)
    {
        while (!loading.isDone) yield return null;
        // 씬을 여느라 길어진 프레임은 시간에 넣지 않는다.
        yield return null;
        yield return null;
        for (float time = 0f; time < FadeTime; time += Time.unscaledDeltaTime)
        {
            Alpha = 1f - Mathf.SmoothStep(0f, 1f, time / FadeTime);
            yield return null;
        }
        Destroy(gameObject);
    }
}
