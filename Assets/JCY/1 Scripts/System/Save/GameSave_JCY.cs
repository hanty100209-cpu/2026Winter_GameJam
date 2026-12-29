using System.Collections;
using System.Collections.Generic;
using HTY.Hud;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JCY
{
    /// <summary>
    /// 하루가 시작될 때마다 노드, 영양, 생존 인간 수를 저장하고, 게임을 다시 켜면 그 일차의 처음부터 시작한다.
    /// 하루 중간에 바뀐 것은 저장하지 않으므로, 도중에 끄면 그날 한 일은 모두 없던 일이 된다.
    /// 재화와 노드 창이 있는 씬이면 저절로 생기므로 씬에 놓을 필요가 없다.
    /// 음식 레시피 북의 기록도 함께 저장한다. 소리 설정은 따로 저장된다.
    /// </summary>
    public class GameSave_JCY : MonoBehaviour
    {
        private KTH_CurrencyManager currency;
        private KTH_AugmentPanel panel;
        private GameHud_HTY hud;
        private DishOrder_HTY order;
        private string sceneName;
        private JunShelfSystem shelves;
        private SaveData_JCY loaded;
        /// <summary>저장한 노드와 재화를 다 되돌렸는지. 저장한 것이 없어도 확인이 끝나면 true가 된다.</summary>
        public bool IsRestored { get; private set; }

        private int savedDay; // 마지막으로 저장했거나 불러온 일차. 아직 없으면 0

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
            save.shelves = FindFirstObjectByType<JunShelfSystem>();
            save.LoadBeforeStart();
        }

        // 첫 주문은 Start에서 시작하므로 일차는 그 전에 되돌려야 한다.
        private void LoadBeforeStart()
        {
            loaded = SaveData_JCY.Load(sceneName);
            if (loaded == null) return;
            hud.SetSurvivorsNow(loaded.survivors);
            if (order == null) return;
            order.Restore(loaded.day);
            savedDay = order.Day;
        }

        private IEnumerator Start()
        {
            // KthLink_HTY가 Start에서 하루를 시작하는 양을 기억하고, 노드 창도 Start에서 준비되므로 그 뒤에 되돌린다.
            yield return null;
            if (loaded != null) RestoreNodesAndCurrency();
            IsRestored = true;
            new ResetRows_JCY(hud, ResetNodes, ResetAll, StartNewGame);
            if (order == null) yield break; // 일차가 없는 씬은 저장할 때가 없다

            while (!order.IsEnded)
            {
                // 일차 숫자는 균사와 재화가 그날의 처음 상태로 돌아간 뒤에 바뀐다.
                if (order.Day != savedDay) SaveDay();
                yield return null;
            }
            SaveData_JCY.Delete(sceneName); // 게임이 끝났으면 다음에 처음부터 시작하게 한다
        }

        private void RestoreNodesAndCurrency()
        {
            var levels = new Dictionary<string, int>();
            foreach (SaveData_JCY.Node node in loaded.nodes) levels[node.id] = node.level;
            panel.SetLevels(levels, loaded.spentNutrition);
            if (loaded.foods != null && hud.TryGetComponent(out FoodBook_HTY book))
                foreach (SaveData_JCY.Node food in loaded.foods) book.Restore(food.id, food.level);

            currency.Set(KTH_Currency.Nutrition, loaded.nutrition);
            // 시작 수분은 노드에 따라 달라지므로 노드 다음에 넣는다.
            var day = FindFirstObjectByType<JunDay>();
            if (day != null) currency.Set(KTH_Currency.Moisture, day.StartMoisture);
        }

        // 하루가 시작된 상태를 저장한다.
        private void SaveDay()
        {
            savedDay = order.Day;
            var data = new SaveData_JCY
            {
                day = order.Day,
                shelfDamage = shelves != null ? shelves.Capture() : loaded?.shelfDamage,
                survivors = hud.Survivors,
                nutrition = currency.Get(KTH_Currency.Nutrition),
                spentNutrition = panel.SpentNutrition
            };
            foreach (KeyValuePair<string, int> entry in panel.Levels)
                data.nodes.Add(new SaveData_JCY.Node { id = entry.Key, level = entry.Value });
            if (hud.TryGetComponent(out FoodBook_HTY book))
                foreach (KeyValuePair<string, int> entry in book.Record)
                    data.foods.Add(new SaveData_JCY.Node { id = entry.Key, level = entry.Value });
            SaveData_JCY.Write(sceneName, data);
        }

        /// <summary>찍은 노드만 되돌리고 쓴 영양을 돌려준다.</summary>
        public void ResetNodes()
        {
            currency.Add(KTH_Currency.Nutrition, panel.ResetNodes());
        }

        /// <summary>진행 상태, 튜토리얼과 레시피 북 기록을 모두 지우고 씬을 처음부터 다시 연다. 소리 설정은 남는다.</summary>
        public void ResetAll()
        {
            ClearProgress();
            SaveData_JCY.TutorialDone = false;
            Scene scene = gameObject.scene;
#if UNITY_EDITOR
            // 빌드 목록에 없는 테스트 씬도 다시 열 수 있게 한다.
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(scene.buildIndex);
#endif
        }

        /// <summary>진행 상태와 레시피 북 기록을 지우고 타이틀로 돌아간다. 다시 시작하면 1일차부터다. 튜토리얼은 다시 나오지 않는다.</summary>
        public void StartNewGame()
        {
            ClearProgress();
            SceneManager.LoadScene(EndingView_HTY.TitleScene);
        }

        private void ClearProgress()
        {
            StopAllCoroutines(); // 씬이 바뀌는 사이에 다시 저장되지 않게 한다
            SaveData_JCY.Delete(sceneName);
            if (hud.TryGetComponent(out FoodBook_HTY book)) book.ResetRecord();
            Time.timeScale = 1f;
        }
    }
}
