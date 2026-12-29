using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace HTY.Hud
{
    /// <summary>엔딩 화면. 해피 엔딩인지 배드 엔딩인지에 맞는 글을 띄우고, 다시 하거나 타이틀로 돌아가게 한다.</summary>
    public class EndingView_HTY
    {
        const string HiddenClass = "hidden";
        const string ShownClass = "ending--shown";
        const long ShowDelay = 50; // 화면에 놓인 다음 프레임에 클래스를 바꿔야 서서히 나타난다 (밀리초)
        /// <summary>돌아갈 타이틀 씬. Build Settings에 들어 있어야 한다.</summary>
        public const string TitleScene = "Assets/Jun/Title/JunTitle.unity";

        readonly VisualElement screen;
        readonly Label kind, title, text;

        public EndingView_HTY(VisualElement root)
        {
            screen = root.Q("ending");
            kind = root.Q<Label>("ending-kind");
            title = root.Q<Label>("ending-title");
            text = root.Q<Label>("ending-text");
            root.Q<Button>("ending-retry").clicked += Retry;
            root.Q<Button>("ending-home").clicked += () => SceneManager.LoadScene(TitleScene);
        }

        /// <summary>해피 엔딩: 기한 안에 인간이 모두 사라졌다.</summary>
        public void ShowHappy(int day) =>
            Show("ending--happy", "해피 엔딩", "곰팡이의 시대", $"{day}일 만에 인간이 모두 사라졌습니다\n이제 세상은 곰팡이의 것입니다");

        /// <summary>배드 엔딩: 기한이 지났는데 인간이 살아남았다.</summary>
        public void ShowBad(int day, int survivors) =>
            Show("ending--bad", "배드 엔딩", "냉장고 대청소", $"{day}일이 지나도록 인간 {survivors}명이 살아남았습니다\n사람들은 곰팡이 핀 냉장고를 통째로 내다 버렸습니다");

        void Show(string kindClass, string kindText, string titleText, string bodyText)
        {
            kind.text = kindText;
            title.text = titleText;
            text.text = bodyText;
            screen.AddToClassList(kindClass);
            screen.RemoveFromClassList(HiddenClass);
            screen.schedule.Execute(() => screen.AddToClassList(ShownClass)).ExecuteLater(ShowDelay);
        }

        static void Retry()
        {
            string path = SceneManager.GetActiveScene().path;
#if UNITY_EDITOR
            // 에디터에서는 Build Settings에 없는 씬도 다시 열린다.
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(path);
#endif
        }
    }
}
