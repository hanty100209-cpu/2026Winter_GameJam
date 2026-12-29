using UnityEngine;
using UnityEngine.SceneManagement;

namespace JCY
{
    /// <summary>
    /// 타격감 연출을 균사가 있는 씬에 자동으로 붙인다. 씬에 없어도 된다.
    /// 수치를 바꾸고 싶을 때만 균사 오브젝트에 해당 컴포넌트를 미리 붙인다.
    /// </summary>
    public static class GameFeel_JCY
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AttachToEveryScene()
        {
            SceneManager.sceneLoaded -= Attach;
            SceneManager.sceneLoaded += Attach;
        }

        // 연쇄가 두 번 세어지지 않도록 균사 하나에만 붙인다.
        private static void Attach(Scene scene, LoadSceneMode mode)
        {
            var network = Object.FindFirstObjectByType<KTH_MyceliumNetwork>();
            if (network == null) return;
            Ensure<BurstEffect_JCY>(network);
            Ensure<ScreenShake_JCY>(network);
            Ensure<RotChain_JCY>(network);
            Ensure<ChainMark_JCY>(network);
            Ensure<FoodPop_JCY>(network);
            Ensure<ShootFeel_JCY>(network);
        }

        private static void Ensure<T>(Component target) where T : Component
        {
            if (!target.TryGetComponent(out T _)) target.gameObject.AddComponent<T>();
        }
    }
}
