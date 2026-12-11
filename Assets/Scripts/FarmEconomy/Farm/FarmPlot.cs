using System.Collections.Generic;
using UnityEngine;

namespace HopUp.FarmEconomy
{
    public sealed class FarmPlot : MonoBehaviour
    {
        static readonly List<FarmPlot> Registry = new List<FarmPlot>();

        [SerializeField] int plotIndex;
        [Header("상태별 비주얼(없으면 비워도 됨)")]
        [SerializeField] GameObject lockedVisual;
        [SerializeField] GameObject emptyVisual;
        [SerializeField] GameObject growingVisual;
        [SerializeField] GameObject readyVisual;
        [Tooltip("자라는 동안 성장 절반 전 0.4, 이후 0.7로 스케일이 바뀔 오브젝트(선택)")]
        [SerializeField] Transform growScaleTarget;
        [Tooltip("다 자란 모습을 작물별로 다르게: readyVisual 안의 작물별 모델(cropId: normal/fast/golden). 맞는 게 없으면 첫 번째. 비워 두면 readyVisual 그대로")]
        [SerializeField] CropVisual[] readyByCrop;
        [Tooltip("새싹을 작물별로 다르게: growingVisual 안의 작물별 모델. 규칙은 readyByCrop과 같다")]
        [SerializeField] CropVisual[] growingByCrop;

        [System.Serializable]
        public struct CropVisual
        {
            public string cropId;
            public GameObject visual;
            public CropVisual(string cropId, GameObject visual) { this.cropId = cropId; this.visual = visual; }
        }

        EconomyHub hub;
        bool bound;

        public int PlotIndex { get { return plotIndex; } }
        public PlotModel Model { get; private set; }
        public bool IsUnlocked { get { return bound && hub.Field.IsUnlocked(Model); } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Registry.Clear(); }

        void OnEnable()
        {
            Registry.Add(this);
            TryBind();
        }

        void Start() { TryBind(); }

        void OnDisable()
        {
            Registry.Remove(this);
            Unbind();
        }

        void TryBind()
        {
            if (bound) return;
            hub = EconomyHub.Instance;
            if (hub == null || hub.Field == null) return;
            Model = hub.Field.GetPlot(plotIndex);
            if (Model == null)
            {
                Debug.LogWarning("[FarmPlot] plotIndex " + plotIndex + "에 해당하는 칸이 없습니다(총 " + hub.Field.PlotCount + "칸): " + name, this);
                return;
            }
            hub.Field.PlotChanged += OnPlotChanged;
            hub.Field.LayoutChanged += Refresh;
            bound = true;
            Refresh();
        }

        void Unbind()
        {
            if (!bound) return;
            hub.Field.PlotChanged -= OnPlotChanged;
            hub.Field.LayoutChanged -= Refresh;
            bound = false;
        }

        void OnPlotChanged(PlotModel changed)
        {
            if (changed == Model) Refresh();
        }

        void Refresh()
        {
            if (!bound) return;
            bool unlocked = hub.Field.IsUnlocked(Model);
            SetActive(lockedVisual, !unlocked);
            SetActive(emptyVisual, unlocked && Model.Phase == PlotPhase.Empty);
            SetActive(growingVisual, unlocked && Model.Phase == PlotPhase.Growing);
            SetActive(readyVisual, unlocked && Model.Phase == PlotPhase.Ready);
            if (Model.Phase == PlotPhase.Ready) ShowCropVisual(readyByCrop, Model.CropId);
            if (Model.Phase == PlotPhase.Growing) ShowCropVisual(growingByCrop, Model.CropId);
            if (growScaleTarget != null && Model.Phase != PlotPhase.Growing)
                growScaleTarget.localScale = Vector3.one * (Model.Phase == PlotPhase.Ready ? 1f : 0.2f);
        }

        void Update()
        {
            if (!bound || growScaleTarget == null || Model.Phase != PlotPhase.Growing) return;
            // 성장 절반 전은 새싹, 이후는 중간 크기. 다 자란 모습은 Refresh가 readyVisual로 바꾼다
            growScaleTarget.localScale = Vector3.one * (Model.Progress01 < 0.5f ? 0.4f : 0.7f);
        }

        /// <summary>cropId와 같은 항목의 순번. 없으면 0(첫 번째), 목록이 비면 -1.</summary>
        public static int PickCropVisual(CropVisual[] list, string cropId)
        {
            if (list == null || list.Length == 0) return -1;
            for (int i = 0; i < list.Length; i++)
                if (list[i].cropId == cropId) return i;
            return 0;
        }

        static void ShowCropVisual(CropVisual[] list, string cropId)
        {
            int pick = PickCropVisual(list, cropId);
            for (int i = 0; list != null && i < list.Length; i++)
                SetActive(list[i].visual, i == pick);
        }

        static void SetActive(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }

        // ───────── 플레이어 상호작용 창구 ─────────

        public PlantResult TryPlant(string seedItemId)
        {
            if (!bound) return PlantResult.NoSuchPlot;
            return hub.Field.TryPlantFromInventory(plotIndex, seedItemId);
        }

        public HarvestResult TryHarvest()
        {
            if (!bound) return HarvestResult.NoSuchPlot;
            return hub.Field.HarvestToStock(plotIndex);
        }

        /// <summary>물주기가 사용할 창구.</summary>
        public WaterResult TryWater()
        {
            if (!bound) return WaterResult.NoSuchPlot;
            return hub.Field.TryWater(plotIndex);
        }

        /// <summary>plotIndex로 씬의 밭 칸을 찾는다(농사 봇이 이동 목표를 잡을 때 사용). 없으면 null.</summary>
        public static FarmPlot Find(int index)
        {
            return Registry.Find(p => p.plotIndex == index);
        }

        /// <summary>from에서 maxDistance(기본 1.5m, 흐름도 기준) 안의 가장 가까운 열린 밭 칸. 없으면 null.</summary>
        public static FarmPlot FindNearest(Vector3 from, float maxDistance = 1.5f)
        {
            FarmPlot best = null;
            float bestSqr = maxDistance * maxDistance;
            for (int i = 0; i < Registry.Count; i++)
            {
                FarmPlot p = Registry[i];
                if (!p.IsUnlocked) continue;
                float sqr = (p.transform.position - from).sqrMagnitude;
                if (sqr <= bestSqr) { bestSqr = sqr; best = p; }
            }
            return best;
        }
    }
}
