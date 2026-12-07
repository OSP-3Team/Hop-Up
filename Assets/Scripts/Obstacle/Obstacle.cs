using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// WBS 4.4 장애물 (새 / 우주 쓰레기) - 이동과 충돌 담당
///
/// ObstacleSpawner가 만들면서 Init()으로 값을 넣어 줍니다. 직접 붙일 필요 없음.
/// 물리 충돌(Collider·Rigidbody)을 쓰지 않고 스크립트로 직접 움직이며,
/// 설치 발판(PlacedPlatform)과 플레이어와의 거리만 검사합니다. → 투명 벽은 무시됩니다.
///
/// [새]     수평으로 직선 비행. 닿는 발판은 전부 파괴, 플레이어에게 닿으면 한 번 밀어냄. 계속 날아감.
/// [운석]   45도 등 비스듬히 낙하. 발판이나 플레이어에 닿으면 그 발판 파괴 + 반경 안 플레이어 넉백 후 사라짐.
/// [공통]   수명(초)이 지나거나, 최대 이동 거리를 넘으면 사라짐.
/// </summary>
public class Obstacle : MonoBehaviour
{
    public enum Kind { Bird, Meteor }

    private Kind kind;
    private Vector3 direction;
    private float speed;
    private float lifeLeft;
    private float hitRadius;
    private float knockbackDistance;
    private float knockbackRadius;
    private float maxTravel;
    private float traveled;
    private bool playerHit;     // 새가 같은 플레이어를 여러 번 밀지 않게
    private bool debugLog;

    private PlayerController player;
    private CharacterController playerBody;

    // 매 프레임 새로 할당하지 않도록 재사용 (Break가 목록을 바꿀 수 있어서 복사해서 검사)
    private static readonly List<PlacedPlatform> tempPlatforms = new List<PlacedPlatform>();

    public void Init(Kind kind, Vector3 direction, float speed, float lifetime, float hitRadius,
                     float knockbackDistance, float knockbackRadius, float maxTravel,
                     PlayerController player, bool debugLog)
    {
        this.kind = kind;
        this.direction = direction.normalized;
        this.speed = speed;
        this.lifeLeft = lifetime;
        this.hitRadius = hitRadius;
        this.knockbackDistance = knockbackDistance;
        this.knockbackRadius = knockbackRadius;
        this.maxTravel = maxTravel;
        this.player = player;
        this.debugLog = debugLog;

        if (player != null)
            playerBody = player.GetComponent<CharacterController>();

        transform.rotation = Quaternion.LookRotation(this.direction);
    }

    private void Update()
    {
        float step = speed * Time.deltaTime;
        transform.position += direction * step;
        traveled += step;
        lifeLeft -= Time.deltaTime;

        if (lifeLeft <= 0f || traveled >= maxTravel)
        {
            Log(kind + " 사라짐 (" + (lifeLeft <= 0f ? "수명" : "이동 거리 끝") + ")");
            Destroy(gameObject);
            return;
        }

        bool hitPlatform = BreakTouchedPlatforms();
        bool touchPlayer = TouchingPlayer();

        if (kind == Kind.Bird)
        {
            // 새: 계속 날아가고, 플레이어에게는 한 번만 닿음
            if (touchPlayer && !playerHit)
            {
                playerHit = true;
                PushPlayer(false);
                Log("새가 플레이어에게 닿음 → 넉백");
            }
        }
        else
        {
            // 운석: 발판이나 플레이어에 닿으면 넉백 후 사라짐
            if (hitPlatform || touchPlayer)
            {
                PushPlayer(touchPlayer);
                Log("운석 충돌 → " + (hitPlatform ? "발판 파괴" : "플레이어 직격") + ", 사라짐");
                Destroy(gameObject);
            }
        }
    }

    // 닿은 발판을 전부 파괴. 하나라도 닿았으면 true
    private bool BreakTouchedPlatforms()
    {
        tempPlatforms.Clear();
        tempPlatforms.AddRange(PlacedPlatform.All);

        bool any = false;
        Vector3 pos = transform.position;
        float sqrHit = hitRadius * hitRadius;

        for (int i = 0; i < tempPlatforms.Count; i++)
        {
            PlacedPlatform p = tempPlatforms[i];
            if (p == null) continue;

            // 멀리 있는 발판은 콜라이더를 찾지 않고 건너뜀 (가장 큰 발판 1.4m보다 넉넉하게 4m)
            if ((p.transform.position - pos).sqrMagnitude > 16f) continue;

            Collider col = p.GetComponentInChildren<Collider>();
            if (col == null) continue;

            if (col.bounds.SqrDistance(pos) <= sqrHit)
            {
                p.Break();
                any = true;
            }
        }
        return any;
    }

    private bool TouchingPlayer()
    {
        if (playerBody == null) return false;
        return playerBody.bounds.SqrDistance(transform.position) <= hitRadius * hitRadius;
    }

    // 플레이어 넉백. 새: 비행 방향으로, 운석: 운석 위치에서 멀어지는 수평 방향으로
    private void PushPlayer(bool force)
    {
        if (player == null || playerBody == null) return;

        if (kind == Kind.Meteor && !force)
        {
            // 발판에 닿은 경우: 반경 안에 있을 때만 밀어냄
            if (playerBody.bounds.SqrDistance(transform.position) > knockbackRadius * knockbackRadius)
                return;
        }

        Vector3 dir;
        if (kind == Kind.Bird)
        {
            dir = new Vector3(direction.x, 0f, direction.z);
        }
        else
        {
            dir = player.transform.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f)
                dir = new Vector3(direction.x, 0f, direction.z);
        }

        if (dir.sqrMagnitude < 0.0001f) return;
        player.AddKnockback(dir.normalized, knockbackDistance,
            kind == Kind.Bird ? PlayerController.KnockSource.Bird : PlayerController.KnockSource.Meteor);   // [소리] 새/운석 구분
    }

    private void Log(string message)
    {
        if (debugLog)
            Debug.Log("[장애물] " + message);
    }
}
