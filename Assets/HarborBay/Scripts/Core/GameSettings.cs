using UnityEngine;

namespace HarborBay
{
    public enum GraphicsPreset { Low = 0, Medium = 1, High = 2 }

    /// <summary>Player-facing settings persisted in PlayerPrefs.</summary>
    public static class GameSettings
    {
        public static float LookSensitivity = 1f;
        public static bool InvertY;
        public static bool TiltSteering;
        public static float ButtonScale = 1f;
        public static float ButtonOpacity = 0.55f;
        public static GraphicsPreset Graphics = GraphicsPreset.Medium;
        public static float MusicVolume = 0.6f;
        public static float SfxVolume = 1f;

        public static void Load()
        {
            LookSensitivity = PlayerPrefs.GetFloat("hb_sens", 1f);
            InvertY = PlayerPrefs.GetInt("hb_invy", 0) == 1;
            TiltSteering = PlayerPrefs.GetInt("hb_tilt", 0) == 1;
            ButtonScale = PlayerPrefs.GetFloat("hb_btnscale", 1f);
            ButtonOpacity = PlayerPrefs.GetFloat("hb_btnalpha", 0.55f);
            Graphics = (GraphicsPreset)PlayerPrefs.GetInt("hb_gfx", SystemInfo.systemMemorySize < 3000 ? 0 : 1);
            MusicVolume = PlayerPrefs.GetFloat("hb_music", 0.6f);
            SfxVolume = PlayerPrefs.GetFloat("hb_sfx", 1f);
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat("hb_sens", LookSensitivity);
            PlayerPrefs.SetInt("hb_invy", InvertY ? 1 : 0);
            PlayerPrefs.SetInt("hb_tilt", TiltSteering ? 1 : 0);
            PlayerPrefs.SetFloat("hb_btnscale", ButtonScale);
            PlayerPrefs.SetFloat("hb_btnalpha", ButtonOpacity);
            PlayerPrefs.SetInt("hb_gfx", (int)Graphics);
            PlayerPrefs.SetFloat("hb_music", MusicVolume);
            PlayerPrefs.SetFloat("hb_sfx", SfxVolume);
            PlayerPrefs.Save();
        }
    }

    /// <summary>Applies Low / Medium / High presets: frame rate, shadows, draw distance, crowd density.</summary>
    public static class GraphicsManager
    {
        static int nativeW, nativeH;

        public static int TrafficCount => Pick(6, 10, 14);
        public static int PedestrianCount => Pick(8, 14, 20);
        public static float StreamRadius => Pick(190f, 240f, 300f);
        public static float FarClip => Pick(260f, 360f, 480f);
        public static int RainParticles => Pick(250, 600, 1200);

        static T Pick<T>(T low, T med, T high) =>
            GameSettings.Graphics == GraphicsPreset.Low ? low : GameSettings.Graphics == GraphicsPreset.Medium ? med : high;

        public static void Apply()
        {
            if (nativeW == 0) { nativeW = Screen.width; nativeH = Screen.height; }

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Pick(30, 30, 60);
            QualitySettings.shadows = Pick(ShadowQuality.Disable, ShadowQuality.HardOnly, ShadowQuality.All);
            QualitySettings.shadowDistance = Pick(0f, 60f, 110f);
            QualitySettings.shadowCascades = Pick(1, 1, 2);
            QualitySettings.lodBias = Pick(0.6f, 1f, 1.5f);
            QualitySettings.pixelLightCount = Pick(0, 1, 2);
            QualitySettings.antiAliasing = Pick(0, 0, 2);
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;

            if (Application.isMobilePlatform)
            {
                float rs = Pick(0.7f, 0.85f, 1f);
                Screen.SetResolution(Mathf.RoundToInt(nativeW * rs), Mathf.RoundToInt(nativeH * rs), true);
            }

            var cam = GameManager.Instance ? GameManager.Instance.Cam : null;
            if (cam) cam.Cam.farClipPlane = FarClip;
            if (GameManager.Instance && GameManager.Instance.Environment)
                GameManager.Instance.Environment.ApplyPreset();
        }
    }
}
