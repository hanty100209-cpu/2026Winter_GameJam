using JCY;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 쏜 균사가 층 칸막이에 막히면 그 자리에 혼잣말을 띄운다.
/// 뿌리가 있으면 당긴 채 꾹 눌러 부수는 방법을 귀띔한다. 뿌리가 없을 때와 있을 때 한 게임에 한 번씩만 뜬다. KTH_MyceliumNetwork가 자동으로 만든다.
/// 문구와 시간은 Assets/Jun/Hud/Resources/JunHint 프리팹에서 고친다.
/// </summary>
[DefaultExecutionOrder(100)] // 카메라가 움직인 뒤에 자리를 맞춘다
public class JunHint : MonoBehaviour
{
    [SerializeField] private Text label;

    [Header("문구")]
    [Tooltip("뿌리가 아직 없을 때")]
    [SerializeField, TextArea(1, 2)] private string weakText = "아직 공격이 약하다..";
    [Tooltip("뿌리가 있을 때")]
    [SerializeField, TextArea(1, 2)] private string rootText = "당긴 채 꾹 누르면 부서질 것 같다..";

    [Header("시간 (초)")]
    [SerializeField, Min(0f)] private float showTime = 2.4f;
    [SerializeField, Min(0.01f)] private float fadeTime = 0.3f;

    [Header("자리 (1920x1080 기준)")]
    [Tooltip("닿은 곳에서 띄우는 높이")]
    [SerializeField] private float height = 64f;
    [Tooltip("화면 가장자리에서 띄우는 거리")]
    [SerializeField, Min(0f)] private float margin = 40f;

    private const string PrefabName = "JunHint";
    private const string WeakKey = "Jun.Hint.Weak"; // 이미 띄웠는지. 이어하기를 해도 다시 뜨지 않게 저장한다
    private const string RootKey = "Jun.Hint.Root";

    private KTH_MyceliumNetwork network;
    private Camera view;
    private Vector3 point;
    private float time = float.PositiveInfinity; // 뜬 뒤로 지난 시간

    public static void Create(KTH_MyceliumNetwork network)
    {
        JunHint hint = Instantiate(Resources.Load<JunHint>(PrefabName), network.transform);
        hint.network = network;
        hint.view = Camera.main;
        hint.label.enabled = false;
        network.Resisted += hint.Show;

        // 이어서 할 저장이 없으면 새 게임이므로 다시 한 번씩 띄운다.
        if (SaveData_JCY.Load(network.gameObject.scene.name) != null) return;
        PlayerPrefs.DeleteKey(WeakKey);
        PlayerPrefs.DeleteKey(RootKey);
    }

    private void OnDestroy()
    {
        if (network != null) network.Resisted -= Show;
    }

    private void Show(Vector2 position)
    {
        if (time < showTime || network.Day.IsHeld) return; // 튜토리얼 말풍선과 겹치지 않게 한다
        string key = network.HasRoot ? RootKey : WeakKey;
        if (PlayerPrefs.GetInt(key, 0) != 0) return;
        PlayerPrefs.SetInt(key, 1);
        PlayerPrefs.Save();
        label.text = network.HasRoot ? rootText : weakText;
        point = new Vector3(position.x, position.y, network.transform.position.z);
        time = 0f;
    }

    private void LateUpdate()
    {
        time += Time.deltaTime;
        label.enabled = time < showTime && network.Day.IsRunning;
        if (!label.enabled) return;

        Color color = label.color;
        color.a = Mathf.Clamp01(Mathf.Min(time, showTime - time) / fadeTime);
        label.color = color;

        // 화면 끝에 닿아도 글자가 잘리지 않게 안쪽으로 민다.
        float scale = label.canvas.scaleFactor;
        float halfWidth = (label.preferredWidth * 0.5f + margin) * scale;
        float halfHeight = (label.preferredHeight * 0.5f + margin) * scale;
        Vector2 screen = view.WorldToScreenPoint(point);
        screen.y += height * scale;
        screen.x = Mathf.Clamp(screen.x, halfWidth, Mathf.Max(halfWidth, Screen.width - halfWidth));
        screen.y = Mathf.Clamp(screen.y, halfHeight, Mathf.Max(halfHeight, Screen.height - halfHeight));
        label.rectTransform.position = screen;
    }
}
