using DG.Tweening;
using UnityEngine;

/// <summary>
/// 수분이 바닥나 죽는 순간의 연출. 냉장고의 균사가 마른 색으로 바래고, 캐릭터는 바르르 떨다가 쪼그라든다.
/// 새 하루를 준비할 때 원래대로 돌아온다. JunDay가 자동으로 붙인다.
/// </summary>
[DisallowMultipleComponent]
public class JunWither : MonoBehaviour
{
    private const float DryTime = 0.9f;
    private const float ShakeTime = 0.35f;
    private const float ShakeWidth = 0.07f;  // 월드 단위
    private const float ShrunkScale = 0.8f;
    private const float DryAmount = 0.85f;   // 1이면 완전히 마른 색이 된다

    private static readonly Color DryColor = new Color(0.36f, 0.29f, 0.22f);
    private static readonly Color DryVirusColor = new Color(0.5f, 0.44f, 0.4f);
    private static readonly int[] ColorIds =
    {
        Shader.PropertyToID("_StemColor"), Shader.PropertyToID("_BranchColor"), Shader.PropertyToID("_TwigColor")
    };

    private readonly Color[] freshColors = new Color[ColorIds.Length];
    private Material mold; // KTH_MyceliumCanvas가 실행 중에 만든 것이라 에셋은 바뀌지 않는다
    private SpriteRenderer virus;
    private Color virusColor;
    private Vector3 virusScale, virusPosition;
    private Tween drying;
    private bool isDry;

    /// <summary>말라 죽는 연출을 시작한다.</summary>
    public void Play()
    {
        if (isDry) return;
        isDry = true;
        mold = GetComponentInChildren<KTH_MyceliumCanvas>().GetComponent<SpriteRenderer>().sharedMaterial;
        for (int i = 0; i < ColorIds.Length; i++) freshColors[i] = mold.GetColor(ColorIds[i]);

        Sequence sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
            .Join(DOVirtual.Float(0f, 1f, DryTime, SetDry).SetEase(Ease.InOutSine));

        JunVirus character = GetComponentInChildren<JunVirus>();
        virus = character != null ? character.GetComponent<SpriteRenderer>() : null;
        if (virus != null)
        {
            Transform body = virus.transform;
            virusColor = virus.color;
            virusScale = body.localScale;
            virusPosition = body.localPosition;
            sequence.Join(body.DOShakePosition(ShakeTime, new Vector3(ShakeWidth, 0f, 0f), 30, 0f))
                .Insert(ShakeTime, body.DOScale(virusScale * ShrunkScale, DryTime - ShakeTime).SetEase(Ease.InOutBack));
        }
        drying = sequence;
    }

    /// <summary>마르기 전으로 되돌린다.</summary>
    public void Clear()
    {
        if (!isDry) return;
        isDry = false;
        drying?.Kill();
        SetDry(0f);
        if (virus == null) return;
        virus.transform.localScale = virusScale;
        virus.transform.localPosition = virusPosition;
    }

    private void SetDry(float amount)
    {
        for (int i = 0; i < ColorIds.Length; i++)
        {
            Color dry = DryColor;
            dry.a = freshColors[i].a;
            mold.SetColor(ColorIds[i], Color.Lerp(freshColors[i], dry, amount * DryAmount));
        }
        if (virus != null) virus.color = Color.Lerp(virusColor, virusColor * DryVirusColor, amount);
    }
}
