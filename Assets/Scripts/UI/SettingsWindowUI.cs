using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Project.Core;

namespace Project.UI
{
    /// <summary>
    /// 설정 창 (UI-08). 볼륨·마우스 감도·해상도·전체화면을 바꾸고 조작법을 보여 준다.
    /// 메인 메뉴와 ESC 메뉴(6.9)에서 같은 창을 쓴다.
    /// 이 스크립트는 항상 켜져 있는 오브젝트에 붙이고, 열고 닫을 패널은 그 자식으로 둔다.
    /// </summary>
    public class SettingsWindowUI : MonoBehaviour, IUIWindow
    {
        [Header("창")]
        [SerializeField, Tooltip("열고 닫을 패널 (이 스크립트가 붙은 오브젝트의 자식)")]
        private GameObject panel;

        [Header("소리")]
        [SerializeField] private Slider masterSlider;
        [SerializeField] private Slider bgmSlider;
        [SerializeField] private Slider sfxSlider;
        [SerializeField] private TMP_Text masterValueText;
        [SerializeField] private TMP_Text bgmValueText;
        [SerializeField] private TMP_Text sfxValueText;

        [Header("조작")]
        [SerializeField] private Slider sensitivitySlider;
        [SerializeField] private TMP_Text sensitivityValueText;

        [Header("화면")]
        [SerializeField] private TMP_Dropdown resolutionDropdown;
        [SerializeField] private Toggle fullscreenToggle;

        [Header("버튼")]
        [SerializeField] private Button closeButton;
        [SerializeField, Tooltip("기본값으로 되돌리기 (없으면 비워 둠)")]
        private Button resetButton;

        [Header("연결")]
        [SerializeField, Tooltip("메인 메뉴의 설정 버튼으로 열 때 연결 (게임 씬에서는 비워 둠)")]
        private MainMenuUI mainMenu;

        [SerializeField, Tooltip("창이 열려 있을 때 ESC로 닫기")]
        private bool closeWithEscape = true;

        // 드롭다운 항목 순서대로 해상도(가로, 세로)를 기억
        private readonly List<Vector2Int> resolutions = new List<Vector2Int>();

        public bool IsOpen => panel != null && panel.activeSelf;
        public event Action<bool> OnOpenChanged;

        private void Awake()
        {
            if (panel == null)
            {
                Debug.LogError("[SettingsWindowUI] Panel이 연결되지 않았습니다", this);
                enabled = false;
                return;
            }

            SetupSliders();
            BuildResolutionList();

            masterSlider.onValueChanged.AddListener(OnMasterChanged);
            bgmSlider.onValueChanged.AddListener(OnBgmChanged);
            sfxSlider.onValueChanged.AddListener(OnSfxChanged);
            sensitivitySlider.onValueChanged.AddListener(OnSensitivityChanged);
            resolutionDropdown.onValueChanged.AddListener(OnResolutionChanged);
            fullscreenToggle.onValueChanged.AddListener(OnFullscreenChanged);
            closeButton.onClick.AddListener(Close);
            if (resetButton != null) resetButton.onClick.AddListener(OnResetClicked);

            panel.SetActive(false); // 처음에는 닫힌 상태
        }

        private void OnEnable()
        {
            if (mainMenu != null) mainMenu.OnSettingsRequested += Open;
        }

        private void OnDisable()
        {
            if (mainMenu != null) mainMenu.OnSettingsRequested -= Open;
        }

        private void Update()
        {
            if (!closeWithEscape || !IsOpen) return;

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
                Close();
        }

        public void Open() => SetOpen(true);
        public void Close() => SetOpen(false);

        public void SetOpen(bool open)
        {
            if (IsOpen == open) return;

            if (open) RefreshFromSettings(); // 열 때 저장된 값으로 화면을 맞춤
            panel.SetActive(open);
            if (!open) GameSettings.Save();  // 닫을 때 한 번만 파일에 저장

            OnOpenChanged?.Invoke(open);
        }

