using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace HopUp.FarmEconomy
{
    /// <summary>
    /// 씬에 놓는 농사 봇 한 대(AI-01~03 상태 머신). 데이터는 EconomyHub.Bots.Get(botIndex)가 가진다.
    /// 최대 봇 수(shop.maxBots, 지금 2)만큼 배치하고 botIndex를 0부터 맞춘다. 보유하지 않은 번호의 봇은 렌더러·콜라이더를 끄고(안 보이고 부딪히지 않음) 쉰다.
    /// 상태: 대기 → (예약) → 이동 → 심기/수확 → 대기. 다음 할 일은 대기에서만 고른다.
    /// 이동·작업에 실패한 칸은 failCooldown초 동안 그 봇이 다시 고르지 않는다.
    /// 씨앗 넣기·빼기와 당근 받기는 인벤토리 창의 BotListUI가 FarmBotService로 직접 한다(월드에서 봇을 직접 만지지 않음).
    /// 이동: 출발 위치에 NavMesh가 있으면 NavMeshAgent로 장애물을 돌아가고(Tools/Hop-Up/Bake Bot NavMesh), 없으면 직선 이동.
    /// </summary>
    public sealed class FarmBot : MonoBehaviour
    {
        public enum State { Idle, Moving, Planting, Harvesting }

        // 칸 index → 예약한 봇. 여러 봇이 같은 칸으로 몰리지 않게 한다
        static readonly Dictionary<int, FarmBot> Reserved = new Dictionary<int, FarmBot>();

        [SerializeField] int botIndex;
        [Tooltip("머리 위 문구(선택). \"씨앗 없음\" / \"당근 N\"·\"당근 가득\" / \"길 막힘\". 늘 카메라를 향한다")]
        [SerializeField] TextMesh statusLabel;
        [SerializeField] bool showStateInLabel;
        [Tooltip("모델의 Animator(선택). Controller에 idle / walk / interact-right 상태가 있어야 한다. 비우면 애니메이션 없이 동작")]
        [SerializeField] Animator animator;

        [Header("동작 (프로토타입 임시값)")]
        [SerializeField] float moveSpeed = 2f;
        [SerializeField] float workSeconds = 1f;
        [SerializeField] float thinkInterval = 0.5f;
        [Tooltip("이동 제한 시간의 최소값(초). 실제 제한은 max(이 값, 경로 길이 / 속도 × moveTimeoutFactor)")]
        [SerializeField] float moveTimeout = 10f;
        [Tooltip("예상 이동 시간의 몇 배까지 기다릴지. 다른 봇을 비켜 가는 시간 등을 감안")]
        [SerializeField] float moveTimeoutFactor = 2f;
        [SerializeField] float arriveDistance = 0.2f;
        [Tooltip("이동·작업에 실패한 칸을 이 봇이 다시 고르지 않는 시간(초)")]
        [SerializeField] float failCooldown = 5f;

        EconomyHub hub;
        BotModel model;
        NavMeshAgent agent;  // null이면 직선 이동(NavMesh 없는 씬·PlayMode 테스트)
        NavMeshPath pathBuffer;  // 필드 초기화로 만들면 Unity가 막음(생성자 호출 금지) → SetupAgent에서
        int target = -1;
        float moveLimit;  // 이번 이동의 제한 시간. 목표를 정할 때 경로 길이로 계산
        // 칸 index → 다시 고를 수 있는 Time.time. 봇별 기록이라 다른 봇은 그 칸을 고를 수 있다
        readonly Dictionary<int, float> failedUntil = new Dictionary<int, float>();
        bool harvestJob;
        Renderer[] renderers;
        Collider[] colliders;
        bool shown = true;  // 씬에 놓인 그대로(보임)에서 시작
        float timer;
        string playingClip;

        public int BotIndex { get { return botIndex; } }
        public State Current { get; private set; }
        /// <summary>마지막 판단에서 할 일은 있었지만 모두 길이 막혀 못 간 경우.</summary>
        public bool Blocked { get; private set; }
        public BotModel Model { get { return model; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Reserved.Clear();
        }

        void OnDisable() { EnterIdle(); }

        void Start()
        {
            hub = EconomyHub.Instance;
            if (hub == null || hub.Bots == null)
            {
                Debug.LogWarning("[FarmBot] EconomyHub가 없어 봇이 동작하지 않습니다: " + name, this);
                enabled = false;
                return;
            }
            hub.Field.PlotChanged += OnPlotChanged;
            hub.Field.LayoutChanged += Recheck;
            hub.Bots.BotChanged += OnBotChanged;
            SetupAgent();
        }

        // 프리팹·씬마다 붙이지 않도록 런타임에 붙인다. NavMesh 없이 AddComponent하면 에러 로그가 나서 먼저 확인
        void SetupAgent()
        {
            NavMeshHit hit;
            if (!NavMesh.SamplePosition(transform.position, out hit, 2f, NavMesh.AllAreas)) return;
            agent = GetComponent<NavMeshAgent>();
            if (agent == null)
            {
                float pivotHeight = transform.position.y - hit.position.y;  // 붙이는 순간 바닥으로 붙으므로 먼저 잰다
                agent = gameObject.AddComponent<NavMeshAgent>();
                agent.baseOffset = pivotHeight;  // 피벗 높이 유지(캡슐은 중심이 피벗)
            }
            pathBuffer = new NavMeshPath();
            agent.speed = moveSpeed;
            agent.stoppingDistance = arriveDistance * 0.5f;  // 도착 판정(remainingDistance <= arriveDistance)보다 안쪽에서 멈추게
            agent.autoBraking = true;
        }

        // 오브젝트 자체를 끄면 이 스크립트도 멈춰 구매를 못 알아채므로, 보이는 것·부딪히는 것만 끈다
        void SetShown(bool on)
        {
            shown = on;
            if (renderers == null) { renderers = GetComponentsInChildren<Renderer>(true); colliders = GetComponentsInChildren<Collider>(true); }
            foreach (Renderer r in renderers) r.enabled = on;
            foreach (Collider c in colliders) c.enabled = on;
        }

        bool AgentReady { get { return agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh; } }

        void OnDestroy()
        {
            if (hub == null || hub.Bots == null) return;
            hub.Field.PlotChanged -= OnPlotChanged;
            hub.Field.LayoutChanged -= Recheck;
            hub.Bots.BotChanged -= OnBotChanged;
        }

        void Update()
        {
            model = hub.Bots.Get(botIndex);  // 구매·불러오기로 보유 여부가 바뀔 수 있음
            if (shown != (model != null)) SetShown(model != null);
            if (model == null && Current != State.Idle) EnterIdle();  // 에이전트를 끄기 전에 경로를 지운다
            // 보유하지 않은 봇(보이지 않음)이 다른 봇의 회피 대상이 되지 않게 끈다
            if (agent != null && agent.enabled != (model != null)) agent.enabled = model != null;
            if (model == null)
            {
                UpdateLabel();
                return;
            }

            timer += Time.deltaTime;
            switch (Current)
            {
                case State.Idle:
                    if (timer >= thinkInterval) Think();
                    break;
                case State.Moving:
                    MoveStep();
                    break;
                case State.Planting:
                case State.Harvesting:
                    if (timer >= workSeconds) DoWork();
                    break;
            }
            UpdateAnim();
            UpdateLabel();
        }

        // 상태가 바뀔 때만 전환한다. 매 프레임 CrossFade하면 클립이 처음으로 계속 되감긴다
        void UpdateAnim()
        {
            if (animator == null) return;
            string clip = Current == State.Moving ? "walk" : Current == State.Idle ? "idle" : "interact-right";
            if (clip == playingClip) return;
            playingClip = clip;
            animator.CrossFade(clip, 0.15f);
        }

        // ───────── 상태 머신 ─────────

        // T1(예약 성공 → 이동) / T7(할 일 없음 → 대기 유지). 수확을 심기보다 먼저 본다
        void Think()
        {
            timer = 0f;
            Blocked = false;
            if (TryReserve(true)) return;
            if (model.SeedCount > 0) TryReserve(false);
        }

        bool TryReserve(bool harvest)
        {
            bool sawUnreachable = false;
            int best = -1;
            float bestSqr = float.MaxValue;
            foreach (PlotModel p in hub.Field.AllPlots)
            {
                if (!IsTarget(p, harvest) || Reserved.ContainsKey(p.Index)) continue;
                float until;
                if (failedUntil.TryGetValue(p.Index, out until) && until > Time.time) continue;
                FarmPlot view = FarmPlot.Find(p.Index);
                if (view == null) continue;
                float sqr = (view.transform.position - transform.position).sqrMagnitude;
                // 길이 막힌 칸(발판에 둘러싸임 등)은 건너뛴다. 안 그러면 0.5초마다 예약→포기를 반복함
                if (sqr >= bestSqr) continue;
                if (Reachable(view.transform.position)) { bestSqr = sqr; best = p.Index; }
                else sawUnreachable = true;
            }
            if (best < 0)
            {
                if (sawUnreachable) Blocked = true;  // 할 일은 있는데 갈 길이 없음 → 머리 위에 "길 막힘"
                return false;
            }

            Reserved[best] = this;
            Blocked = false;  // 수확 칸이 막혔어도 심으러 갈 곳은 찾았으면 "길 막힘"이 아니다
            target = best;
            harvestJob = harvest;
            Current = State.Moving;
            timer = 0f;
            Vector3 plotPos = FarmPlot.Find(best).transform.position;
            moveLimit = Mathf.Max(moveTimeout, PathLength(plotPos) / moveSpeed * moveTimeoutFactor);
            if (AgentReady) agent.SetDestination(NavGoal(plotPos));
            return true;
        }

        // 돌아가는 길까지 포함한 거리. 먼 밭이 늘 시간 초과로 실패하지 않게 제한 시간을 여기에 맞춘다
        float PathLength(Vector3 plotPos)
        {
            if (AgentReady && NavMesh.CalculatePath(agent.nextPosition, NavGoal(plotPos), agent.areaMask, pathBuffer))
            {
                float len = 0f;
                Vector3[] c = pathBuffer.corners;
                for (int i = 1; i < c.Length; i++) len += Vector3.Distance(c[i - 1], c[i]);
                return len;
            }
            plotPos.y = transform.position.y;  // 직선 이동은 수평으로만 움직임
            return Vector3.Distance(transform.position, plotPos);
        }

        bool Reachable(Vector3 plotPos)
        {
            if (!AgentReady) return true;  // 직선 이동은 경로 검사 없음
            return NavMesh.CalculatePath(agent.nextPosition, NavGoal(plotPos), agent.areaMask, pathBuffer)
                && pathBuffer.status == NavMeshPathStatus.PathComplete;
        }

        // 밭 중심이 NavMesh 위에 딱 있지 않을 수 있어(밭 상자 윗면·높이 차) 가장 가까운 NavMesh 점으로 옮긴다
        Vector3 NavGoal(Vector3 plotPos)
        {
            NavMeshHit hit;
            return NavMesh.SamplePosition(plotPos, out hit, 1f, agent.areaMask) ? hit.position : plotPos;
        }

        // 지대 밭·잠긴 칸은 봇 대상이 아니다
        bool IsTarget(PlotModel p, bool harvest)
        {
            return p != null
                && p.Kind == PlotKind.Normal
                && hub.Field.IsUnlocked(p)
                && p.Phase == (harvest ? PlotPhase.Ready : PlotPhase.Empty)
                && (!harvest || BotMayHarvest(p));
        }

        // 플레이어가 심은 봇 금지 작물(황금 당근)은 수확 대상이 아니다. FarmField.TryHarvest(byBot)와 같은 규칙.
        // 당근이 상한(30)을 넘게 되면 수확하지 않는다(불러온 옛 세이브가 30을 넘어도 지우지 않고 받아 갈 때까지 멈춤)
        bool BotMayHarvest(PlotModel p)
        {
            CropDef crop = hub.Config.FindCrop(p.CropId);
            return crop != null && crop.botAllowed && model.CanHold(crop.harvestAmount);
        }

        // T2/T3(도착) / T6(칸이 사라짐·시간 초과)
        void MoveStep()
        {
            FarmPlot view = FarmPlot.Find(target);
            if (view == null) { EnterIdle(); return; }
            if (timer > moveLimit) { EnterIdle(true); return; }

            if (AgentReady)
            {
                if (agent.pathPending) return;
                // 가는 중에 발판이 길을 막으면(carving) 경로가 끊긴다 → 포기하고 다음 판단에서 다른 칸을 고름
                if (agent.pathStatus != NavMeshPathStatus.PathComplete) { EnterIdle(true); return; }
                if (agent.remainingDistance > arriveDistance) return;
                agent.ResetPath();  // 작업하는 동안 미끄러지지 않게
            }
            else
            {
                Vector3 goal = view.transform.position;
                goal.y = transform.position.y;
                transform.position = Vector3.MoveTowards(transform.position, goal, moveSpeed * Time.deltaTime);
                if ((goal - transform.position).sqrMagnitude > arriveDistance * arriveDistance) return;
            }

            Current = harvestJob ? State.Harvesting : State.Planting;
            timer = 0f;
        }

        // T4/T5. 실패(플레이어가 먼저 건드림 등)하면 아무것도 바꾸지 않고 대기로
        void DoWork()
        {
            bool ok = false;
            if (harvestJob)
            {
                string cropId;
                int amount;
                ok = hub.Field.TryHarvest(target, true, out cropId, out amount) == HarvestResult.Ok;
                if (ok) hub.Bots.AddHarvest(model, cropId, amount);
            }
            else if (model.SeedCount > 0 && hub.Field.TryPlant(target, model.SeedCropId, true) == PlantResult.Ok)
            {
                ok = true;
                hub.Bots.ConsumeSeed(model);
            }
            EnterIdle(!ok);
        }

        // 예약 해제는 여기 한 곳. 작업 끝·포기·비활성화가 모두 이곳을 지난다.
        // failed: 이 봇이 못 간/못 한 칸이라 failCooldown 동안 다시 고르지 않는다(같은 칸에 매달리는 반복 방지)
        void EnterIdle(bool failed = false)
        {
            if (failed && target >= 0) failedUntil[target] = Time.time + failCooldown;
            FarmBot owner;
            if (target >= 0 && Reserved.TryGetValue(target, out owner) && owner == this)
                Reserved.Remove(target);
            target = -1;
            Current = State.Idle;
            timer = 0f;
            if (AgentReady) agent.ResetPath();
        }

        void OnPlotChanged(PlotModel changed) { Recheck(); }

        void OnBotChanged(BotModel changed)
        {
            if (changed == model) Recheck();
        }

        // 대기 중이면 다음 프레임에 재판단(이벤트 안에서 바로 예약하지 않음: TryPlant 안에서 불리는 재진입 방지).
        // 이동 중이면 목표 칸이 아직 유효한지 확인(T6). 불러오기는 PlotChanged 없이 LayoutChanged만 오므로 둘 다 듣는다
        void Recheck()
        {
            if (Current == State.Idle) timer = thinkInterval;
            // 심으러 가는 중에 씨앗이 모두 빠지면 칸 탓이 아니므로 실패 표시 없이 대기로
            else if (!harvestJob && model != null && model.SeedCount == 0) EnterIdle();
            else if (Current == State.Moving && !IsTarget(hub.Field.GetPlot(target), harvestJob)) EnterIdle();
        }

        void UpdateLabel()
        {
            if (statusLabel == null) return;
            string text = string.Empty;
            if (model != null)
            {
                if (model.SeedCount == 0) text = "씨앗 없음";
                if (model.Carrots.Total >= BotModel.MaxCarrots) text = Line(text, "당근 가득");
                else if (model.Carrots.Total > 0) text = Line(text, "당근 " + model.Carrots.Total);
                if (Blocked) text = Line(text, "길 막힘");
                if (showStateInLabel) text = Line(Current.ToString(), text);
            }
            if (statusLabel.text != text) statusLabel.text = text;
        }

        // 카메라가 움직인 뒤에 돌려야 떨리지 않는다. TextMesh는 카메라와 같은 방향을 볼 때 바로 읽힌다
        void LateUpdate()
        {
            if (statusLabel == null || statusLabel.text.Length == 0) return;
            Camera cam = Camera.main;
            if (cam != null) statusLabel.transform.rotation = cam.transform.rotation;
        }

        static string Line(string a, string b)
        {
            return a.Length == 0 ? b : b.Length == 0 ? a : a + "\n" + b;
        }

        // ───────── 봇 한 대 기준 창구(아래 디버그 메뉴와 PlayMode 테스트가 씀. 게임 UI는 FarmBotService를 직접 부름) ─────────

        public SeedInsertResult InsertSeeds(string seedItemId, int heldCount)
        {
            return hub != null ? hub.Bots.InsertSeeds(botIndex, seedItemId, heldCount) : SeedInsertResult.NoSuchBot;
        }

        public int CollectCarrots()
        {
            return hub != null ? hub.Bots.CollectCarrots(botIndex) : 0;
        }

        /// <summary>봇 상태 문구. 예: "씨앗 12/30 당근 · 당근 8/30".</summary>
        public string Describe()
        {
            return hub != null ? hub.Bots.Describe(botIndex) : string.Empty;
        }

        // ───────── 개발용 컨텍스트 메뉴(플레이 중 인스펙터 ⋮ 메뉴). 상점·인벤토리 창 없이 씬에서 확인용 ─────────

        [ContextMenu("Debug: 이 봇 보유하기")]
        void DebugOwn()
        {
            if (hub != null) hub.Shop.RestoreBots(Mathf.Max(hub.Shop.BotsOwned, botIndex + 1));
        }

        [ContextMenu("Debug: 일반 씨앗 10개 넣기")]
        void DebugInsertNormal() { DebugInsert("seed_normal"); }

        [ContextMenu("Debug: 빠른 씨앗 10개 넣기")]
        void DebugInsertFast() { DebugInsert("seed_fast"); }

        void DebugInsert(string seedItemId)
        {
            if (hub == null) return;
            hub.Inventory.TryAdd(seedItemId, 10);
            Debug.Log("[FarmBot " + botIndex + "] " + InsertSeeds(seedItemId, 10) + " → " + Describe(), this);
        }

        [ContextMenu("Debug: 당근 수령")]
        void DebugCollect()
        {
            if (hub == null) return;
            int n = CollectCarrots();
            Debug.Log("[FarmBot " + botIndex + "] 당근 " + n + "개 수령, 창고 합계 " + hub.Carrots.Total, this);
        }

        [ContextMenu("Debug: 밭 전부 다 자라게")]
        void DebugRipenAll()
        {
            if (hub != null) hub.Field.Tick(100000f);
        }
    }
}
