using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace HopUp.FarmEconomy
{
    /// <summary>
    /// 임시 시험용 패널. 코인 지급, 성장 빨리 감기, 지대 도달 처리를 한다.
    /// 패널은 F1 키 또는 인스펙터의 'Show Panel' 체크박스로 켜고 끈다(둘이 서로 연동, 마지막 선택은 다음 재생에도 기억).
    /// 밭 칸 색: 회색=잠김, 갈색=빈 밭, 연두=성장 중, 주황=수확 가능.
    /// 확인이 끝나면 이 파일을 삭제해도 된다.
    /// </summary>
    public sealed class FarmPlantingTester : MonoBehaviour
    {
        const string PrefKey = "HopUp.FarmTester.ShowPanel";

        [Header("시험 패널")]
        [Tooltip("체크하면 화면에 시험 패널이 보인다. F1 키로도 켜고 끌 수 있다.")]
        [SerializeField] bool showPanel = false;
        [SerializeField] string seedItemId = "seed_normal";
        [Tooltip("밭 칸을 상태에 따라 색칠한다(회색=잠김, 갈색=빈 밭, 연두=성장 중, 주황=수확 가능)")]
        [SerializeField] bool colorPlots = true;

        static readonly Color LockedColor = new Color(0.45f, 0.45f, 0.45f);
        static readonly Color EmptyColor = new Color(0.45f, 0.30f, 0.20f);
        static readonly Color GrowingColor = new Color(0.55f, 0.80f, 0.35f);
        static readonly Color ReadyColor = new Color(1.00f, 0.60f, 0.15f);

        static bool panelVisible;
        static Rect panelRect;

        /// <summary>IMGUI 좌표(왼쪽 위가 원점)의 점이 시험 패널 위에 있는지. 좌클릭 심기가 패널 클릭을 무시할 때 쓴다.</summary>
        public static bool IsPointerOverPanel(Vector2 guiPoint)
        {
            return panelVisible && panelRect.Contains(guiPoint);
        }

        FarmPlot[] plots = new FarmPlot[0];
        MaterialPropertyBlock block;
        string message = "";
        bool lastShowPanel;

        void Awake()
        {
            showPanel = PlayerPrefs.GetInt(PrefKey, showPanel ? 1 : 0) == 1;
            lastShowPanel = showPanel;
        }

        void Start()
        {
            plots = FindObjectsByType<FarmPlot>();
            System.Array.Sort(plots, (a, b) => a.PlotIndex.CompareTo(b.PlotIndex));

            var seen = new HashSet<int>();
            foreach (FarmPlot p in plots)
            {
                if (!seen.Add(p.PlotIndex))
                    Debug.LogWarning("[FarmPlantingTester] Plot Index가 겹칩니다: " + p.PlotIndex + " (" + p.name + ")", p);
            }
            Debug.Log("[FarmPlantingTester] FarmPlot " + plots.Length + "개 발견");
        }

        void OnDisable()
        {
            panelVisible = false;
        }

        void Update()
        {
            // 인스펙터에서 체크박스를 바꾸면 선택을 저장해 다음 재생에도 유지한다
            if (showPanel != lastShowPanel)
            {
                lastShowPanel = showPanel;
                PlayerPrefs.SetInt(PrefKey, showPanel ? 1 : 0);
            }

            if (!colorPlots) return;
            if (block == null) block = new MaterialPropertyBlock();

            foreach (FarmPlot p in plots)
            {
                if (p == null || p.Model == null) continue;
                Renderer r = p.GetComponentInChildren<Renderer>();
                if (r == null) continue;

                Color c = LockedColor;
                if (p.IsUnlocked)
                {
                    switch (p.Model.Phase)
                    {
                        case PlotPhase.Growing: c = GrowingColor; break;
                        case PlotPhase.Ready: c = ReadyColor; break;
                        default: c = EmptyColor; break;
                    }
                }
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", c);
                block.SetColor("_Color", c);
                r.SetPropertyBlock(block);
            }
        }

        // 글자를 약 1.3배로 키운다(끝나면 원래 크기로 되돌림)
        const int FontSize = 16;

        void OnGUI()
        {
            int oldLabel = GUI.skin.label.fontSize, oldButton = GUI.skin.button.fontSize, oldBox = GUI.skin.box.fontSize;
            GUI.skin.label.fontSize = FontSize;
            GUI.skin.button.fontSize = FontSize;
            GUI.skin.box.fontSize = FontSize;
            try { DrawGUI(); }
            finally
            {
                GUI.skin.label.fontSize = oldLabel;
                GUI.skin.button.fontSize = oldButton;
                GUI.skin.box.fontSize = oldBox;
            }
        }

        // PlayerController는 다른 어셈블리에 있어서 직접 참조할 수 없으므로 리플렉션으로 날기 모드를 다룬다
        Component playerComp;
        MethodInfo setFlyMethod;
        PropertyInfo isFlyingProp;

        bool FindPlayerFly()
        {
            if (playerComp != null && setFlyMethod != null) return true;
            foreach (MonoBehaviour mb in FindObjectsByType<MonoBehaviour>())
            {
                if (mb == null || mb.GetType().Name != "PlayerController") continue;
                setFlyMethod = mb.GetType().GetMethod("SetFlyMode", new[] { typeof(bool) });
                isFlyingProp = mb.GetType().GetProperty("IsFlying");
                if (setFlyMethod == null) return false;
                playerComp = mb;
                return true;
            }
            return false;
        }

        void DrawGUI()
        {
            // F1 키로 패널 켜기/끄기 (IMGUI 이벤트를 쓰므로 입력 시스템 종류와 상관없이 동작)
            Event e = Event.current;
            if (e != null && e.type == EventType.KeyDown && e.keyCode == KeyCode.F1)
            {
                showPanel = !showPanel;
                e.Use();
            }

            // 안내 문구: 오른쪽 위에 항상 표시, 패널 상태에 따라 문구가 바뀐다
            var hintStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperRight, fontSize = FontSize };
            GUI.Label(new Rect(Screen.width - 360, 6, 350, 28),
                      showPanel ? "F1 패널 비활성화" : "F1 패널 활성화", hintStyle);

            if (!showPanel)
            {
                panelVisible = false;
                return;
            }

            EconomyHub hub = EconomyHub.Instance;
            if (hub == null)
            {
                panelVisible = false;
                GUI.Label(new Rect(Screen.width - 410, 36, 400, 28), "EconomyHub가 씬에 없습니다", hintStyle);
                return;
            }

            panelRect = new Rect(Screen.width - 450, 36, 440, 330);
            panelVisible = true;
            GUILayout.BeginArea(panelRect, GUI.skin.box);
            GUILayout.Label("농장 시험 패널 (임시)");
            GUILayout.Label("코인 " + hub.Wallet.Coins + " / 당근 " + hub.Carrots.Total
                            + " / 씨앗 " + hub.Inventory.CountOf(seedItemId)
                            + " (황금 " + hub.Inventory.CountOf(ItemIds.Seed("golden")) + ")"
                            + " / 지대 단계 " + hub.Zone.Stage);
            GUILayout.Label("열린 밭 " + hub.Field.UnlockedNormalPlots + "칸 (지금 상한 " + hub.Field.NormalPlotCap + ")");

            GUILayout.Space(6);
            if (GUILayout.Button("코인 +1000")) { hub.Wallet.Add(1000); message = "코인 +1000"; }

            GUILayout.Space(6);
            if (GUILayout.Button("성장 +30초 (빨리 감기)")) { hub.Field.Tick(30f); message = "성장 +30초"; }

            GUILayout.Space(6);
            if (FindPlayerFly())
            {
                bool flying = isFlyingProp != null && (bool)isFlyingProp.GetValue(playerComp, null);
                if (GUILayout.Button("자동날기: " + (flying ? "ON (누르면 끔)" : "OFF (누르면 켬)")))
                {
                    setFlyMethod.Invoke(playerComp, new object[] { !flying });
                    message = "자동날기 " + (!flying ? "ON" : "OFF");
                }
            }
            else GUILayout.Label("PlayerController(SetFlyMode)를 찾지 못했습니다");

            GUILayout.Space(6);
            if (GUILayout.Button("75m 도달 처리")) { hub.Zone.NotifyHeight(75f); message = "지대 단계 " + hub.Zone.Stage; }
            if (GUILayout.Button("150m 도달 처리")) { hub.Zone.NotifyHeight(150f); message = "지대 단계 " + hub.Zone.Stage; }

            GUILayout.Space(6);
            GUILayout.Label(message);
            GUILayout.EndArea();
        }
    }
}
