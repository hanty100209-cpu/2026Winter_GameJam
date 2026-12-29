using System.Collections;
using JCY;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HTY.Title
{
    /// <summary>
    /// 타이틀에서 냉장고로 다가가는 JCY의 연출을 게임 씬으로 끊김 없이 잇는다.
    /// 카메라가 게임의 첫 구도와 거의 같아지면 화면을 찍어 게임 씬 위에 덮고, SceneEntrance_HTY가 이어서 움직이며 걷어 낸다.
    /// </summary>
    public class TitleLink_HTY : MonoBehaviour
    {
        [SerializeField] TinyWorldCamera titleCamera;
        [SerializeField] FridgeDoor door;
        [Tooltip("이어질 게임 씬의 경로. Build Settings에도 들어 있어야 빌드에서 열린다")]
        [SerializeField] string gameScene = "Assets/HTY/00.Scenes/KTH_GameHud_HTY.unity";

        [Header("구도 맞추기")]
        [Tooltip("다가가기가 끝났을 때의 Orthographic Size. 게임의 첫 화면과 같은 구도가 된다")]
        [SerializeField, Min(0.01f)] float endSize = 3.75f;
        [Tooltip("끝 구도의 이 배율까지 다가가면 게임 씬으로 넘어간다. 1보다 커야 움직임이 멈추기 전에 이어진다")]
        [SerializeField, Range(1.001f, 1.5f)] float switchScale = 1.1f;
        [Tooltip("타이틀에서 맨 위 선반의 가운데")]
        [SerializeField] Vector2 titleShelf;
        [Tooltip("게임 씬에서 맨 위 선반의 가운데. 두 점이 화면에서 겹친다")]
        [SerializeField] Vector2 gameShelf;

        [Header("빛")]
        [Tooltip("다가가는 동안 게임 씬의 빛과 같아지게 한다")]
        [SerializeField] Light sun;
        [SerializeField] Vector3 gameSunAngles = new Vector3(28f, 352f, 0f);
        [SerializeField, Min(0f)] float gameSunIntensity = 0.5f;
        [SerializeField, Min(0.01f)] float sunTime = 1.6f;

        IEnumerator Start()
        {
            while (!titleCamera.HasBegun) yield return null;
            door.IsClickable = false; // 다가가는 동안 문이 닫히지 않게 한다.

            AsyncOperation loading = Load();
            loading.allowSceneActivation = false;
            StartCoroutine(ChangeSun());

            var view = titleCamera.GetComponent<Camera>();
            const float Loaded = 0.9f; // 활성화를 막아 두면 여기서 멈춘다.
            while (loading.progress < Loaded || view.orthographicSize > endSize * switchScale) yield return null;

            yield return new WaitForEndOfFrame();
            float height = view.orthographicSize * 2f;
            Vector2 shelfOnScreen = (titleShelf - (Vector2)view.transform.position) / height;
            SceneEntrance_HTY.Create(CaptureScreen(), view.orthographicSize / endSize, shelfOnScreen, gameShelf);
            loading.allowSceneActivation = true;
        }

        // ScreenCapture가 주는 텍스처는 UI에 그리면 뿌옇게 밝아지므로, 색 공간이 맞는 텍스처에 직접 읽는다.
        static Texture2D CaptureScreen()
        {
            var texture = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0f, 0f, Screen.width, Screen.height), 0, 0);
            texture.Apply();
            return texture;
        }

        AsyncOperation Load()
        {
#if UNITY_EDITOR
            // 에디터에서는 Build Settings에 없어도 열린다.
            return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(gameScene, new LoadSceneParameters(LoadSceneMode.Single));
#else
            return SceneManager.LoadSceneAsync(gameScene);
#endif
        }

        IEnumerator ChangeSun()
        {
            Quaternion fromRotation = sun.transform.rotation;
            float fromIntensity = sun.intensity;
            for (float time = 0f; time < sunTime; time += Time.deltaTime)
            {
                Apply(Mathf.SmoothStep(0f, 1f, time / sunTime));
                yield return null;
            }
            Apply(1f);

            void Apply(float amount)
            {
                sun.transform.rotation = Quaternion.Slerp(fromRotation, Quaternion.Euler(gameSunAngles), amount);
                sun.intensity = Mathf.Lerp(fromIntensity, gameSunIntensity, amount);
            }
        }
    }
}
