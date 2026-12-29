using UnityEngine;

/// <summary>
/// 제목을 자석 글자로 만들어 문에 붙인다. 인스펙터에서 제목을 바꾸고 [글자 다시 만들기]를 누르면 된다.
/// 띄어쓰기한 곳에서 줄이 바뀐다.
/// </summary>
public class JunTitleLetters : MonoBehaviour
{
    public string title = "게임 제목";
    public Font font;
    [Tooltip("글자마다 차례로 돌아가며 쓰는 색")]
    public Material[] colors;
    public Material backing;
    [Tooltip("글자를 붙일 범위 (문 앞면 좌표)")]
    public Rect area = Rect.MinMaxRect(0.08f, 0f, 1f, 0.78f);
    [Min(0.05f)] public float maxLetterSize = 0.38f;
}
