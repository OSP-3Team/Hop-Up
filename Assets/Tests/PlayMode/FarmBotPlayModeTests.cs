using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace HopUp.FarmEconomy.Tests
{
    /// <summary>PlayMode 테스트(Test Runner > PlayMode). 씬 없이 EconomyHub·밭 4칸·봇을 코드로 만들어 상태 머신을 돌린다.</summary>
    public class FarmBotPlayModeTests
    {
        EconomyHub hub;
        readonly System.Collections.Generic.List<GameObject> spawned = new System.Collections.Generic.List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 4f;
            var hubGo = new GameObject("EconomyHub");
            spawned.Add(hubGo);
            hub = hubGo.AddComponent<EconomyHub>();
            hub.Inventory.TryExpandSlots(1);  // 테스트용 인벤토리는 1칸이고 시작 씨앗이 차지함 → 당근 자리 추가 (UI-04 당근 아이템화)
            Assert.AreEqual(4, hub.Field.UnlockedNormalPlots, "이 테스트들은 시작 열린 칸 4개를 전제한다(farm.startPlotCount)");
            for (int i = 0; i < 4; i++)
                Spawn<FarmPlot>("Plot" + i, new Vector3(i * 2f, 0f, 0f), "{\"plotIndex\":" + i + "}");
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (navMesh.valid) navMesh.Remove();  // 다음 테스트는 NavMesh 없이(직선 이동) 돌아야 함
            navMesh = default;
            // 즉시 파괴: 지연 파괴면 다음 테스트의 EconomyHub가 남은 Instance를 보고 스스로 사라짐
            foreach (GameObject go in spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            spawned.Clear();
        }

        // 비활성 상태로 만들어 직렬화 필드(plotIndex/botIndex)를 먼저 채운 뒤 켠다(OnEnable 전에 번호가 정해져야 함)
        T Spawn<T>(string name, Vector3 pos, string json) where T : MonoBehaviour
        {
            var go = new GameObject(name);
            spawned.Add(go);
            go.SetActive(false);
            go.transform.position = pos;
            T c = go.AddComponent<T>();
            JsonUtility.FromJsonOverwrite(json, c);
            go.SetActive(true);
            return c;
        }

        FarmBot SpawnBot(int index, Vector3 pos)
        {
            hub.Shop.RestoreBots(Math.Max(hub.Shop.BotsOwned, index + 1));
            return Spawn<FarmBot>("Bot" + index, pos, "{\"botIndex\":" + index + "}");
        }

        static IEnumerator WaitUntil(Func<bool> done, float seconds = 30f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(done(), "시간 안에 조건을 만족하지 못함");
        }

        PlotModel Plot(int i) { return hub.Field.GetPlot(i); }

        [UnityTest]
        public IEnumerator Bot_PlantsAllPlots_ThenHarvestsWithoutSeeds()
        {
            FarmBot bot = SpawnBot(0, new Vector3(-2f, 0f, 3f));
            yield return null;
            hub.Inventory.TryAdd("seed_normal", 4);
            Assert.AreEqual(SeedInsertResult.Ok, bot.InsertSeeds("seed_normal", 4));

            yield return WaitUntil(() => Enumerable.Range(0, 4).All(i => Plot(i).Phase == PlotPhase.Growing));
            Assert.AreEqual(0, bot.Model.SeedCount);

            hub.Field.Tick(100000f);  // 전부 다 자라게
            yield return WaitUntil(() => bot.Model.Carrots.Total == 4 && bot.Current == FarmBot.State.Idle);
            Assert.IsTrue(Enumerable.Range(0, 4).All(i => Plot(i).Phase == PlotPhase.Empty), "씨앗이 없으니 다시 심지 않음");
        }

        [UnityTest]
        public IEnumerator TwoBots_OneRipePlot_OnlyOneGoes()
        {
            hub.Field.TryPlant(2, "normal", true);
            hub.Field.Tick(100000f);
            FarmBot a = SpawnBot(0, new Vector3(-2f, 0f, 3f));
            FarmBot b = SpawnBot(1, new Vector3(8f, 0f, 3f));
            yield return WaitUntil(() => a.Current != FarmBot.State.Idle || b.Current != FarmBot.State.Idle);
            yield return null;
            Assert.IsFalse(a.Current != FarmBot.State.Idle && b.Current != FarmBot.State.Idle, "두 봇이 같은 칸으로 감");

            yield return WaitUntil(() => a.Model.Carrots.Total + b.Model.Carrots.Total == 1);
            Assert.AreEqual(PlotPhase.Empty, Plot(2).Phase);
        }

        [UnityTest]
        public IEnumerator PlayerHarvestsTargetFirst_BotGivesUpUnchanged()
        {
            hub.Field.TryPlant(3, "normal", true);
            hub.Field.Tick(100000f);
            FarmBot bot = SpawnBot(0, new Vector3(-6f, 0f, 3f));  // 멀리서 출발해 이동 중에 가로챈다
            yield return WaitUntil(() => bot.Current == FarmBot.State.Moving);

            Assert.AreEqual(HarvestResult.Ok, hub.Field.HarvestToStock(3));
            Assert.AreEqual(FarmBot.State.Idle, bot.Current, "목표 칸이 바뀌면 바로 대기로");
            Assert.AreEqual(0, bot.Model.Carrots.Total);
            Assert.AreEqual(1, hub.Carrots.Count("normal"));
        }

        [UnityTest]
        public IEnumerator SeedsWithdrawnWhileMoving_BotStops_PlotNotMarkedFailed()
        {
            hub.Shop.RestoreBots(1);
            FarmBot bot = Spawn<FarmBot>("Bot0", new Vector3(-6f, 0f, 3f), "{\"botIndex\":0,\"failCooldown\":1000}");
            yield return null;
            hub.Inventory.TryAdd("seed_normal", 1);
            bot.InsertSeeds("seed_normal", 1);
            yield return WaitUntil(() => bot.Current == FarmBot.State.Moving);

            Assert.AreEqual(1, hub.Bots.WithdrawSeeds(0, 1));
            Assert.AreEqual(FarmBot.State.Idle, bot.Current, "씨앗이 없으면 바로 대기로");

            bot.InsertSeeds("seed_normal", 1);
            yield return WaitUntil(() => bot.Model.SeedCount == 0 && bot.Current == FarmBot.State.Idle);
            Assert.AreEqual(PlotPhase.Growing, Plot(0).Phase, "가장 가까운 칸0이 실패로 찍혀 건너뛰어짐");
        }

        [UnityTest]
        public IEnumerator FarPlot_BeyondMinTimeout_StillReached()
        {
            hub.Shop.RestoreBots(1);
            // 칸0까지 30m, 속도 2 → 15초. 최소 제한 10초보다 길어도 거리에 맞춘 제한 안이라 도착해야 함
            FarmBot bot = Spawn<FarmBot>("Bot0", new Vector3(-30f, 0f, 0f), "{\"botIndex\":0,\"failCooldown\":1000}");
            yield return null;
            hub.Inventory.TryAdd("seed_normal", 1);
            bot.InsertSeeds("seed_normal", 1);
            yield return WaitUntil(() => bot.Model.SeedCount == 0);
            Assert.AreEqual(PlotPhase.Growing, Plot(0).Phase, "먼 칸이 시간 초과로 실패함");
        }

        [UnityTest]
        public IEnumerator Bot_StopsHarvestingAtCarrotCap_ResumesAfterCollect()
        {
            hub.Field.TryPlant(0, "normal", true);
            hub.Field.TryPlant(1, "normal", true);
            hub.Field.Tick(100000f);
            FarmBot bot = SpawnBot(0, new Vector3(-2f, 0f, 3f));
            yield return null;
            hub.Bots.AddHarvest(bot.Model, "normal", BotModel.MaxCarrots - 1);

            yield return WaitUntil(() => bot.Model.Carrots.Total == BotModel.MaxCarrots && bot.Current == FarmBot.State.Idle);
            float end = Time.realtimeSinceStartup + 1f;  // timeScale 4 → 게임 시간 약 4초 동안 더 수확하지 않아야 함
            while (Time.realtimeSinceStartup < end)
            {
                Assert.AreEqual(FarmBot.State.Idle, bot.Current, "가득 찼는데 수확하러 감");
                yield return null;
            }
            Assert.AreEqual(1, Enumerable.Range(0, 2).Count(i => Plot(i).Phase == PlotPhase.Ready));

            bot.Model.Carrots.TryRemove("normal", BotModel.MaxCarrots);  // 받아 간 것과 같음
            yield return WaitUntil(() => bot.Model.Carrots.Total == 1);
            Assert.IsTrue(Enumerable.Range(0, 2).All(i => Plot(i).Phase == PlotPhase.Empty));
        }

        [UnityTest]
        public IEnumerator UnownedBot_HiddenAndNotSolid_UntilBought()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);  // Bot.prefab처럼 몸에 렌더러·콜라이더
            spawned.Add(go);
            go.SetActive(false);
            go.AddComponent<FarmBot>();
            go.SetActive(true);
            yield return null;
            Assert.IsFalse(go.GetComponent<Renderer>().enabled, "보유하지 않은 봇이 보임");
            Assert.IsFalse(go.GetComponent<Collider>().enabled, "보유하지 않은 봇에 부딪힘");

            hub.Shop.RestoreBots(1);
            yield return null;
            Assert.IsTrue(go.GetComponent<Renderer>().enabled);
            Assert.IsTrue(go.GetComponent<Collider>().enabled);
        }

        [UnityTest]
        public IEnumerator Bot_IgnoresLockedPlots()
        {
            FarmBot bot = SpawnBot(0, new Vector3(-2f, 0f, 3f));
            Spawn<FarmPlot>("Locked", new Vector3(-4f, 0f, 3f), "{\"plotIndex\":4}");         // 잠긴 일반 칸(봇 바로 옆)
            yield return null;
            hub.Inventory.TryAdd("seed_normal", 1);
            bot.InsertSeeds("seed_normal", 1);

            yield return WaitUntil(() => bot.Model.SeedCount == 0 && bot.Current == FarmBot.State.Idle);
            Assert.AreEqual(PlotPhase.Empty, Plot(4).Phase);
            Assert.AreEqual(1, Enumerable.Range(0, 4).Count(i => Plot(i).Phase == PlotPhase.Growing));
        }

        [UnityTest]
        public IEnumerator Bot_SkipsGoldenReadyPlot_AndStillPlants()
        {
            hub.Config.FindCrop("golden").unlockStage = 0;  // 시작 지대에서 심을 수 있게(이 hub의 설정만 바뀜)
            Assert.AreEqual(PlantResult.Ok, hub.Field.TryPlant(0, "golden", false));
            hub.Field.Tick(100000f);
            FarmBot bot = SpawnBot(0, new Vector3(-2f, 0f, 3f));  // 칸0이 가장 가깝다
            yield return null;
            hub.Inventory.TryAdd("seed_normal", 1);
            bot.InsertSeeds("seed_normal", 1);

            yield return WaitUntil(() => bot.Model.SeedCount == 0 && bot.Current == FarmBot.State.Idle);
            Assert.AreEqual(PlotPhase.Ready, Plot(0).Phase, "봇 금지 작물은 수확하지 않음");
            Assert.AreEqual(0, bot.Model.Carrots.Total);
            Assert.AreEqual(1, Enumerable.Range(1, 3).Count(i => Plot(i).Phase == PlotPhase.Growing), "황금 칸에 막히지 않고 심어야 함");
        }

        [UnityTest]
        public IEnumerator Bot_FailedPlot_NotRetriedDuringCooldown()
        {
            hub.Field.TryPlant(3, "normal", true);
            hub.Field.Tick(100000f);
            hub.Shop.RestoreBots(1);
            // 멀리서 출발 + 짧은 시간 초과 → 첫 이동이 실패한다
            FarmBot bot = Spawn<FarmBot>("Bot0", new Vector3(-20f, 0f, 3f), "{\"botIndex\":0,\"moveTimeout\":0.2,\"moveTimeoutFactor\":0.01,\"failCooldown\":1000}");
            yield return WaitUntil(() => bot.Current == FarmBot.State.Moving);
            yield return WaitUntil(() => bot.Current == FarmBot.State.Idle);

            float end = Time.realtimeSinceStartup + 2f;  // timeScale 4 → 게임 시간 약 8초(생각 주기 0.5초의 여러 배)
            while (Time.realtimeSinceStartup < end)
            {
                Assert.AreEqual(FarmBot.State.Idle, bot.Current, "실패한 칸을 쿨다운 중에 다시 고름");
                yield return null;
            }
            Assert.AreEqual(PlotPhase.Ready, Plot(3).Phase);
        }

        [UnityTest]
        public IEnumerator Bot_WalksAroundWall_ToPlant()
        {
            // 바닥(윗면 y=0)과, 출발점→칸0 직선을 막는 가로막이(x -1~7, z 1.8~2.2)
            Box("Ground", new Vector3(3f, -0.5f, 1f), new Vector3(20f, 1f, 20f));
            var wall = new Bounds(new Vector3(3f, 0.5f, 2f), new Vector3(8f, 1f, 0.4f));
            Box("Wall", wall.center, wall.size);
            BakeNavMesh();

            FarmBot bot = SpawnBot(0, new Vector3(0.5f, 1f, 4f));  // 칸0까지 직선은 z=2에서 x=0.25 → 벽 안
            yield return null;
            Assert.IsNotNull(bot.GetComponent<NavMeshAgent>(), "NavMesh 위면 에이전트로 움직여야 함");
            hub.Inventory.TryAdd("seed_normal", 1);
            bot.InsertSeeds("seed_normal", 1);

            float end = Time.realtimeSinceStartup + 30f;
            while (Plot(0).Phase != PlotPhase.Growing && Time.realtimeSinceStartup < end)
            {
                Vector3 p = bot.transform.position;
                Assert.IsFalse(p.x > wall.min.x && p.x < wall.max.x && p.z > wall.min.z && p.z < wall.max.z, "벽을 뚫고 지나감: " + p);
                yield return null;
            }
            Assert.AreEqual(PlotPhase.Growing, Plot(0).Phase, "벽을 돌아 칸0에 심어야 함");
        }

        [UnityTest]
        public IEnumerator Bot_PlantingWhileHarvestBlocked_NotShownAsBlocked()
        {
            // 칸3(x=6)을 벽 네 개로 둘러싸 갈 수 없게 하고 다 자라게 한다. 칸0~2는 비어 있고 갈 수 있다
            Box("Ground", new Vector3(3f, -0.5f, 1f), new Vector3(20f, 1f, 20f));
            Box("WallN", new Vector3(6f, 0.5f, 1.2f), new Vector3(2.8f, 1f, 0.4f));
            Box("WallS", new Vector3(6f, 0.5f, -1.2f), new Vector3(2.8f, 1f, 0.4f));
            Box("WallW", new Vector3(4.8f, 0.5f, 0f), new Vector3(0.4f, 1f, 2.8f));
            Box("WallE", new Vector3(7.2f, 0.5f, 0f), new Vector3(0.4f, 1f, 2.8f));
            BakeNavMesh();
            hub.Field.TryPlant(3, "normal", true);
            hub.Field.Tick(100000f);

            FarmBot bot = SpawnBot(0, new Vector3(-2f, 1f, 3f));
            yield return null;
            Assert.IsNotNull(bot.GetComponent<NavMeshAgent>(), "NavMesh 위면 에이전트로 움직여야 함");
            hub.Inventory.TryAdd("seed_normal", 1);
            bot.InsertSeeds("seed_normal", 1);

            yield return WaitUntil(() => bot.Current == FarmBot.State.Moving);
            Assert.IsFalse(bot.Blocked, "심으러 가는 중인데 길 막힘으로 표시됨");
            // 씨앗을 다 쓰면 남은 일은 막힌 수확뿐 → 이때는 길 막힘이 맞다
            yield return WaitUntil(() => bot.Model.SeedCount == 0 && bot.Current == FarmBot.State.Idle && bot.Blocked);
        }

        NavMeshDataInstance navMesh;

        void BakeNavMesh()
        {
            Physics.SyncTransforms();  // 방금 만든 콜라이더의 위치·크기를 굽기 전에 반영
            var sources = new System.Collections.Generic.List<NavMeshBuildSource>();
            var area = new Bounds(new Vector3(3f, 0f, 1f), new Vector3(22f, 6f, 22f));
            NavMeshBuilder.CollectSources(area, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, false,
                new System.Collections.Generic.List<NavMeshBuildMarkup>(), false, sources);
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), sources, area, Vector3.zero, Quaternion.identity);
            navMesh = NavMesh.AddNavMeshData(data);
        }

        GameObject Box(string name, Vector3 pos, Vector3 size)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            spawned.Add(go);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = size;
            return go;
        }
    }
}
