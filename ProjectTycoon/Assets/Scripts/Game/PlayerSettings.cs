using GameKit.Audio;
using UnityEngine;

namespace ZooTycoon.Game
{
    // 기기 설정은 마을 저장을 지워도 남긴다.
    public sealed class PlayerSettings : ZooTycoon.UI.IDeviceSettings
    {
        private const string k_Music = "settings.music";
        private const string k_Effects = "settings.effects";
        private const string k_Vibration = "settings.vibration";
        private const int k_Step = 10;

        public int Music { get; private set; }
        public int Effects { get; private set; }
        public bool Vibration { get; private set; }

        internal void Load()
        {
            Music = Mathf.Clamp(PlayerPrefs.GetInt(k_Music, 100), 0, 100);
            Effects = Mathf.Clamp(PlayerPrefs.GetInt(k_Effects, 100), 0, 100);
            Vibration = PlayerPrefs.GetInt(k_Vibration, 0) == 1;
            Apply();
        }

        public void AdjustMusic(int steps)
        {
            Music = Mathf.Clamp(Music + steps * k_Step, 0, 100);
            PlayerPrefs.SetInt(k_Music, Music);
            Apply();
        }

        public void AdjustEffects(int steps)
        {
            Effects = Mathf.Clamp(Effects + steps * k_Step, 0, 100);
            PlayerPrefs.SetInt(k_Effects, Effects);
            Apply();
        }

        public void ToggleVibration()
        {
            Vibration = !Vibration;
            PlayerPrefs.SetInt(k_Vibration, Vibration ? 1 : 0);
            Pulse();
        }

        public void Pulse()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            if (Vibration)
            {
                Handheld.Vibrate();
            }
#endif
        }

        private void Apply()
        {
            SoundManager.Instance.BgmVolume = Music / 100f;
            SoundManager.Instance.SfxVolume = Effects / 100f;
        }
    }
}
