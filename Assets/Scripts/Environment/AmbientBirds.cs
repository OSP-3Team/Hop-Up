using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 낮은 하늘(기본 10~75m)이 비어 보이지 않게, 플레이어 둘레로 작은 새 떼를 가끔 가로질러 날린다.
/// 장식일 뿐이라 콜라이더를 떼고 Obstacle을 쓰지 않는다: 발판을 부수거나 플레이어를 밀지 않음.
/// GameSystems 오브젝트(ObstacleSpawner 옆)에 부착.
/// </summary>
public class AmbientBirds : MonoBehaviour
{
    [SerializeField, Tooltip("앞쪽(+Z)이 날아가는 방향")]
    private GameObject birdPrefab;
    [SerializeField] private float minHeight = 10f;
    [SerializeField] private float maxHeight = 75f;
    [SerializeField, Min(1f), Tooltip("새 떼가 나오는 간격(초)")]
    private float interval = 12f;
    [SerializeField, Min(1)] private int minFlock = 3;
    [SerializeField, Min(1)] private int maxFlock = 5;
    [SerializeField, Min(1f), Tooltip("플레이어에서 이만큼(m) 떨어진 곳에서 출발")]
    private float distance = 35f;
    [SerializeField, Min(0.1f)] private float speed = 6f;
    [SerializeField, Min(0.01f)] private float scale = 0.6f;

    private struct Flock { public Transform root; public Vector3 dir; public float traveled; }

    private readonly List<Flock> flocks = new List<Flock>();
    private PlayerController player;
    private float timer;

    private void Update()
    {
        for (int i = flocks.Count - 1; i >= 0; i--)
        {
            Flock f = flocks[i];
            float step = speed * Time.deltaTime;
            f.root.position += f.dir * step;
            f.traveled += step;
            if (f.traveled >= distance * 2f)
            {
                Destroy(f.root.gameObject);
                flocks.RemoveAt(i);
            }
            else flocks[i] = f;
        }

        if (birdPrefab == null) return;
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (player == null) return;

        float foot = player.FootHeight;
        if (foot < minHeight || foot > maxHeight) return;

        timer += Time.deltaTime;
        if (timer < interval) return;
        timer = 0f;
        SpawnFlock();
    }

    private void SpawnFlock()
    {
        float a = Random.value * Mathf.PI * 2f;
        Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        // 플레이어를 정면으로 지나가지 않고 옆으로 비껴 가게
        Vector3 dir = Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * -outward;

        Vector3 start = player.transform.position + outward * distance + Vector3.up * Random.Range(2f, 10f);
        var root = new GameObject("BirdFlock").transform;
        root.SetPositionAndRotation(start, Quaternion.LookRotation(dir));

        int count = Random.Range(minFlock, maxFlock + 1);
        for (int i = 0; i < count; i++)
        {
            // V자 대형: 뒤로 갈수록 좌우로 벌어짐
            int row = (i + 1) / 2;
            float side = i == 0 ? 0f : (i % 2 == 0 ? 1f : -1f);
            Vector3 local = new Vector3(side * row * 1.5f, Random.Range(-0.3f, 0.3f), -row * 1.5f);

            GameObject bird = Instantiate(birdPrefab, root);
            bird.transform.SetLocalPositionAndRotation(local, Quaternion.identity);
            bird.transform.localScale *= scale;
            // 한 떼가 같은 박자로 날갯짓하지 않게 애니메이션 시작 시점을 흩뜨림
            bird.GetComponentInChildren<Animator>()?.Play(0, 0, Random.value);
            foreach (Collider c in bird.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (Renderer r in bird.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        flocks.Add(new Flock { root = root, dir = dir });
    }

    private void OnDestroy()
    {
        foreach (Flock f in flocks)
            if (f.root != null) Destroy(f.root.gameObject);
    }
}
