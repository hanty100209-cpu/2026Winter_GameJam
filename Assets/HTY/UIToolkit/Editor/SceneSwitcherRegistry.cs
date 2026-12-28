using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HTY.EditorTools
{
    /// <summary>
    /// 사용자가 등록한 씬 목록. Git에서 제외되는 UserSettings 폴더에 저장되어 사람마다 따로 관리된다.
    /// 씬 이름이나 위치가 바뀌어도 유지되도록 경로 대신 GUID를 저장한다.
    /// </summary>
    [FilePath("UserSettings/HTYSceneSwitcher.asset", FilePathAttribute.Location.ProjectFolder)]
    public class SceneSwitcherRegistry : ScriptableSingleton<SceneSwitcherRegistry>
    {
        [SerializeField] private List<string> sceneGuids = new List<string>();

        public IReadOnlyList<string> SceneGuids => sceneGuids;

        /// <summary>목록에 추가한다. 이미 등록된 씬이면 false를 반환한다.</summary>
        public bool Add(string guid)
        {
            if (string.IsNullOrEmpty(guid) || sceneGuids.Contains(guid)) return false;

            sceneGuids.Add(guid);
            Save(true);
            return true;
        }

        public void Remove(string guid)
        {
            if (sceneGuids.Remove(guid)) Save(true);
        }
    }
}
