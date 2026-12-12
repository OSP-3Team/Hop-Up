using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// WBS 3.1 플레이어 이동(WASD, 점프)
/// WBS 3.2 플레이어 시점(1인칭, 고정 에임)
///
/// Player 오브젝트에 부착
/// Camera Pivot, Ground Mask를 Inspector에서 연결
/// Player Transform은 발 위치 기준
/// </summary>

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("참조")]
    [SerializeField] private Transform cameraPivot;
    [SerializeField] private LayerMask groundMask;

    [Header("이동")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float jumpHeight = 1.5f;
    [SerializeField] private float gravity = -20f;

    [Range(0f, 1f)]
    [SerializeField] private float airControl = 1f;

    [Header("테스트용 날기 모드")]
    [SerializeField, Tooltip("켜면 중력 없이 날 수 있음. Space 상승 / Left Shift 하강 / WASD 수평 이동. 꺼도 그 높이에서 새 낙하로 계산됨")]
    private bool flyMode = false;   // [날기 모드]
    [SerializeField, Tooltip("날기 모드에서 위·아래 이동 속도")]
    private float flyVerticalSpeed = 15f;   // [날기 모드]

    /// <summary>날기 모드에서 상승(Space) 속도 배율. 1이면 기본, 음식 날기는 0.5(절반). 하강·수평 이동은 영향 없음.</summary>
    public float FlyAscendMultiplier { get; set; } = 1f;   // [날기 모드]

    [Header("접지 판정")]
    [SerializeField] private float groundCheckRadius = 0.1f;
    [SerializeField] private float groundCheckDistance = 0.08f;

    // [모서리] 발판 모서리에 몸이 걸쳐서 공중에 뜬 채 안 떨어지는 문제 해결용
    [Header("모서리 걸침 방지")]
    [SerializeField, Min(0f), Tooltip("발 중심이 발판 밖인데 몸이 모서리에 걸려 있을 때, 바깥쪽으로 밀어내는 속도(m/s). 0이면 기능 끔. 약하면 천천히 떨어지고 세면 빨리 밀려남")]
    private float edgePushSpeed = 2f;   // [모서리]

    [Header("효과음")]
    [SerializeField, Tooltip("걸을 때 발소리 간격(초)")]
    private float footstepInterval = 0.3f;
    [SerializeField, Tooltip("이 시간(초)보다 오래 공중에 있다가 땅에 닿아야 착지음 재생 (작은 턱 오르내림 무시)")]
    private float minAirTimeForLandSound = 0.2f;
    [SerializeField, Range(0f, 1f), Tooltip("착지 소리 크기 (발소리는 Sfx Volume)")]
    private float landVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.6f;

    [Header("시점")]
    [SerializeField] private float mouseSensitivity = 0.1f;
    [SerializeField] private float maxLookAngle = 85f;

    // 외부 스크립트에서 접근
    public bool InputEnabled { get; set; } = true;
    public bool IsGrounded { get; private set; }
    public float GroundedTime { get; private set; }
    public float FootHeight => transform.position.y;

    // [3.4] 낙하 중 클릭·Space 같은 행동 입력을 막을 때 FallController가 끄고 켬 (시점·이동은 영향 없음)
    public bool ActionInputEnabled { get; set; } = true;

    // [3.4] 지금 밟고 있는 바닥의 콜라이더 (공중이면 null). 착지한 곳이 설치 발판인지 확인할 때 사용
    public Collider GroundCollider { get; private set; }

    // [날기 모드] 지금 날기 모드인가 (FallController가 낙하 계산을 멈추는 데 사용)
    public bool IsFlying => flyMode;

        /// <summary>점프 높이 배율(요리 효과). 1이면 기본.</summary>
    public float JumpHeightMultiplier { get; set; } = 1f;

    /// <summary>날기 모드를 켜고 끈다(요리 효과). 끌 때 상승 속도를 없앤다.</summary>
    public void SetFlyMode(bool on)
    {
        flyMode = on;
        verticalVelocity = 0f;
    }

    private CharacterController cc;

    private float verticalVelocity;
    private float xRotation;

    private bool wasGrounded;
    private float airTime;
    private float footstepTimer;
    private AudioSource footstepSource;

    // [모서리] 이번 Move에서 몸이 닿은 바닥면의 수평 방향 합 (모서리에서 바깥쪽을 가리킴)
    private Vector3 ledgeNormal;
    // [모서리] 수평 방향 합이 이 값보다 작으면 모서리 걸침이 아니라고 봄 (평평한 바닥 착지 무시)
    private const float LedgeMinOffset = 0.1f;

    // [넉백] 장애물에 맞았을 때 밀려나는 수평 속도와 남은 시간
    private Vector3 knockbackVelocity;   // [넉백]
    private float knockbackTimeLeft;   // [넉백]
    private const float KnockbackDuration = 0.25f;   // [넉백] 이 시간(초) 동안 밀려남

    /// <summary>[소리] 무엇에 맞아 밀려났는지 (소리를 구분하는 데 사용)</summary>
    public enum KnockSource { Other, Bird, Meteor }   // [소리]

    /// <summary>[화면효과] 장애물에 맞아 밀려날 때마다 호출 (인자: 맞은 대상)</summary>
    public event System.Action<KnockSource> Knocked;   // [화면효과][소리]

    private void Awake()
    {
        cc = GetComponent<CharacterController>();

        footstepSource = gameObject.AddComponent<AudioSource>();
        footstepSource.playOnAwake = false;   // 2D(spatialBlend 0): 내 발소리라 위치감 불필요
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        CheckGround();
        PlayLandSound();

        if (InputEnabled)
            Look();

        Move();
    }

    // =========================================
    // [넉백] 장애물(새·운석)에 맞았을 때 호출: 수평 방향으로 distance(m)만큼 밀려남
    // =========================================

    public void AddKnockback(Vector3 horizontalDirection, float distance, KnockSource source = KnockSource.Other)   // [넉백][소리]
    {
        horizontalDirection.y = 0f;
        if (horizontalDirection.sqrMagnitude < 0.0001f || distance <= 0f) return;

        // 속도 × 시간 = 거리 (벽에 막히면 덜 밀려남)
        knockbackVelocity = horizontalDirection.normalized * (distance / KnockbackDuration);
        knockbackTimeLeft = KnockbackDuration;

        Knocked?.Invoke(source);   // [화면효과][소리] 맞았다는 신호 (HitFlashUI가 빨간 화면과 소리를 냄)
    }

    // =========================================
    // [모서리] cc.Move 중 닿은 바닥면 기록
    // =========================================

    private void OnControllerColliderHit(ControllerColliderHit hit)   // [모서리]
    {
        // 벽·천장(위를 향하지 않는 면)은 무시
        if (hit.normal.y < 0.05f) return;

        // 접지 판정과 같은 바닥 레이어만 대상
        if (((1 << hit.gameObject.layer) & groundMask.value) == 0) return;

        // 닿은 면이 기울어진 만큼 수평 방향이 생김 = 모서리 바깥쪽 방향
        ledgeNormal += new Vector3(hit.normal.x, 0f, hit.normal.z);
    }

    // =========================================
    // 효과음 (착지·발소리)
    // =========================================

    private void PlayLandSound()
    {
        if (IsGrounded && !wasGrounded && !flyMode && airTime >= minAirTimeForLandSound)
            Sfx.Play("Land", transform.position, landVolume);

        airTime = IsGrounded ? 0f : airTime + Time.deltaTime;
        wasGrounded = IsGrounded;
    }

    private void UpdateFootsteps()
    {
        // 입력이 아닌 실제 이동으로 판단: 투명 벽에 막혀 제자리걸음일 때는 소리 없음
        Vector3 v = cc.velocity;
        bool moving = new Vector2(v.x, v.z).sqrMagnitude > 0.01f;

        if (!IsGrounded || !moving)
        {
            footstepTimer = 0f;   // 멈췄다 다시 걸으면 첫 발소리는 바로
            footstepSource.Stop();   // 클립 끝까지 기다리지 않고 멈추면 바로 끊음
            return;
        }

        footstepTimer -= Time.deltaTime;
        if (footstepTimer > 0f) return;
        footstepTimer = footstepInterval;

        // 설치한 발판 위면 나무 발소리, 그 외 땅은 FootstepGround
        bool onPlatform = GroundCollider != null && GroundCollider.GetComponentInParent<PlacedPlatform>() != null;
        AudioClip clip = Sfx.Pick(onPlatform ? "FootstepWood" : "FootstepGround");
        if (clip == null) return;

        // 소스 하나로 재생: 새 발소리가 이전 발소리를 대신해서 겹치지 않음
        footstepSource.clip = clip;
        footstepSource.volume = sfxVolume * Project.Core.GameSettings.SfxVolume;
        footstepSource.Play();
    }

    // =========================================
    // 접지 판정
    // =========================================


    private void CheckGround()
    {
        bool touching = false;
        string groundName = "";
        Collider groundCollider = null;   // [3.4]

        if (verticalVelocity <= 0f)
        {
            Vector3 footPosition = transform.position
                + cc.center
                - Vector3.up * (cc.height / 2f);

            // 발 위치에서 아래 방향으로 검사
            Vector3 origin = footPosition + Vector3.up * 0.1f;

            if (Physics.Raycast(
                origin,
                Vector3.down,
                out RaycastHit hit,
                0.3f,
                groundMask,
                QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(transform))
                {
                    touching = true;
                    groundName = hit.collider.name;
                    groundCollider = hit.collider;   // [3.4]
                }
            }
        }

        IsGrounded = touching;
        GroundCollider = touching ? groundCollider : null;   // [3.4]

        GroundedTime = IsGrounded
            ? GroundedTime + Time.deltaTime
            : 0f;
    }


    // =========================================
    // [8.2 세이브] 불러오기용: 발 위치와 좌우 방향을 지정해서 이동
    // =========================================

    public void TeleportTo(Vector3 footPosition, float yaw)
    {
        if (cc == null) cc = GetComponent<CharacterController>();

        cc.enabled = false;   // CharacterController가 켜져 있으면 위치를 덮어써서 꺼 두고 옮김
        transform.position = footPosition;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        cc.enabled = true;

        verticalVelocity = 0f;
        GroundedTime = 0f;
        airTime = 0f;   // 순간이동은 착지음 없이
        knockbackTimeLeft = 0f;   // [넉백] 불러오기 직후 밀리지 않게
    }

    // =========================================
    // 마우스 시점
    // =========================================

    private void Look()
    {
        if (Mouse.current == null)
            return;

        Vector2 delta =
            Mouse.current.delta.ReadValue() * mouseSensitivity * Project.Core.GameSettings.MouseSensitivity;

        xRotation = Mathf.Clamp(
            xRotation - delta.y,
            -maxLookAngle,
            maxLookAngle
        );

        if (cameraPivot != null)
        {
            cameraPivot.localRotation =
                Quaternion.Euler(xRotation, 0f, 0f);
        }

        transform.Rotate(Vector3.up * delta.x);
    }

    // =========================================
    // 플레이어 이동 및 점프
    // =========================================

    private void Move()
    {
        Keyboard kb = Keyboard.current;

        Vector2 input = Vector2.zero;
        bool jumpPressed = false;

        if (InputEnabled && kb != null)
        {
            input.x =
                (kb.dKey.isPressed ? 1f : 0f)
                - (kb.aKey.isPressed ? 1f : 0f);

            input.y =
                (kb.wKey.isPressed ? 1f : 0f)
                - (kb.sKey.isPressed ? 1f : 0f);

            jumpPressed = kb.spaceKey.wasPressedThisFrame && ActionInputEnabled;   // [3.4] 낙하 중 Space 무시
        }

        // 대각선 이동 속도 제한
        input = Vector2.ClampMagnitude(input, 1f);

        // [날기 모드] 중력·점프 대신 Space(상승) / Left Shift(하강)로 자유롭게 이동
        if (flyMode)
        {
            float up = 0f;
            if (InputEnabled && kb != null)
                up = (kb.spaceKey.isPressed ? 1f : 0f) - (kb.leftShiftKey.isPressed ? 1f : 0f);

            verticalVelocity = 0f;

            float verticalSpeed = up > 0f ? flyVerticalSpeed * FlyAscendMultiplier : flyVerticalSpeed;   // 상승만 배율 적용
            Vector3 flyMove = (transform.right * input.x + transform.forward * input.y) * moveSpeed
                              + Vector3.up * (up * verticalSpeed);
            cc.Move(flyMove * Time.deltaTime);
            return;
        }

        // 지상 및 공중 이동 속도
        float speed = moveSpeed *
            (IsGrounded ? 1f : airControl);

        Vector3 horizontal =
            (transform.right * input.x
            + transform.forward * input.y) * speed;

        // [넉백] 밀려나는 동안 수평 이동에 더함
        if (knockbackTimeLeft > 0f)   // [넉백]
        {
            horizontal += knockbackVelocity;   // [넉백]
            knockbackTimeLeft -= Time.deltaTime;   // [넉백]
        }

        // 접지 중에는 바닥에 붙도록 처리
        if (IsGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }

        // 접지 상태에서만 점프 가능
        if (jumpPressed && IsGrounded)
        {
            verticalVelocity =
                                Mathf.Sqrt(jumpHeight * JumpHeightMultiplier * -2f * gravity);

            IsGrounded = false;
            GroundedTime = 0f;
        }

        UpdateFootsteps();

        // 중력 적용
        verticalVelocity += gravity * Time.deltaTime;

        ledgeNormal = Vector3.zero;   // [모서리] 이번 Move에서 닿은 면 기록 시작

        // 최종 이동
        CollisionFlags flags = cc.Move(
            (horizontal + Vector3.up * verticalVelocity)
            * Time.deltaTime
        );

        // 천장에 부딪혔을 때 상승 속도 초기화
        if ((flags & CollisionFlags.Above) != 0
            && verticalVelocity > 0f)
        {
            verticalVelocity = 0f;
        }

        // [모서리] 발 중심은 허공(레이캐스트 접지 실패)인데 몸이 모서리에 걸려 있으면 바깥쪽으로 밀어 떨어뜨림
        if (edgePushSpeed > 0f && !IsGrounded && verticalVelocity <= 0f)
        {
            Vector3 outward = new Vector3(ledgeNormal.x, 0f, ledgeNormal.z);

            if (outward.magnitude >= LedgeMinOffset)
            {
                // 걸려 있는 동안 낙하 속도가 계속 쌓여서 벗어나는 순간 급하게 떨어지는 것 방지
                verticalVelocity = Mathf.Max(verticalVelocity, -2f);

                cc.Move(outward.normalized * edgePushSpeed * Time.deltaTime);
            }
        }

        ledgeNormal = Vector3.zero;   // [모서리]
    }

    // =========================================
    // 접지 검사 위치 표시
    // =========================================

    private void OnDrawGizmosSelected()
    {
        CharacterController controller =
            GetComponent<CharacterController>();

        if (controller == null)
            return;

        Vector3 footPosition = transform.position
            + controller.center
            - Vector3.up * (controller.height / 2f);

        Vector3 checkPosition =
            footPosition + Vector3.up * 0.02f;

        Gizmos.color = Color.green;

        Gizmos.DrawWireSphere(
            checkPosition + Vector3.down * groundCheckDistance,
            groundCheckRadius
        );
    }
}
