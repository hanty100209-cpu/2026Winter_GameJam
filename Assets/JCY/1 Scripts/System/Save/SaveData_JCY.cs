using System;
using System.Collections.Generic;
using UnityEngine;

namespace JCY
{
    /// <summary>하루를 시작할 때의 진행 상태. 웹 빌드에서도 되도록 PlayerPrefs에 씬마다 하나씩 둔다.</summary>
    [Serializable]
    public class SaveData_JCY
    {
        [Serializable]
        public struct Node
        {
            public string id;
            public int level;
        }

        private const string KeyPrefix = "JCY.Save.";
        private const string TutorialKey = "JCY.TutorialDone";
        private const int Version = 1; // 저장한 것을 이어서 할 수 없을 만큼 게임이 바뀌면 올린다. 옛 저장은 버린다

        public int version; // 예전 저장에는 없어서 0으로 읽힌다. 기본값을 주면 구별할 수 없다
        public int day = 1;
        public int survivors;
        public int nutrition;
        public int spentNutrition; // 노드에 실제로 낸 영양. 초기화할 때 돌려준다
        public string shelfDamage;
        public List<Node> nodes = new List<Node>();
        public List<Node> foods = new List<Node>(); // 도감의 음식 ID와 해석도

        /// <summary>튜토리얼을 끝까지 봤는지. 엔딩을 보면 진행 상태가 지워지므로 따로 저장한다.</summary>
        public static bool TutorialDone
        {
            get => PlayerPrefs.GetInt(TutorialKey, 0) != 0;
            set
            {
                PlayerPrefs.SetInt(TutorialKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// <summary>저장한 것이 없거나, 읽을 수 없거나, 옛 버전이면 null.</summary>
        public static SaveData_JCY Load(string sceneName)
        {
            string json = PlayerPrefs.GetString(KeyPrefix + sceneName, "");
            if (json.Length == 0) return null;
            try
            {
                var data = JsonUtility.FromJson<SaveData_JCY>(json);
                return data != null && data.version == Version ? data : null;
            }
            catch (ArgumentException e)
            {
                Debug.LogError($"저장한 게임을 읽지 못해 처음부터 시작합니다: {e.Message}");
                return null;
            }
        }

        public static void Write(string sceneName, SaveData_JCY data)
        {
            data.version = Version;
            PlayerPrefs.SetString(KeyPrefix + sceneName, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }

        public static void Delete(string sceneName)
        {
            PlayerPrefs.DeleteKey(KeyPrefix + sceneName);
            PlayerPrefs.Save();
        }
    }
}
