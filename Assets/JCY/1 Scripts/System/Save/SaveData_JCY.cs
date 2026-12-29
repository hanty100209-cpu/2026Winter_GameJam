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

        public int day = 1;
        public int survivors;
        public int nutrition;
        public int moisture;
        public string shelfDamage;
        public List<Node> nodes = new List<Node>();

        /// <summary>저장한 것이 없거나 읽을 수 없으면 null.</summary>
        public static SaveData_JCY Load(string sceneName)
        {
            string json = PlayerPrefs.GetString(KeyPrefix + sceneName, "");
            if (json.Length == 0) return null;
            try
            {
                return JsonUtility.FromJson<SaveData_JCY>(json);
            }
            catch (ArgumentException e)
            {
                Debug.LogError($"저장한 게임을 읽지 못해 처음부터 시작합니다: {e.Message}");
                return null;
            }
        }

        public static void Write(string sceneName, string json)
        {
            PlayerPrefs.SetString(KeyPrefix + sceneName, json);
            PlayerPrefs.Save();
        }

        public static void Delete(string sceneName)
        {
            PlayerPrefs.DeleteKey(KeyPrefix + sceneName);
            PlayerPrefs.Save();
        }
    }
}
