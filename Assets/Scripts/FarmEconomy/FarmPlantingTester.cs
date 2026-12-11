using System.Collections.Generic;
using UnityEngine;

namespace HopUp.FarmEconomy
{
    /// <summary>
    /// 임시 시험용. 플레이어 입력 코드 없이 밭(심기·수확·물주기), 상점(칸·밭 구매), 판매를 눈으로 확인하는 패널.
    /// 패널은 인스펙터의 'Show Panel' 체크박스로 켜고 끈다(재생 중에도 가능, 마지막 선택은 다음 재생에도 기억).
    /// 밭 칸 색: 회색=잠김, 갈색=빈 밭, 연두=성장 중, 주황=수확 가능.
    /// 확인이 끝나면 이 파일을 삭제해도 된다.
    /// </summary>
    public sealed class FarmPlantingTester : MonoBehaviour
    {
        const string PrefKey = "HopUp.FarmTester.ShowPanel";

        [Header("시험 패널")]
        [Tooltip("체크하면 화면에 시험 패널이 보인다. 재생 중에도 여기서 켜고 끌 수 있다.")]
        [SerializeField] bool showPanel = true;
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
        int selected;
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

        void OnGUI()
        {
            if (!showPanel)
            {
                panelVisible = false;
                return;
            }

            EconomyHub hub = EconomyHub.Instance;
            if (hub == null)
            {
                panelVisible = false;
                GUI.Label(new Rect(10, 10, 500, 24), "EconomyHub가 씬에 없습니다");
                return;
            }

            panelRect = new Rect(10, 10, 380, 640);
            panelVisible = true;
            GUILayout.BeginArea(panelRect, GUI.skin.box);
            GUILayout.Label("농장 시험 패널 (임시)");
            GUILayout.Label("코인 " + hub.Wallet.Coins + " / 당근 " + hub.Carrots.Total
                            + " / 씨앗 " + hub.Inventory.CountOf(seedItemId)
                            + " (황금 " + hub.Inventory.CountOf(ItemIds.Seed("golden")) + ")"
                            + " / 지대 단계 " + hub.Zone.Stage);
            GUILayout.Label("열린 밭 " + hub.Field.UnlockedNormalPlots + "칸 (지금 상한 " + hub.Field.NormalPlotCap + ")");

            GUILayout.Space(6);
            if (GUILayout.Button("씨앗 3개 받기")) message = "씨앗 " + hub.Inventory.TryAdd(seedItemId, 3) + "개 받음";
            if (GUILayout.Button("황금 씨앗 3개 받기")) message = "황금 씨앗 " + hub.Inventory.TryAdd(ItemIds.Seed("golden"), 3) + "개 받음 (0개면 인벤토리 칸 부족)";
            if (GUILayout.Button("인벤토리 칸 1개 구매"))
            {
                PurchaseResult slotRes = hub.Shop.TryPurchase(hub.Shop.Find(ShopService.SlotItemId), 1);
                message = "칸 구매: " + slotRes.Status + " (" + slotRes.CoinsSpent + "코인)";
            }
            if (GUILayout.Button("코인 +100")) { hub.Wallet.Add(100); message = "코인 +100"; }

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("-", GUILayout.Width(40))) selected = Mathf.Max(0, selected - 1);
            GUILayout.Label("선택한 칸 번호: " + selected, GUILayout.Width(150));
            if (GUILayout.Button("+", GUILayout.Width(40))) selected = Mathf.Min(hub.Field.PlotCount - 1, selected + 1);
            GUILayout.EndHorizontal();

            PlotModel plot = hub.Field.GetPlot(selected);
            if (plot != null)
            {
                string state = hub.Field.IsUnlocked(plot) ? plot.Phase.ToString() : "잠김";
                GUILayout.Label("상태: " + state + " / 진행 " + Mathf.RoundToInt(plot.Progress01 * 100f) + "%"
                                + (plot.Watered ? " / 물 줌" : ""));
            }

            if (GUILayout.Button("심기"))
            {
                string seed = (plot != null && plot.Kind.ToString() == "Golden") ? ItemIds.Seed("golden") : seedItemId;
                message = "심기: " + hub.Field.TryPlantFromInventory(selected, seed);
            }
            if (GUILayout.Button("물주기")) message = "물주기: " + hub.Field.TryWater(selected);
            if (GUILayout.Button("수확")) message = "수확: " + hub.Field.HarvestToStock(selected);
            if (GUILayout.Button("성장 +30초 (빨리 감기)")) { hub.Field.Tick(30f); message = "성장 +30초"; }

            GUILayout.Space(6);
            if (GUILayout.Button("당근 전부 판매")) message = "판매로 " + hub.Sales.SellAll() + "코인";
            if (GUILayout.Button("밭 1칸 구매"))
            {
                PurchaseResult res = hub.Shop.TryPurchase(hub.Shop.Find(ShopService.PlotItemId), 1);
                message = "밭 확장: " + res.Status + " (" + res.CoinsSpent + "코인)";
            }

            GUILayout.Space(6);
            if (GUILayout.Button("75m 도달 처리")) { hub.Zone.NotifyHeight(75f); message = "지대 단계 " + hub.Zone.Stage; }
            if (GUILayout.Button("150m 도달 처리")) { hub.Zone.NotifyHeight(150f); message = "지대 단계 " + hub.Zone.Stage; }

            GUILayout.Space(6);
            GUILayout.Label(message);
            GUILayout.EndArea();
        }
    }
}
