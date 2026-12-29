using UnityEngine;

/// <summary>월드 높이로 냉장고의 층을 찾는다. 선반 시스템이 없는 씬은 모두 맨 위층으로 본다.</summary>
public static class JunZones
{
    static JunShelfSystem shelves;
    static KTH_FoodFloors floors;
    static UnityEngine.SceneManagement.SceneHandle searchedScene;

    public static int FloorAt(float worldY)
    {
        if (shelves == null)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (scene == searchedScene) return 0;
            searchedScene = scene;
            shelves = Object.FindFirstObjectByType<JunShelfSystem>();
            if (shelves == null) return 0;
            floors = KTH_FoodFloors.Load();
        }
        if (floors == null) return 0;
        return floors.FloorAt(shelves.transform.InverseTransformPoint(new Vector3(0f, worldY)).y);
    }

    public static JunBalance.Zone At(float worldY) => JunBalance.Current.GetZone(FloorAt(worldY));

}
