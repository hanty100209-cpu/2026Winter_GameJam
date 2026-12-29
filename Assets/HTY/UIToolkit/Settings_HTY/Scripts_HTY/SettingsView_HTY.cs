using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace HTY.Settings
{
    /// <summary>Settings_HTY.uxml의 버튼과 슬라이더를 설정값에 잇는다. 타이틀과 메인 HUD가 함께 쓴다.</summary>
    public class SettingsView_HTY
    {
        readonly VisualElement root;
        readonly Button soundButton, fullscreenButton;

        public SettingsView_HTY(VisualElement root, Action close)
        {
            this.root = root;
            soundButton = root.Q<Button>("sound-button");
            fullscreenButton = root.Q<Button>("fullscreen-button");

            root.Q<Button>("settings-close").clicked += close;
            soundButton.clicked += () => GameSettings_HTY.SoundOn = !GameSettings_HTY.SoundOn;
            fullscreenButton.clicked += () => Screen.fullScreen = !Screen.fullScreen;
            BindVolume("master", GameSettings_HTY.MasterVolume, value => GameSettings_HTY.MasterVolume = value);
            BindVolume("bgm", GameSettings_HTY.BgmVolume, value => GameSettings_HTY.BgmVolume = value);
            BindVolume("sfx", GameSettings_HTY.SfxVolume, value => GameSettings_HTY.SfxVolume = value);
            Refresh();
        }

        /// <summary>켬과 끔 표시를 맞춘다. Screen.fullScreen은 다음 프레임에 바뀌므로 매 프레임 부른다.</summary>
        public void Refresh()
        {
            SetSwitch(soundButton, GameSettings_HTY.SoundOn);
            SetSwitch(fullscreenButton, Screen.fullScreen);
        }

        static void SetSwitch(Button button, bool isOn)
        {
            string text = isOn ? "켬" : "끔";
            if (button.text != text) button.text = text;
        }

        void BindVolume(string elementName, float current, Action<float> apply)
        {
            var slider = root.Q<Slider>(elementName + "-slider");
            var label = root.Q<Label>(elementName + "-value");
            slider.SetValueWithoutNotify(current);
            label.text = Mathf.RoundToInt(current).ToString();
            slider.RegisterValueChangedCallback(e =>
            {
                label.text = Mathf.RoundToInt(e.newValue).ToString();
                apply(e.newValue);
            });
        }
    }
}
