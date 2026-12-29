using UnityEngine;
using UnityEngine.UI;

/// <summary>가진 영양과 수분을 항상 화면에 보여 준다.</summary>
public class KTH_CurrencyView : MonoBehaviour
{
    [SerializeField] private Text nutritionLabel;
    [SerializeField] private Text moistureLabel;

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
        nutritionLabel.text = $"영양 {currency.Get(KTH_Currency.Nutrition)}";
        moistureLabel.text = $"수분 {currency.Get(KTH_Currency.Moisture)}";
    }
}
