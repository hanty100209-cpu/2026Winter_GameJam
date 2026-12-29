using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace JCY
{
    /// <summary>포자, 음식 폭발, 쥐 감염 테스트 씬 전용. 노드를 사지 않아도 능력을 켜 주고, R을 누르면 처음부터 다시 시작한다.</summary>
    public class SporeTest_JCY : MonoBehaviour
    {
        [Tooltip("켜면 시작하자마자 포자가 나오고 닿으면 폭발한다.")]
        [SerializeField] private bool startWithSpore = true;

        [Tooltip("시작할 때 켜 줄 포자 확률.")]
        [SerializeField, Range(0f, 1f)] private float sporeChance = 1f;

        [Tooltip("켜면 시작하자마자 다 썩은 음식이 폭발한다.")]
        [SerializeField] private bool startWithFoodBurst = true;

        [Tooltip("켜면 균사에 닿은 쥐가 감염되어, 음식을 먹는 대신 감염시킨다. 끄면 쥐는 항상 음식을 먹어 치운다.")]
        [SerializeField] private bool startWithNpcInfection = true;

        private void Start()
        {
            KTH_MyceliumStats stats = FindFirstObjectByType<KTH_MyceliumNetwork>().Stats;
            if (startWithSpore)
            {
                stats.AddEffect(KTH_MyceliumStat.SporeChance, sporeChance);
                stats.AddEffect(KTH_MyceliumStat.SporeBurst, 1f);
            }
            if (startWithFoodBurst) stats.AddEffect(KTH_MyceliumStat.BloomChance, 1f);
            if (startWithNpcInfection) stats.AddEffect(KTH_MyceliumStat.NpcInfection, 1f);
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame) Restart();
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
            GUI.Label(new Rect(12f, Screen.height - 34f, 700f, 24f), "마디나 가지를 당겼다 놓기: 가지 쏘기   |   R: 처음부터");
        }
    }
}
