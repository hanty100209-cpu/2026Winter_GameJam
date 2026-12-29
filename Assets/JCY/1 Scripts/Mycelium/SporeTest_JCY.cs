using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace JCY
{
    /// <summary>포자, 음식 폭발, 쥐 감염 테스트 씬 전용. 노드를 사지 않아도 능력을 켜 주고, R을 누르면 처음부터 다시 시작한다.</summary>
    public class SporeTest_JCY : MonoBehaviour
    {
        [Tooltip("켜면 시작하자마자 포자가 나온다. 노드를 진화시켜야 나오는지 보려면 끈다.")]
        [SerializeField] private bool startWithSpore = true;

        [Tooltip("시작할 때 켜 줄 포자 확률. 1이면 자리가 있는 한 마디마다 나온다.")]
        [SerializeField, Range(0f, 1f)] private float sporeChance = 1f;

        [Tooltip("켜면 시작하자마자 음식 폭발이 켜진다. 노드를 진화시켜야 터지는지 보려면 끈다.")]
        [SerializeField] private bool startWithFoodBurst = true;

        [Tooltip("음식이 터질 때 나오는 가지 수.")]
        [SerializeField, Min(1)] private int foodBranchCount = 9;

        [Tooltip("켜면 균사에 닿은 쥐가 감염되어, 음식을 먹는 대신 감염시킨다. 끄면 쥐는 항상 음식을 먹어 치운다.")]
        [SerializeField] private bool startWithNpcInfection = true;

        private MyceliumGrowth_JCY growth;
        private KTH_MyceliumNetwork network;

        private void Start()
        {
            network = FindFirstObjectByType<KTH_MyceliumNetwork>();
            if (startWithSpore)
            {
                growth = network.gameObject.AddComponent<MyceliumGrowth_JCY>();
                growth.AddSporeChance(sporeChance);
            }
            if (startWithFoodBurst) network.gameObject.AddComponent<FoodBurst_JCY>().AddBranches(foodBranchCount);
            if (startWithNpcInfection) network.Stats.AddEffect(new KTH_MyceliumUpgrade.Effect { stat = KTH_MyceliumStat.NpcInfection, add = 1f });
        }

        private void Update()
        {
            // 포자 노드를 진화시키면 그때 붙으므로 계속 찾는다.
            if (growth == null) network.TryGetComponent(out growth);

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
            {
                Restart();
            }
        }

        private static void Restart()
        {
            string path = SceneManager.GetActiveScene().path;
#if UNITY_EDITOR
            // Build Settings에 넣지 않은 씬도 다시 불러올 수 있다.
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(path);
#endif
        }

        private void OnGUI()
        {
            string state = growth == null ? "꺼짐 (포자 노드를 진화시키세요)" : $"켜짐, 떠 있는 포자 {growth.SporeCount}개";
            string foodState = network.TryGetComponent(out FoodBurst_JCY _) ? "켜짐" : "꺼짐 (음식 폭발 노드를 진화시키세요)";
            string ratState = network.Stats.Get(KTH_MyceliumStat.NpcInfection, 0f) > 0f ? "켜짐" : "꺼짐";
            GUI.Label(new Rect(12f, Screen.height - 58f, 700f, 24f), $"포자: {state}   |   음식 폭발: {foodState}   |   쥐 감염: {ratState}");
            GUI.Label(new Rect(12f, Screen.height - 34f, 700f, 24f), "마디나 가지를 당겼다 놓기: 가지 쏘기   |   R: 처음부터");
        }
    }
}
