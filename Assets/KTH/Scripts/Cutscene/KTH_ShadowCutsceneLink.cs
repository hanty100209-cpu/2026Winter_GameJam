using System.Collections;
using System.Collections.Generic;
using HTY.Hud;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 주문이 끝나 사람이 음식을 가져가는 순간 그림자 컷신을 튼다.
/// 팀원의 씬과 스크립트를 고치지 않도록, 주문(DishOrder_HTY)이 있는 씬이 열리면 스스로 생겨나 밖에서 지켜본다.
/// </summary>
[DefaultExecutionOrder(1000)] // 주문을 처리하는 코루틴이 돈 뒤에 결과를 읽는다
public class KTH_ShadowCutsceneLink : MonoBehaviour
{
    private const string HandName = "Hand_HTY"; // FridgeHand_HTY가 만드는 손

    private DishOrder_HTY order;
    private GameHud_HTY hud;
    private IReadOnlyCollection<string> lastMenu;
    private int lastSurvivors;
    private readonly List<KTH_Food> taken = new List<KTH_Food>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Watch()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        var order = FindFirstObjectByType<DishOrder_HTY>();
        if (order == null || FindFirstObjectByType<KTH_ShadowCutsceneLink>() != null) return;
        KTH_ShadowCutsceneSettings settings = KTH_ShadowCutsceneSettings.Load();
        if (settings == null || !settings.playInGame) return;
        var link = new GameObject(nameof(KTH_ShadowCutsceneLink)).AddComponent<KTH_ShadowCutsceneLink>();
        link.order = order;
        link.hud = FindFirstObjectByType<GameHud_HTY>();
    }

    private void LateUpdate()
    {
        if (order == null || hud == null) return;
        // 주문이 사라진 프레임에 음식과 생존자 수가 정해진다.
        if (lastMenu != null && order.Current == null) OnServed(lastSurvivors);
        lastMenu = order.Current;
        lastSurvivors = hud.Survivors;
        if (taken.Count > 0) HideHands();
    }

    private void OnServed(int before)
    {
        taken.Clear();
        // 사람이 가져가기로 한 음식만 이때 KTH_Food가 꺼져 있다.
        foreach (KTH_Food food in FindObjectsByType<KTH_Food>(FindObjectsSortMode.None))
            if (!food.enabled) taken.Add(food);
        if (taken.Count == 0) return;

        // 게임이 피해를 주는 것과 같은 기준으로, 완전히 감염된 음식 하나마다 한 사람이 쓰러진다.
        int after = hud.Survivors, rotten = 0;
        foreach (KTH_Food food in taken)
            if (food.IsFullyInfected) rotten++;
        KTH_ShadowCutscene.Play(taken, Mathf.Min(rotten, before - after), false, () =>
        {
            if (this != null && before > after) StartCoroutine(RollSurvivors(before, after));
        });
    }

    // 컷신 동안 가려져 있던 생존 인간 수가, 화면이 돌아온 뒤에 줄어드는 것이 보이게 한다.
    private IEnumerator RollSurvivors(int before, int after)
    {
        hud.Survivors = before;
        yield return null;
        hud.Survivors = after;
    }

    // 음식은 컷신에서 이미 빠져나갔으므로, 뒤이어 도는 원래 연출의 손은 보이지 않게 한다. 음식을 없애는 일은 그쪽이 그대로 한다.
    private void HideHands()
    {
        taken.RemoveAll(food => food == null);
        if (taken.Count == 0) return;
        foreach (SpriteRenderer sprite in FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
            if (sprite.name == HandName) sprite.enabled = false;
    }
}
