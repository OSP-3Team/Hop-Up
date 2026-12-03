using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Project.Inventory;

namespace Project.UI
{
    /// <summary>
    /// ESC(일시정지) 메뉴 (UI-09). 계속하기 / 설정 / 메인으로.
    /// 게임 씬에서 ESC 입력은 이 스크립트 한 곳에서만 처리한다 (설정 창의 Close With Escape는 끈다).
    /// ESC 순서: ① 설정 창이 열려 있으면 설정 창만 닫기 → ② I·E 창이 열려 있으면 그 창 닫기 → ③ 메뉴 열기/닫기
    /// </summary>
    public class PauseMenuUI : MonoBehaviour
    {
        [Header("창")]
        [SerializeField, Tooltip("열고 닫을 메뉴 패널 (이 스크립트가 붙은 오브젝트의 자식)")]
        private GameObject panel;

        [SerializeField] private Button continueButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button mainMenuButton;

        [Header("연결")]
        [SerializeField, Tooltip("설정 창 (SettingsWindow 프리팹)")]
        private SettingsWindowUI settingsWindow;

        [SerializeField, Tooltip("I·E 창을 관리하는 WindowManager")]
        private WindowManager windowManager;

        [SerializeField] private Hotbar hotbar;

        [SerializeField, Tooltip("비우면 씬에서 자동으로 찾음")]
        private PlayerController player;

        [SerializeField, Tooltip("일시정지 중 꺼 둘 컴포넌트 (상점·인벤토리 창, 농사 클릭 등). 입력이 게임으로 새지 않게")]
        private Behaviour[] disableWhilePaused;

        [SerializeField] private string mainMenuSceneName = "MainMenu";

        private Canvas rootCanvas;
        private bool paused;
        private bool leaving; // 메인으로 이동 중

        // 열기 전 상태를 기억했다가 계속하기 때 되돌림
        private float savedTimeScale = 1f;
        private CursorLockMode savedLockState;
        private bool savedCursorVisible;
        private bool savedPlayerInput;
        private bool savedHotbarInput;
        private bool[] savedEnabled;

        public bool IsPaused => paused;

        // 일시정지 상태가 바뀔 때 발생 (HUD 등에서 필요하면 구독)
        public event Action<bool> OnPausedChanged;

        private void Awake()
        {
            if (panel == null)
            {
                Debug.LogError("[PauseMenuUI] Panel이 연결되지 않았습니다", this);
                enabled = false;
                return;
            }

            if (player == null) player = FindAnyObjectByType<PlayerController>();

            Canvas canvas = GetComponentInParent<Canvas>();
            rootCanvas = canvas != null ? canvas.rootCanvas : null;

            continueButton.onClick.AddListener(Resume);
            settingsButton.onClick.AddListener(OpenSettings);
            mainMenuButton.onClick.AddListener(GoToMainMenu);

            panel.SetActive(false);
        }

        private void OnEnable()
        {
            if (settingsWindow != null) settingsWindow.OnOpenChanged += OnSettingsOpenChanged;
        }

        private void OnDisable()
        {
            if (settingsWindow != null) settingsWindow.OnOpenChanged -= OnSettingsOpenChanged;
        }

        private void OnDestroy()
        {
            // 혹시 일시정지 상태로 씬이 바뀌어도 시간·소리가 멈춘 채 남지 않게
            if (paused)
            {
                Time.timeScale = 1f;
                AudioListener.pause = false;
            }
        }

        private void Update()
        {
            if (leaving) return;

            Keyboard kb = Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame) return;

            // ① 설정 창이 열려 있으면 설정 창만 닫고 메뉴로 돌아감
            if (settingsWindow != null && settingsWindow.IsOpen)
            {
                settingsWindow.Close();
                return;
            }

            // 메뉴가 열려 있으면 닫기 (= 계속하기)
            if (paused)
            {
                Resume();
                return;
            }

            // 오프닝·엔딩 연출 중에는 Canvas가 꺼져 있음 → 메뉴를 열지 않음 (오프닝은 ESC가 건너뛰기)
            if (rootCanvas != null && !rootCanvas.enabled) return;

            // ② I·E 창이 열려 있으면 그 창부터 닫음
            if (windowManager != null && windowManager.CloseAll()) return;

            // ③ 메뉴 열기
            Pause();
        }

        public void Pause()
        {
            if (paused) return;
            paused = true;

            savedTimeScale = Time.timeScale;
            savedLockState = Cursor.lockState;
            savedCursorVisible = Cursor.visible;

            if (player != null)
            {
                savedPlayerInput = player.InputEnabled;
                player.InputEnabled = false; // 시점·이동·발판 설치 막기
            }

            if (hotbar != null)
            {
                savedHotbarInput = hotbar.InputEnabled;
                hotbar.InputEnabled = false;
            }

            savedEnabled = new bool[disableWhilePaused != null ? disableWhilePaused.Length : 0];
            for (int i = 0; i < savedEnabled.Length; i++)
            {
                Behaviour b = disableWhilePaused[i];
                if (b == null) continue;
                savedEnabled[i] = b.enabled;
                b.enabled = false;
            }

            Time.timeScale = 0f;
            AudioListener.pause = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            panel.SetActive(true);
            OnPausedChanged?.Invoke(true);
        }

        public void Resume()
        {
            if (!paused) return;

            if (settingsWindow != null && settingsWindow.IsOpen)
                settingsWindow.Close();

            paused = false;
            panel.SetActive(false);

            Time.timeScale = savedTimeScale;
            AudioListener.pause = false;
            Cursor.lockState = savedLockState;
            Cursor.visible = savedCursorVisible;

            if (player != null) player.InputEnabled = savedPlayerInput;
            if (hotbar != null) hotbar.InputEnabled = savedHotbarInput;

            for (int i = 0; i < savedEnabled.Length; i++)
            {
                Behaviour b = disableWhilePaused[i];
                if (b != null) b.enabled = savedEnabled[i];
            }

            OnPausedChanged?.Invoke(false);
        }

        private void OpenSettings()
        {
            if (settingsWindow == null) return;
            panel.SetActive(false); // 설정 창이 열린 동안 메뉴는 숨김
            settingsWindow.Open();
        }

        private void OnSettingsOpenChanged(bool open)
        {
            // 설정 창이 닫히면 메뉴로 돌아옴
            if (!open && paused && !leaving) panel.SetActive(true);
        }

        private void GoToMainMenu()
        {
            if (leaving) return;
            leaving = true;

            // 착지 상태면 저장, 공중·낙하 중이면 저장하지 않고 마지막 자동 저장 유지 (SaveManager가 판단)
            bool saved = SaveManager.Instance != null && SaveManager.Instance.SaveNow();
            Debug.Log(saved
                ? "[PauseMenu] 저장하고 메인 메뉴로 이동합니다"
                : "[PauseMenu] 공중·낙하 중이라 저장하지 않고 메인 메뉴로 이동합니다 (마지막 자동 저장 유지)");

            // 시간·소리를 되돌려야 화면 전환(페이드)이 정상 동작
            Time.timeScale = 1f;
            AudioListener.pause = false;

            if (ScreenFader.Instance != null)
                ScreenFader.Instance.FadeOutAndLoad(mainMenuSceneName);
            else
                SceneManager.LoadScene(mainMenuSceneName);
        }
    }
}