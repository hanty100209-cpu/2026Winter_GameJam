using System.Collections;
using HTY.Hud;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.UIElements;

namespace HTY.Title
{
    /// <summary>
    /// 타이틀에서 넘어온 게임 씬의 첫 장면. 타이틀의 마지막 화면을 덮어 두고 같은 속도로 다가가며 걷어 낸다.
    /// 끝나면 HUD가 나타나고 첫 주문이 들어온다. TitleLink_HTY가 만들며, 게임 씬을 바로 플레이하면 쓰이지 않는다.
    /// </summary>
    public class SceneEntrance_HTY : MonoBehaviour
    {
        const float FadeTime = 0.7f;
        const float MoveTime = 1.5f;
        const float HudTime = 0.4f;
        const int SortingOrder = 1000; // HUD보다 위

        RawImage picture;
        Texture2D texture;
        float startScale;      // 타이틀의 마지막 화면이 게임의 첫 구도보다 몇 배 넓은지
        Vector2 shelfOnScreen; // 그 화면에서 맨 위 선반의 위치 (화면 가운데가 0, 화면 높이가 1)
        Vector2 shelf;         // 게임 씬에서 맨 위 선반의 위치

        public static void Create(Texture2D texture, float startScale, Vector2 shelfOnScreen, Vector2 shelf)
        {
            var entrance = new GameObject("SceneEntrance_HTY").AddComponent<SceneEntrance_HTY>();
            DontDestroyOnLoad(entrance.gameObject);
            entrance.texture = texture;
            entrance.startScale = startScale;
            entrance.shelfOnScreen = shelfOnScreen;
            entrance.shelf = shelf;
            entrance.CreatePicture();
            SceneManager.sceneLoaded += entrance.OnSceneLoaded;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Destroy(texture);
        }

        void CreatePicture()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            gameObject.AddComponent<GraphicRaycaster>(); // 끝날 때까지 뒤쪽이 눌리지 않게 막는다.

            picture = new GameObject("Picture").AddComponent<RawImage>();
            picture.transform.SetParent(transform, false);
            picture.texture = texture;
            picture.rectTransform.anchorMin = Vector2.zero;
            picture.rectTransform.anchorMax = Vector2.one;
            picture.rectTransform.sizeDelta = Vector2.zero;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            StartCoroutine(Enter());
        }

        // 씬의 Start보다 먼저 시작하므로, 주문을 꺼 두면 켤 때까지 메뉴판이 뜨지 않는다.
        IEnumerator Enter()
        {
            var order = FindFirstObjectByType<DishOrder_HTY>();
            order.enabled = false;
            VisualElement hud = FindFirstObjectByType<GameHud_HTY>().GetComponent<UIDocument>().rootVisualElement;
            hud.style.opacity = 0f;

            Transform view = Camera.main.transform;
            Vector3 home = view.position;
            Vector2 homeShelf = (shelf - (Vector2)home) / GetHeight(home); // 게임의 첫 구도에서 선반의 위치
            Move(0f);
            yield return null; // 씬을 여느라 길어진 프레임은 시간에 넣지 않는다.
            yield return null;

            for (float time = 0f; time < MoveTime; time += Time.deltaTime)
            {
                float left = 1f - time / MoveTime;
                Move(1f - left * left * left);
                picture.color = new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0f, 1f, time / FadeTime));
                hud.style.opacity = Mathf.Clamp01((time - MoveTime + HudTime) / HudTime);
                yield return null;
            }
            view.position = home;
            hud.style.opacity = 1f;
            order.enabled = true;
            Destroy(gameObject);

            void Move(float amount)
            {
                float scale = Mathf.Lerp(startScale, 1f, amount);
                Vector2 shelfNow = Vector2.Lerp(shelfOnScreen, homeShelf, amount);

                // 음식이 있는 z = 0 평면이 scale배 넓게 보이는 거리로 물러난다.
                Vector3 position = home;
                position.z = home.z * scale;
                Vector2 center = shelf - shelfNow * GetHeight(position);
                view.position = new Vector3(center.x, center.y, position.z);

                // 덮은 그림도 같은 만큼 커지면서 선반이 겹치게 따라간다.
                float pictureScale = startScale / scale;
                picture.rectTransform.localScale = Vector3.one * pictureScale;
                picture.rectTransform.anchoredPosition = (shelfNow - shelfOnScreen * pictureScale) * Screen.height;
            }
        }

        static float GetHeight(Vector3 position) =>
            -position.z * 2f * Mathf.Tan(Camera.main.fieldOfView * 0.5f * Mathf.Deg2Rad);
    }
}
