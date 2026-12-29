using System;
using HTY.Hud;
using UnityEngine.UIElements;

namespace JCY
{
    /// <summary>HUD의 설정 창 아래에 초기화 버튼들을 붙인다. 실수로 지우지 않도록 두 번 눌러야 한다.</summary>
    public class ResetRows_JCY
    {
        private const long ConfirmTime = 3000; // 다시 누르기를 기다리는 시간 (밀리초)
        private const string ConfirmText = "한 번 더 누르기";

        public ResetRows_JCY(GameHud_HTY hud, Action resetNodes, Action resetAll, Action newGame)
        {
            VisualElement settings = hud.GetComponent<UIDocument>().rootVisualElement.Q("settings-panel");
            AddRow(settings, "reset-nodes", "노드 초기화", resetNodes);
            AddRow(settings, "reset-all", "처음부터 다시", resetAll);
            AddRow(settings, "new-game", "새로하기", newGame, "타이틀로");
        }

        private static void AddRow(VisualElement settings, string name, string title, Action reset, string idleText = "초기화")
        {
            var row = new VisualElement();
            row.AddToClassList("settings__row");
            var label = new Label(title);
            label.AddToClassList("settings__label");
            var button = new Button { name = name, text = idleText, focusable = false };
            button.AddToClassList("small-button");

            bool isConfirming = false;
            void Cancel()
            {
                isConfirming = false;
                button.text = idleText;
            }
            IVisualElementScheduledItem timeout = button.schedule.Execute(Cancel);
            timeout.Pause();

            button.clicked += () =>
            {
                if (isConfirming)
                {
                    timeout.Pause();
                    Cancel();
                    reset();
                    return;
                }
                isConfirming = true;
                button.text = ConfirmText;
                timeout.ExecuteLater(ConfirmTime);
            };

            row.Add(label);
            row.Add(button);
            settings.Add(row);
        }
    }
}
