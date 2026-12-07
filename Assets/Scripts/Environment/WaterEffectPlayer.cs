using System.Collections.Generic;
using UnityEngine;
using HopUp.FarmEconomy;

/// <summary>
/// 밭에 물을 줬을 때 그 밭 칸 위에 물 이펙트를 띄웁니다.
///
/// GameSystems 오브젝트에 붙입니다.
/// 이준형 님의 FarmField가 보내는 PlotChanged 신호를 "받기만" 하므로, 농장 쪽 파일은 수정하지 않습니다.
/// 물을 준 순간(Watered가 false → true로 바뀔 때)에만 나옵니다.
/// 심기, 수확, 다 자랐을 때, 세이브 불러오기에서는 나오지 않습니다.
/// 플레이어(F 키, 좌클릭/R)가 줘도, 나중에 농사봇이 줘도 같은 이펙트가 나옵니다.
///
/// [사용] Effect Prefab 칸에 만든 물 이펙트(Particle System 프리팹)를 끌어다 넣으세요.
///        비워 두면 아무 일도 하지 않습니다. 프리팹은 자기 방향 그대로 나옵니다.
/// </summary>
public class WaterEffectPlayer : MonoBehaviour
{
    [Header("이펙트")]
    [SerializeField, Tooltip("물 이펙트 프리팹 (Particle System). 비워 두면 아무 일도 안 일어남")]
    private GameObject effectPrefab;
    [SerializeField, Min(0f), Tooltip("밭 칸 중심에서 위로 이만큼(m) 떨어진 곳에서 시작")]
    private float heightAbovePlot = 1f;
    [SerializeField, Min(0.1f), Tooltip("이 시간(초) 뒤에 이펙트 오브젝트를 지움")]
    private float lifetime = 2f;

    [Header("디버그")]
    [SerializeField, Tooltip("Console에 [물이펙트] 로그 출력 (확인이 끝나면 끄기)")]
    private bool debugLog = true;

    private FarmField field;                       // 지금 신호를 받고 있는 밭 모델
    private bool[] wasWatered = new bool[0];       // 칸별로 직전에 물을 준 상태였는가

    private void Update()
    {
        // EconomyHub가 늦게 만들어지거나 다시 만들어져도 연결되도록 매 프레임 확인
        EconomyHub hub = EconomyHub.Instance;
        FarmField current = hub != null ? hub.Field : null;

        if (current != field)
        {
            Unsubscribe();
            if (current != null) Subscribe(current);
        }
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void Subscribe(FarmField target)
    {
        field = target;
        field.PlotChanged += OnPlotChanged;
        field.LayoutChanged += SyncAll;
        SyncAll();
    }

    private void Unsubscribe()
    {
        if (field == null) return;
        field.PlotChanged -= OnPlotChanged;
        field.LayoutChanged -= SyncAll;
        field = null;
    }

    // 지금 모든 칸의 물준 상태를 기록 (처음 연결할 때, 세이브를 불러왔을 때)
    // → 불러오기 직후 이미 물 준 칸이 "방금 물 줌"으로 오해되어 이펙트가 터지는 것을 막음
    private void SyncAll()
    {
        if (field == null) return;

        wasWatered = new bool[field.PlotCount];
        foreach (PlotModel p in field.AllPlots)
        {
            if (p.Index >= 0 && p.Index < wasWatered.Length)
                wasWatered[p.Index] = p.Watered;
        }
    }

    private void OnPlotChanged(PlotModel plot)
    {
        if (plot == null || plot.Index < 0 || plot.Index >= wasWatered.Length) return;

        bool before = wasWatered[plot.Index];
        bool now = plot.Watered;
        wasWatered[plot.Index] = now;

        // 물을 안 준 상태에서 준 상태로 바뀐 순간만
        if (!before && now)
            PlayEffect(plot.Index);
    }

    private void PlayEffect(int plotIndex)
    {
        if (effectPrefab == null) return;

        FarmPlot view = FarmPlot.Find(plotIndex);
        if (view == null)
        {
            Log("밭 " + plotIndex + "의 씬 오브젝트(FarmPlot)를 찾지 못해서 이펙트를 건너뜀");
            return;
        }

        Vector3 pos = view.transform.position + Vector3.up * heightAbovePlot;
        GameObject fx = Instantiate(effectPrefab, pos, effectPrefab.transform.rotation);
        Destroy(fx, lifetime);

        Log("밭 " + plotIndex + " 물주기 이펙트");
    }

    private void Log(string message)
    {
        if (debugLog)
            Debug.Log("[물이펙트] " + message);
    }
}
