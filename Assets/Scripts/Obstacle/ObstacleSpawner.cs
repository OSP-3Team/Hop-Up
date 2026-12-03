using UnityEngine;

/// <summary>
/// WBS 4.4 장애물 (새 / 우주 쓰레기) - 타이머와 생성 담당
///
/// GameSystems 오브젝트에 붙입니다. Player는 비워 두면 씬에서 PlayerController를 자동으로 찾습니다.
///
/// [타이머]  땅·정거장(설치 발판이 아닌 곳)에 서 있으면 두 타이머를 0으로 초기화하고 아무것도 만들지 않음.
///           설치 발판 위나 공중에서는 타이머가 계속 셈.
/// [생성]    타이머가 간격에 도달했고 플레이어 발 높이가 해당 높이대일 때만 생성.
///           새 75~150m / 운석 150~300m. 새·운석 각각 최대 1개 (새로 나오면 앞의 것은 사라짐).
/// [위치]    플레이어 기준 랜덤 방향, Spawn Distance만큼 떨어진 곳.
/// [모양]    Prefab 칸이 비어 있으면 기본 도형(새=납작한 상자, 운석=구). 나중에 프리팹을 넣으면 교체됨.
/// </summary>
public class ObstacleSpawner : MonoBehaviour
{
    [Header("참조")]
    [SerializeField, Tooltip("비워 두면 씬에서 자동으로 찾음")]
    private PlayerController player;

    [Header("공통")]
    [SerializeField, Min(1f), Tooltip("플레이어에서 이만큼(m) 떨어진 곳에서 생성")]
    private float spawnDistance = 25f;
    [SerializeField, Min(1f), Tooltip("생성 후 이 시간(초)이 지나면 사라짐")]
    private float lifetime = 60f;
    [SerializeField, Min(0f), Tooltip("플레이어가 밀려나는 거리(m, 수평)")]
    private float knockbackDistance = 2f;
    [SerializeField, Min(0f), Tooltip("운석이 발판에 부딪혔을 때 이 반경(m) 안의 플레이어를 밀어냄")]
    private float knockbackRadius = 1f;

    [Header("새")]
    [SerializeField, Min(1f), Tooltip("새가 나오는 간격(초)")]
    private float birdInterval = 30f;
    [SerializeField, Tooltip("이 높이(m) 이상에서만 나옴")]
    private float birdMinHeight = 75f;
    [SerializeField, Tooltip("이 높이(m) 이하에서만 나옴")]
    private float birdMaxHeight = 150f;
    [SerializeField, Min(0.1f)] private float birdSpeed = 8f;
    [SerializeField] private Vector3 birdSize = new Vector3(1.5f, 0.3f, 0.6f);
    [SerializeField, Min(0.05f), Tooltip("발판·플레이어에 닿았다고 보는 거리(m)")]
    private float birdHitRadius = 0.6f;
    [SerializeField, Tooltip("비워 두면 기본 상자. 앞쪽(+Z)이 날아가는 방향")]
    private GameObject birdPrefab;

    [Header("운석 (우주 쓰레기)")]
    [SerializeField, Min(1f), Tooltip("운석이 나오는 간격(초)")]
    private float meteorInterval = 90f;
    [SerializeField, Tooltip("이 높이(m) 이상에서만 나옴")]
    private float meteorMinHeight = 150f;
    [SerializeField, Tooltip("이 높이(m) 이하에서만 나옴")]
    private float meteorMaxHeight = 300f;
    [SerializeField, Min(0.1f)] private float meteorSpeed = 12f;
    [SerializeField, Range(10f, 80f), Tooltip("수평면에서 아래로 기울어진 각도 (45 = 비스듬히)")]
    private float meteorAngle = 45f;
    [SerializeField, Min(0.1f), Tooltip("기본 구의 지름(m)")]
    private float meteorDiameter = 1f;
    [SerializeField, Min(0.05f)] private float meteorHitRadius = 0.5f;
    [SerializeField, Tooltip("비워 두면 기본 구")]
    private GameObject meteorPrefab;

    [Header("디버그")]
    [SerializeField, Tooltip("Console에 [장애물] 로그 출력 (확인이 끝나면 끄기)")]
    private bool debugLog = true;

    private float birdTimer;
    private float meteorTimer;
    private Obstacle currentBird;
    private Obstacle currentMeteor;

