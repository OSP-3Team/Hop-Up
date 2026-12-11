using UnityEngine;
using UnityEngine.InputSystem;
using Project.Inventory;
using Project.UI;

namespace HopUp.FarmEconomy
{
    /// <summary>
    /// 플레이어가 화면 가운데(조준점)로 밭을 보고
    ///   좌클릭 : 다 자랐으면 수확 / 자라는 중이면 물주기(이미 줬으면 안내) / 비어 있으면 "손에 든 씨앗" 심기
    ///   F 키   : 물주기
    /// 를 하게 해 주는 컴포넌트. Player 오브젝트(또는 아무 빈 오브젝트)에 붙인다. (SYS-06·07·15)
    ///
    /// 규칙
    /// - 심기는 씨앗을 손에 들고 있을 때만 된다(핫바 선택 칸 기준). 빈손이면 안내만 한다. 일반·속성·황금 씨앗 모두 같은 방식이다.
    /// - 발판·음식 등을 들고 있으면 좌클릭은 그 기능 몫이라 이 컴포넌트는 반응하지 않는다.
    /// - 커서가 풀려 있으면(상점·인벤토리 창이 열렸거나 에디터에서 Esc를 눌렀을 때) 반응하지 않는다.
    /// - R 키는 쓰지 않는다.
    /// </summary>
    public sealed class FarmPlantingInteractor : MonoBehaviour
    {
        [Tooltip("비워두면 Camera.main 을 쓴다")]
        [SerializeField] Camera viewCamera;
        [SerializeField] float reach = 6f;
        [SerializeField] bool logResult = true;

        [Tooltip("손에 든 씨앗을 알아내는 핫바. 비우면 자동으로 찾음")]
        [SerializeField] Hotbar hotbar;

        FarmPlot looking;   // 지금 조준점이 가리키는 밭
        PlayerController player;
        bool uiMode;        // Tab으로 켜는 "커서 풀기" 모드
        bool wasLocked;     // 직전 프레임에 커서가 잠겨 있었는가

        void Awake()
        {
            player = GetComponent<PlayerController>();
            if (hotbar == null) hotbar = FindAnyObjectByType<Hotbar>();
        }

        void Update()
        {
            if (TabKeyDown()) ToggleUiMode();

            // 커서가 잠긴 프레임이 이어질 때만 동작한다(창이 열려 커서가 풀렸거나, 에디터에서 클릭으로 커서를 다시 잠글 때의 첫 클릭은 무시)
            bool locked = Cursor.lockState == CursorLockMode.Locked;
            bool gameplay = locked && wasLocked && !uiMode;
            wasLocked = locked;
            if (!gameplay) { looking = null; return; }

            Camera cam = viewCamera != null ? viewCamera : Camera.main;
            if (cam == null) return;

            looking = FindPlotUnderCrosshair(cam);
            if (looking == null) return;

            EconomyHub hub = EconomyHub.Instance;
            if (hub == null) return;

            // 발판·음식 등을 들었으면 좌클릭은 그 기능이 쓴다(빈손·씨앗·재료일 때만 밭과 상호작용)
            ItemData held = hotbar != null ? hotbar.HeldItem : null;
            if (held != null && held.category != ItemCategory.Seed && held.category != ItemCategory.Ingredient) return;

            if (ActionKeyDown())
            {
                PlotModel plot = looking.Model;
                if (plot == null) return;

                switch (plot.Phase)
                {
                    case PlotPhase.Ready:
                    {
                        var r = hub.Field.HarvestToStock(looking.PlotIndex);
                        Log("수확: " + r);
                        FarmNotice.Harvest(r);
                        break;
                    }
                    case PlotPhase.Growing:
                    {
                        // SYS-07·15: 물을 안 줬으면 물주기, 이미 줬으면 "아직 자라는 중이에요"
                        var r = hub.Field.TryWater(looking.PlotIndex);
                        Log("물주기(클릭): " + r);
                        FarmNotice.Water(r);
                        break;
                    }
                    default:
                    {
                        // SYS-06: 손에 든 씨앗을 심는다 (씨앗을 안 들었으면 안내만)
                        if (held == null || ItemIds.CropIdFromSeed(held.id) == null)
                        {
                            Log("심기: 손에 씨앗이 없음");
                            GameNotice.Show("씨앗을 손에 들어주세요");
                            break;
                        }
                        var r = hub.Field.TryPlantFromInventory(looking.PlotIndex, held.id);
                        Log("심기(" + held.id + "): " + r);
                        FarmNotice.Plant(r);
                        break;
                    }
                }
            }
            else if (WaterKeyDown())
            {
                var r = hub.Field.TryWater(looking.PlotIndex);
                Log("물주기: " + r);
                FarmNotice.Water(r);
            }
        }

        FarmPlot FindPlotUnderCrosshair(Camera cam)
        {
            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            RaycastHit[] hits = Physics.RaycastAll(ray, reach, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit h in hits)
            {
                FarmPlot p = h.collider.GetComponentInParent<FarmPlot>();
                if (p != null) return p;
            }
            return null;
        }

        // 좌클릭만 쓴다(R 키 없음)
        static bool ActionKeyDown()
        {
            return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        }

        static bool TabKeyDown()
        {
            return Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame;
        }

        // Tab: 커서를 풀어서 시험 패널을 누를 수 있게 / 다시 잠가서 플레이
        void ToggleUiMode()
        {
            uiMode = !uiMode;
            Cursor.lockState = uiMode ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = uiMode;
            if (player != null) player.InputEnabled = !uiMode;
        }

        static bool WaterKeyDown()
        {
            return Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame;
        }

        void Log(string msg)
        {
            if (logResult) Debug.Log("[FarmPlantingInteractor] 밭 " + looking.PlotIndex + " " + msg, looking);
        }

        // 조준 중인 밭을 눈으로 확인하는 용도
        void OnGUI()
        {
            GUI.Label(new Rect(Screen.width - 260f, 10f, 250f, 24f),
                      uiMode ? "[Tab] 커서 풀림 - 패널 클릭 가능" : "[Tab] 커서 풀기");
            if (looking == null) return;
            GUI.Label(new Rect(Screen.width * 0.5f - 80f, Screen.height * 0.5f + 20f, 300f, 24f),
                      "밭 #" + looking.PlotIndex + "  [좌클릭: 심기/물주기/수확, F: 물주기]");
        }
    }
}
