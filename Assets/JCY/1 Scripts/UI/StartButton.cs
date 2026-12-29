using DG.Tweening;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace JCY
{
    /// <summary>
    /// 누르면 냉장고가 열리면서 카메라가 안쪽을 비추게 하는 시작 버튼. 캔버스의 Start 버튼에 붙인다.
    /// 버튼의 On Click에는 따로 연결하지 않아도 된다.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class StartButton : MonoBehaviour
    {
        [Tooltip("비워 두면 씬에서 찾는다.")]
        [SerializeField] private TinyWorldCamera tinyWorldCamera;

        [Tooltip("시작할 때 함께 숨길 시작 화면. 비워 두면 이 버튼만 숨긴다.")]
        [SerializeField] private GameObject titleUI;

        [Tooltip("값이 있으면 타이틀을 페이드아웃한 뒤 이 씬을 연다. 비워 두면 냉장고 카메라 연출을 시작한다.")]
        [SerializeField] private string mainGameSceneName;

        [Tooltip("시작 화면이 서서히 사라지는 시간(초).")]
        [SerializeField, Min(0f)] private float fadeDuration = 0.5f;

        [Tooltip("다음 씬에 들어간 뒤 검은 화면이 걷히는 시간(초).")]
        [SerializeField, Min(0.05f)] private float arrivalDimDuration = 1.1f;

        private Button button;

        private void Awake()
        {
            button = GetComponent<Button>();
            if (tinyWorldCamera == null) tinyWorldCamera = FindFirstObjectByType<TinyWorldCamera>();
        }

        private void OnEnable() => button.onClick.AddListener(StartGame);
        private void OnDisable() => button.onClick.RemoveListener(StartGame);

        private void StartGame()
        {
            if (!string.IsNullOrWhiteSpace(mainGameSceneName))
            {
                if (tinyWorldCamera == null)
                    tinyWorldCamera = FindFirstObjectByType<TinyWorldCamera>();

                if (tinyWorldCamera == null)
                {
                    Debug.LogError("StartButton: TinyWorldCamera를 찾지 못했습니다. Main Camera에 붙여 주세요.", this);
                    return;
                }

                tinyWorldCamera.Begin();
                Image cover = BeginFadeToBlack(tinyWorldCamera.IntroDuration);
                float dimDuration = arrivalDimDuration;
                string destination = mainGameSceneName;
                HideTitle(titleUI != null ? titleUI : gameObject);
                DOVirtual.DelayedCall(tinyWorldCamera.IntroDuration, () =>
                {
                    UnityAction<Scene, LoadSceneMode> handler = null;
                    handler = (scene, mode) =>
                    {
                        SceneManager.sceneLoaded -= handler;
                        FinishTransition(cover, dimDuration);
                    };
                    SceneManager.sceneLoaded += handler;
                    SceneManager.LoadScene(destination);
                }).SetLink(tinyWorldCamera.gameObject);
                return;
            }

            if (tinyWorldCamera == null)
            {
                Debug.LogError("StartButton: TinyWorldCamera를 찾지 못했습니다. Main Camera에 붙여 주세요.", this);
                return;
            }

            tinyWorldCamera.Begin();
            HideTitle(titleUI != null ? titleUI : gameObject);
        }

        private Image BeginFadeToBlack(float duration)
        {
            GameObject overlay = new GameObject("Scene Transition Fade");
            DontDestroyOnLoad(overlay);

            Canvas canvas = overlay.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = short.MaxValue;
            overlay.AddComponent<CanvasScaler>();
            overlay.AddComponent<GraphicRaycaster>();

            GameObject imageObject = new GameObject("Black Cover");
            imageObject.transform.SetParent(overlay.transform, false);
            RectTransform rect = imageObject.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Image cover = imageObject.AddComponent<Image>();
            cover.color = Color.clear;
            cover.raycastTarget = false;
            cover.DOFade(1f, duration).SetEase(Ease.InQuad).SetLink(overlay);
            return cover;
        }

        private static void FinishTransition(Image cover, float dimDuration)
        {
            if (cover == null) return;

            cover.color = Color.black;
            cover.DOFade(0f, dimDuration).SetEase(Ease.OutQuad)
                .SetLink(cover.gameObject)
                .OnComplete(() => Destroy(cover.transform.root.gameObject));
        }

        private void HideTitle(GameObject title, System.Action onComplete = null)
        {
            if (!title.TryGetComponent(out CanvasGroup group)) group = title.AddComponent<CanvasGroup>();

            // 사라지는 동안 다시 눌리거나 화면 조작을 막지 않게 한다.
            group.interactable = false;
            group.blocksRaycasts = false;
            group.DOFade(0f, fadeDuration).SetLink(title).OnComplete(() =>
            {
                title.SetActive(false);
                onComplete?.Invoke();
            });
        }
    }
}
