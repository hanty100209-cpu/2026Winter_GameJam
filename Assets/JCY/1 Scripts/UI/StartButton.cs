using DG.Tweening;
using UnityEngine;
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

        [Tooltip("시작 화면이 서서히 사라지는 시간(초).")]
        [SerializeField, Min(0f)] private float fadeDuration = 0.5f;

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
            if (tinyWorldCamera == null)
            {
                Debug.LogError("StartButton: TinyWorldCamera를 찾지 못했습니다. Main Camera에 붙여 주세요.", this);
                return;
            }

            tinyWorldCamera.Begin();
            HideTitle(titleUI != null ? titleUI : gameObject);
        }

        private void HideTitle(GameObject title)
        {
            if (!title.TryGetComponent(out CanvasGroup group)) group = title.AddComponent<CanvasGroup>();

            // 사라지는 동안 다시 눌리거나 화면 조작을 막지 않게 한다.
            group.interactable = false;
            group.blocksRaycasts = false;
            group.DOFade(0f, fadeDuration).SetLink(title).OnComplete(() => title.SetActive(false));
        }
    }
}
