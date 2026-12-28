using UnityEngine;
using UnityEngine.UI;

/// <summary>가진 영양과 수분을 항상 화면에 보여 준다.</summary>
[RequireComponent(typeof(Text))]
public class KTH_CurrencyView : MonoBehaviour
{
    private Text label;

    private void Awake()
    {
        label = GetComponent<Text>();
    }

    private void OnEnable()
    {
        KTH_CurrencyManager currency = KTH_CurrencyManager.Instance;
        if (currency == null)
        {
            Debug.LogError("씬에 KTH_CurrencyManager가 없습니다. 메뉴 KTH > 매니저와 설정 연결하기를 실행하세요.", this);
            return;
        }
        currency.Changed += OnChanged; // 시작 값도 매니저의 Start가 알려 준다.
        Refresh(currency);
    }

    private void OnDisable()
    {
        if (KTH_CurrencyManager.Instance != null) KTH_CurrencyManager.Instance.Changed -= OnChanged;
    }

    private void OnChanged(KTH_Currency currency, int value) => Refresh(KTH_CurrencyManager.Instance);

    private void Refresh(KTH_CurrencyManager currency)
    {
        label.text = $"영양 {currency.Get(KTH_Currency.Nutrition)}    수분 {currency.Get(KTH_Currency.Moisture)}";
    }
}