    private void Update()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerController>();
            if (player == null) return;
        }

        // 땅·정거장(설치 발판이 아닌 곳)에 서 있으면 타이머 초기화, 생성 안 함
        if (IsOnPlainGround())
        {
            birdTimer = 0f;
            meteorTimer = 0f;
            return;
        }

        birdTimer += Time.deltaTime;
        meteorTimer += Time.deltaTime;

        float foot = player.FootHeight;

        if (birdTimer >= birdInterval && foot >= birdMinHeight && foot <= birdMaxHeight)
        {
            birdTimer = 0f;
            SpawnBird();
        }

        if (meteorTimer >= meteorInterval && foot >= meteorMinHeight && foot <= meteorMaxHeight)
        {
            meteorTimer = 0f;
            SpawnMeteor();
        }
    }

    // 접지 중이고, 밟은 곳이 설치 발판이 아니면 true
    private bool IsOnPlainGround()
    {
        if (!player.IsGrounded) return false;
        Collider ground = player.GroundCollider;
        if (ground == null) return false;
        return ground.GetComponentInParent<PlacedPlatform>() == null;
    }

    private void SpawnBird()
    {
        if (currentBird != null) Destroy(currentBird.gameObject);

        Vector3 outward = RandomHorizontalDirection();
        Vector3 playerPos = player.transform.position;
        Vector3 spawnPos = playerPos + outward * spawnDistance;
        spawnPos.y = playerPos.y + 1f;   // 가슴 높이쯤. 이후 높이는 고정

        Vector3 dir = -outward;   // 플레이어가 있던 자리를 지나 반대편으로 수평 비행

        GameObject go = Create(birdPrefab, PrimitiveType.Cube, birdSize, new Color(0.9f, 0.9f, 0.9f));
        go.name = "Bird";
        go.transform.position = spawnPos;

        currentBird = AddObstacle(go, Obstacle.Kind.Bird, dir, birdSpeed, birdHitRadius, spawnDistance * 2f);
        Log("새 생성 (발 높이 " + player.FootHeight.ToString("F1") + "m)");
    }

    private void SpawnMeteor()
    {
        if (currentMeteor != null) Destroy(currentMeteor.gameObject);

        Vector3 outward = RandomHorizontalDirection();
        Vector3 playerPos = player.transform.position;

        float rise = spawnDistance * Mathf.Tan(meteorAngle * Mathf.Deg2Rad);
        Vector3 spawnPos = playerPos + outward * spawnDistance + Vector3.up * rise;

        // 생성 순간 플레이어 위치를 향해 비스듬히 날아옴
        Vector3 dir = (playerPos + Vector3.up * 0.9f - spawnPos).normalized;
        float length = Vector3.Distance(spawnPos, playerPos);

        GameObject go = Create(meteorPrefab, PrimitiveType.Sphere,
            new Vector3(meteorDiameter, meteorDiameter, meteorDiameter), new Color(0.45f, 0.3f, 0.25f));
        go.name = "Meteor";
        go.transform.position = spawnPos;

        currentMeteor = AddObstacle(go, Obstacle.Kind.Meteor, dir, meteorSpeed, meteorHitRadius, length * 2f);
        Log("운석 생성 (발 높이 " + player.FootHeight.ToString("F1") + "m)");
    }

    private Obstacle AddObstacle(GameObject go, Obstacle.Kind kind, Vector3 dir, float speed, float hitRadius, float maxTravel)
    {
        Obstacle ob = go.GetComponent<Obstacle>();
        if (ob == null) ob = go.AddComponent<Obstacle>();
        ob.Init(kind, dir, speed, lifetime, hitRadius, knockbackDistance, knockbackRadius, maxTravel, player, debugLog);
        return ob;
    }

    // 프리팹이 있으면 프리팹, 없으면 기본 도형. 물리 충돌은 쓰지 않으므로 콜라이더는 제거
    private GameObject Create(GameObject prefab, PrimitiveType shape, Vector3 size, Color color)
    {
        GameObject go;
        if (prefab != null)
        {
            go = Instantiate(prefab);
        }
        else
        {
            go = GameObject.CreatePrimitive(shape);
            go.transform.localScale = size;

            Renderer r = go.GetComponent<Renderer>();
            if (r != null) r.material.color = color;
        }

        foreach (Collider c in go.GetComponentsInChildren<Collider>())
            Destroy(c);

        return go;
    }

    private static Vector3 RandomHorizontalDirection()
    {
        float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
    }

    private void Log(string message)
    {
        if (debugLog)
            Debug.Log("[장애물] " + message);
    }
}
