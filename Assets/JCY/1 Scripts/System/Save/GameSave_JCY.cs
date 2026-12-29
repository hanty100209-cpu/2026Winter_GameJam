using System.Collections;
using System.Collections.Generic;
using HTY.Hud;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JCY
{
    /// <summary>
    /// 노드, 영양과 수분, 생존 인간 수, 일차와 주문 수를 자동으로 저장하고, 게임을 다시 켜면 이어서 시작한다.
    /// 재화와 노드 창이 있는 씬이면 저절로 생기므로 씬에 놓을 필요가 없다.
    /// 자란 균사와 썩던 음식은 저장하지 않는다. 진행 중이던 주문은 새 주문으로 다시 받는다.
    /// 음식 레시피 북의 기록과 소리 설정은 각자 따로 저장된다.
    /// </summary>
    public class GameSave_JCY : MonoBehaviour
    {
        private const float SaveInterval = 1f;

        private KTH_CurrencyManager currency;
        private KTH_AugmentPanel panel;
        private GameHud_HTY hud;
        private DishOrder_HTY order;
        private string sceneName;
        private int startNutrition, startMoisture;
        private SaveData_JCY loaded;
        private bool isDayOver;
        private bool isReady;      // 불러오기를 마치기 전에 처음 상태로 덮어쓰지 않게 한다
        private string lastJson;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        // 씬에 있는 것들의 Awake와 Start 사이에 불린다.
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            KTH_CurrencyManager currency = KTH_CurrencyManager.Instance;
            var panel = FindFirstObjectByType<KTH_AugmentPanel>(FindObjectsInactive.Include);
            var hud = FindFirstObjectByType<GameHud_HTY>();
            if (currency == null || panel == null || hud == null || FindFirstObjectByType<GameSave_JCY>() != null) return;

            var save = new GameObject(nameof(GameSave_JCY)).AddComponent<GameSave_JCY>();
            SceneManager.MoveGameObjectToScene(save.gameObject, scene);
            save.currency = currency;
            save.panel = panel;
            save.hud = hud;
            save.order = FindFirstObjectByType<DishOrder_HTY>();
            save.sceneName = scene.name;
            save.LoadBeforeStart();
        }

        // 첫 주문은 Start에서 시작하므로 일차와 주문 수는 그 전에 되돌려야 한다.
        private void LoadBeforeStart()
        {
            startNutrition = currency.Get(KTH_Currency.Nutrition);
            startMoisture = currency.Get(KTH_Currency.Moisture);
            loaded = SaveData_JCY.Load(sceneName);
            if (loaded == null) return;
            hud.SetSurvivorsNow(loaded.survivors);
            if (order != null) isDayOver = order.Restore(loaded.day, loaded.completedOrders);
        }

        private IEnumerator Start()
        {
            // KthLink_HTY가 Start에서 하루를 시작하는 양을 기억하고, 노드 창도 Start에서 준비되므로 그 뒤에 되돌린다.
            yield return null;
            if (loaded != null) RestoreNodesAndCurrency();
            new ResetRows_JCY(hud, ResetNodes, ResetAll);
            isReady = true;

            var wait = new WaitForSecondsRealtime(SaveInterval); // 노드 창이 게임을 멈춘 동안에도 저장한다
            while (true)
            {
                Save();
                yield return wait;
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) Save();
        }

        private void OnApplicationQuit() => Save();

        private void RestoreNodesAndCurrency()
        {
            var levels = new Dictionary<string, int>();
            foreach (SaveData_JCY.Node node in loaded.nodes) levels[node.id] = node.level;
            panel.SetLevels(levels);

            // 수분을 주는 노드가 다시 적용되며 늘어난 양까지 덮어쓰도록 노드 다음에 넣는다.
            // 균사는 처음부터 다시 자라야 하므로, 쏠 수 없게 되지 않도록 수분은 적어도 시작하는 양만큼 준다.
            currency.Set(KTH_Currency.Nutrition, isDayOver ? startNutrition : loaded.nutrition);
            currency.Set(KTH_Currency.Moisture, isDayOver ? startMoisture : Mathf.Max(loaded.moisture, startMoisture));
        }

        /// <summary>달라진 것이 있으면 저장한다. 게임이 끝났으면 저장을 지워 다음에 처음부터 시작하게 한다.</summary>
        public void Save()
        {
            if (!isReady) return;
            if (order != null && order.IsEnded)
            {
                isReady = false;
                SaveData_JCY.Delete(sceneName);
                return;
            }

            var data = new SaveData_JCY
            {
                survivors = hud.Survivors,
                nutrition = currency.Get(KTH_Currency.Nutrition),
                moisture = currency.Get(KTH_Currency.Moisture)
            };
            if (order != null)
            {
                data.day = order.Day;
                data.completedOrders = order.CompletedOrders;
            }
            foreach (KeyValuePair<string, int> entry in panel.Levels)
                data.nodes.Add(new SaveData_JCY.Node { id = entry.Key, level = entry.Value });

            string json = JsonUtility.ToJson(data);
            if (json == lastJson) return;
            lastJson = json;
            SaveData_JCY.Write(sceneName, json);
        }

        /// <summary>찍은 노드만 되돌리고 쓴 영양을 돌려준다. 수분 비축에 쓴 영양은 이미 수분을 받았으므로 돌려주지 않는다.</summary>
        public void ResetNodes()
        {
            int moisture = currency.Get(KTH_Currency.Moisture);
            int refund = panel.ResetNodes();
            currency.Set(KTH_Currency.Moisture, moisture);
            currency.Add(KTH_Currency.Nutrition, refund);
            Save();
        }

        /// <summary>진행 상태, 레시피 북, 튜토리얼 기록을 모두 지우고 씬을 처음부터 다시 연다. 소리 설정은 남는다.</summary>
        public void ResetAll()
        {
            isReady = false; // 씬이 바뀌는 사이에 다시 저장되지 않게 한다
            SaveData_JCY.Delete(sceneName);
            if (hud.TryGetComponent(out FoodBook_HTY book)) book.ResetRecord();
            Tutorial_JCY.ClearRecord();
            Time.timeScale = 1f;

            Scene scene = gameObject.scene;
#if UNITY_EDITOR
            // 빌드 목록에 없는 테스트 씬도 다시 열 수 있게 한다.
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(scene.buildIndex);
#endif
        }
    }
}