        private void SetupSliders()
        {
            foreach (Slider s in new[] { masterSlider, bgmSlider, sfxSlider })
            {
                s.minValue = 0f;
                s.maxValue = 1f;
                s.wholeNumbers = false;
            }

            sensitivitySlider.minValue = GameSettings.MinSensitivity;
            sensitivitySlider.maxValue = GameSettings.MaxSensitivity;
            sensitivitySlider.wholeNumbers = false;
        }

        private void BuildResolutionList()
        {
            resolutions.Clear();

            // 모니터가 지원하는 해상도 (주사율만 다른 같은 크기는 하나로)
            foreach (Resolution r in Screen.resolutions)
            {
                var size = new Vector2Int(r.width, r.height);
                if (!resolutions.Contains(size)) resolutions.Add(size);
            }

            // 지금 화면 크기가 목록에 없으면 추가 (에디터에서는 Game 창 크기)
            var current = new Vector2Int(Screen.width, Screen.height);
            if (!resolutions.Contains(current)) resolutions.Add(current);

            // 큰 해상도가 위로
            resolutions.Sort((a, b) => a.x != b.x ? b.x.CompareTo(a.x) : b.y.CompareTo(a.y));

            var options = new List<string>();
            foreach (Vector2Int size in resolutions)
                options.Add($"{size.x} x {size.y}"); // 폰트에 없을 수 있는 '×' 대신 영문 x

            resolutionDropdown.ClearOptions();
            resolutionDropdown.AddOptions(options);
        }

        private void RefreshFromSettings()
        {
            // WithoutNotify: 화면만 맞추고 값 변경 이벤트는 다시 보내지 않음
            masterSlider.SetValueWithoutNotify(GameSettings.MasterVolume);
            bgmSlider.SetValueWithoutNotify(GameSettings.BgmVolume);
            sfxSlider.SetValueWithoutNotify(GameSettings.SfxVolume);
            sensitivitySlider.SetValueWithoutNotify(GameSettings.MouseSensitivity);
            fullscreenToggle.SetIsOnWithoutNotify(GameSettings.Fullscreen);

            resolutionDropdown.SetValueWithoutNotify(FindCurrentResolutionIndex());
            resolutionDropdown.RefreshShownValue();

            RefreshLabels();
        }

        private void RefreshLabels()
        {
            SetPercent(masterValueText, GameSettings.MasterVolume);
            SetPercent(bgmValueText, GameSettings.BgmVolume);
            SetPercent(sfxValueText, GameSettings.SfxVolume);

            if (sensitivityValueText != null)
                sensitivityValueText.text = GameSettings.MouseSensitivity.ToString("0.0");
        }

        private static void SetPercent(TMP_Text text, float value)
        {
            if (text != null) text.text = Mathf.RoundToInt(value * 100f) + "%";
        }

        private int FindCurrentResolutionIndex()
        {
            Vector2Int target = GameSettings.ResolutionWidth > 0
                ? new Vector2Int(GameSettings.ResolutionWidth, GameSettings.ResolutionHeight)
                : new Vector2Int(Screen.width, Screen.height);

            int index = resolutions.IndexOf(target);
            return index >= 0 ? index : 0;
        }

        private void OnMasterChanged(float value)
        {
            GameSettings.SetMasterVolume(value);
            RefreshLabels();
        }

        private void OnBgmChanged(float value)
        {
            GameSettings.SetBgmVolume(value);
            RefreshLabels();
        }

        private void OnSfxChanged(float value)
        {
            GameSettings.SetSfxVolume(value);
            RefreshLabels();
        }

        private void OnSensitivityChanged(float value)
        {
            // 0.1 단위로 맞춰 저장 (1.23 같은 애매한 값 방지)
            GameSettings.SetMouseSensitivity(Mathf.Round(value * 10f) / 10f);
            RefreshLabels();
        }

        private void OnResolutionChanged(int index)
        {
            if (index < 0 || index >= resolutions.Count) return;
            GameSettings.SetResolution(resolutions[index].x, resolutions[index].y);
        }

        private void OnFullscreenChanged(bool on)
        {
            GameSettings.SetFullscreen(on);
        }

        private void OnResetClicked()
        {
            GameSettings.ResetToDefaults();
            RefreshFromSettings();
        }
    }
}