using System;
using System.IO;
using UnityEngine;

namespace Project.Core
{
    // settings.json에 저장되는 값 (게임 세이브 save.json과는 별도 파일)
    [Serializable]
    public class SettingsData
    {
        public float masterVolume = 1f;
        public float bgmVolume = 0.8f;
        public float sfxVolume = 0.8f;
        public float mouseSensitivity = 1f; // 배율: 1이면 PlayerController의 기본 감도 그대로
        public int resolutionWidth;          // 0이면 아직 고른 적 없음 → 현재 화면 그대로
        public int resolutionHeight;
        public bool fullscreen = true;
    }

    /// <summary>
    /// 설정 값(볼륨·마우스 감도·해상도)을 들고 있고 settings.json으로 저장·불러오기 한다. (UI-08)
    /// 씬에 오브젝트를 둘 필요 없이 어디서나 GameSettings.MasterVolume 처럼 읽는다.
    /// </summary>
    public static class GameSettings
    {
        public const string FileName = "settings.json";
        public const float MinSensitivity = 0.2f;
        public const float MaxSensitivity = 3f;

        private static SettingsData data;

        // 값이 바뀔 때마다 발생 (볼륨·감도를 직접 적용하는 스크립트가 구독)
        public static event Action Changed;

        public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        private static SettingsData Data
        {
            get
            {
                if (data == null) Load();
                return data;
            }
        }

        public static float MasterVolume => Data.masterVolume;
        public static float BgmVolume => Data.bgmVolume;
        public static float SfxVolume => Data.sfxVolume;
        public static float MouseSensitivity => Data.mouseSensitivity;
        public static int ResolutionWidth => Data.resolutionWidth;
        public static int ResolutionHeight => Data.resolutionHeight;
        public static bool Fullscreen => Data.fullscreen;

        // 게임이 켜질 때(첫 씬을 불러오기 전) 한 번 자동 실행
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            // Play를 다시 눌렀을 때 이전 Play의 값·구독이 남지 않도록 비움
            data = null;
            Changed = null;

            Load();
            ApplyAudio();
            ApplyDisplay();
        }

        public static void Load()
        {
            data = new SettingsData();

            if (File.Exists(FilePath))
            {
                try
                {
                    // 파일에 없는 항목은 기본값이 그대로 남는다
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(FilePath), data);
                    Debug.Log($"[GameSettings] 불러옴: {FilePath}");
                }
                catch (Exception e)
                {
                    data = new SettingsData();
                    Debug.LogWarning($"[GameSettings] 설정 파일을 읽지 못해 기본값을 씁니다: {e.Message}");
                }
            }
            else
            {
                // 처음 실행: 지금 화면 상태(전체화면 여부)를 기본값으로 삼는다
                data.fullscreen = Screen.fullScreenMode != FullScreenMode.Windowed;
                Debug.Log("[GameSettings] 설정 파일이 없어 기본값을 씁니다");
            }

            ClampAll();
        }

        public static void Save()
        {
            try
            {
                File.WriteAllText(FilePath, JsonUtility.ToJson(Data, true));
                Debug.Log($"[GameSettings] 저장함: {FilePath}");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[GameSettings] 설정을 저장하지 못했습니다: {e.Message}");
            }
        }

        public static void SetMasterVolume(float value)
        {
            Data.masterVolume = Mathf.Clamp01(value);
            ApplyAudio();
            Changed?.Invoke();
        }

        public static void SetBgmVolume(float value)
        {
            Data.bgmVolume = Mathf.Clamp01(value);
            Changed?.Invoke();
        }

        public static void SetSfxVolume(float value)
        {
            Data.sfxVolume = Mathf.Clamp01(value);
            Changed?.Invoke();
        }

        public static void SetMouseSensitivity(float value)
        {
            Data.mouseSensitivity = Mathf.Clamp(value, MinSensitivity, MaxSensitivity);
            Changed?.Invoke();
        }

        public static void SetResolution(int width, int height)
        {
            Data.resolutionWidth = width;
            Data.resolutionHeight = height;
            ApplyDisplay();
            Changed?.Invoke();
        }

        public static void SetFullscreen(bool value)
        {
            Data.fullscreen = value;
            ApplyDisplay();
            Changed?.Invoke();
        }

        // 설정 창의 "기본값" 버튼용
        public static void ResetToDefaults()
        {
            data = new SettingsData();
            ApplyAudio();
            ApplyDisplay();
            Changed?.Invoke();
        }

        private static void ApplyAudio()
        {
            // 마스터 볼륨은 모든 소리에 한 번에 적용된다
            AudioListener.volume = Data.masterVolume;
        }

        private static void ApplyDisplay()
        {
            FullScreenMode mode = Data.fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;

            if (Data.resolutionWidth > 0 && Data.resolutionHeight > 0)
                Screen.SetResolution(Data.resolutionWidth, Data.resolutionHeight, mode);
            else
                Screen.fullScreenMode = mode;
        }

        private static void ClampAll()
        {
            data.masterVolume = Mathf.Clamp01(data.masterVolume);
            data.bgmVolume = Mathf.Clamp01(data.bgmVolume);
            data.sfxVolume = Mathf.Clamp01(data.sfxVolume);
            data.mouseSensitivity = Mathf.Clamp(data.mouseSensitivity, MinSensitivity, MaxSensitivity);
        }
    }
}