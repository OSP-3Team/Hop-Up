using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// 토끼 모델 애니메이션 재생 (Idle / Walk / Jump / Jump_Idle / Jump_Land)
///
/// Player > Bunny (1) 오브젝트에 부착 (Animator 컴포넌트가 같이 있어야 함, Controller는 비워 둠)
/// PlayerController의 값을 "읽기만" 하고 이동에는 관여하지 않음
/// Animator Controller 대신 PlayableGraph로 클립을 직접 재생
/// </summary>
[RequireComponent(typeof(Animator))]
public class PlayerAnimator : MonoBehaviour
{
    [Header("클립 (Bunny.fbx 안의 클립을 끌어다 넣기)")]
    [SerializeField] private AnimationClip idle;
    [SerializeField] private AnimationClip walk;
    [SerializeField] private AnimationClip jump;
    [SerializeField] private AnimationClip jumpIdle;
    [SerializeField] private AnimationClip jumpLand;

    [Header("조절")]
    [SerializeField, Min(0f), Tooltip("동작이 바뀔 때 섞이는 시간(초). 0이면 바로 바뀜")]
    private float fadeTime = 0.1f;
    [SerializeField, Min(0f), Tooltip("걸어서 떨어질 때, 이 시간(초) 넘게 공중에 있어야 공중 동작으로 바꿈 (작은 턱에서 깜빡이는 것 방지). 점프는 바로 반응")]
    private float airDelay = 0.1f;
    [SerializeField, Min(0f), Tooltip("이 속도(m/s)보다 빨리 움직이면 걷는 동작")]
    private float walkSpeedThreshold = 0.3f;

    private enum State { Idle = 0, Walk = 1, Jump = 2, JumpIdle = 3, Land = 4 }

    private const int StateCount = 5;
    // 점프 시작으로 보는 위로 향하는 속도(m/s)
    private const float JumpUpVelocity = 1f;

    private PlayerController player;
    private CharacterController cc;

    private PlayableGraph graph;
    private AnimationMixerPlayable mixer;
    private readonly AnimationClipPlayable[] playables = new AnimationClipPlayable[StateCount];
    private readonly AnimationClip[] clips = new AnimationClip[StateCount];
    private readonly float[] weights = new float[StateCount];

    private State state = State.Idle;
    private float stateTime;
    private float airTimer;

    private void Awake()
    {
        player = GetComponentInParent<PlayerController>();
        cc = GetComponentInParent<CharacterController>();

        if (player == null || cc == null)
        {
            Debug.LogError("[PlayerAnimator] 부모에서 PlayerController / CharacterController를 찾지 못했어요. Player 아래 오브젝트에 붙였는지 확인해 주세요.", this);
            enabled = false;
            return;
        }

        // 클립이 뼈를 직접 움직이므로 루트 모션은 사용하지 않음
        GetComponent<Animator>().applyRootMotion = false;

        clips[(int)State.Idle] = idle;
        clips[(int)State.Walk] = walk;
        clips[(int)State.Jump] = jump;
        clips[(int)State.JumpIdle] = jumpIdle;
        clips[(int)State.Land] = jumpLand;

        graph = PlayableGraph.Create("PlayerAnimator");
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

        mixer = AnimationMixerPlayable.Create(graph, StateCount);

        for (int i = 0; i < StateCount; i++)
        {
            if (clips[i] == null)
            {
                Debug.LogWarning($"[PlayerAnimator] {(State)i} 클립이 비어 있어요. Inspector에서 연결해 주세요.", this);
                continue;
            }

            playables[i] = AnimationClipPlayable.Create(graph, clips[i]);
            graph.Connect(playables[i], 0, mixer, i);
            mixer.SetInputWeight(i, 0f);
        }

        AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "PlayerAnimator", GetComponent<Animator>());
        output.SetSourcePlayable(mixer);

        graph.Play();

        EnterState(State.Idle);
        // 시작할 때는 섞지 않고 바로 Idle
        for (int i = 0; i < StateCount; i++)
            weights[i] = i == (int)State.Idle ? 1f : 0f;
        ApplyWeights();
    }

    private void OnDestroy()
    {
        if (graph.IsValid())
            graph.Destroy();
    }

    // PlayerController가 이번 프레임 이동을 끝낸 뒤에 읽기 위해 LateUpdate 사용
    private void LateUpdate()
    {
        UpdateState();
        FadeWeights();
    }

    private void UpdateState()
    {
        stateTime += Time.deltaTime;

        bool grounded = player.IsGrounded;
        airTimer = grounded ? 0f : airTimer + Time.deltaTime;

        float verticalSpeed = cc.velocity.y;
        bool jumping = !grounded && verticalSpeed > JumpUpVelocity;   // 점프로 올라가는 중
        bool airborne = jumping || airTimer >= airDelay;

        if (airborne)
        {
            if (state != State.Jump && state != State.JumpIdle)
            {
                // 점프면 Jump부터, 걸어서 떨어지는 거면 바로 Jump_Idle
                EnterState(jumping ? State.Jump : State.JumpIdle);
            }
            else if (state == State.Jump && jump != null && stateTime >= jump.length - fadeTime)
            {
                EnterState(State.JumpIdle);
            }
            return;
        }

        // 아직 공중으로 보지 않는 짧은 순간(airDelay 안)에는 동작을 유지
        if (!grounded)
            return;

        // 여기부터는 땅 위
        bool moving = HorizontalSpeed() > walkSpeedThreshold;

        if (state == State.Jump || state == State.JumpIdle)
        {
            EnterState(State.Land);
            return;
        }

        if (state == State.Land)
        {
            bool landDone = jumpLand == null || stateTime >= jumpLand.length;
            if (!moving && !landDone)
                return;   // 착지 동작 재생 중 (움직이기 시작하면 바로 걷기로)
        }

        EnterState(moving ? State.Walk : State.Idle);
    }

    private float HorizontalSpeed()
    {
        Vector3 v = cc.velocity;
        return new Vector2(v.x, v.z).magnitude;
    }

    private void EnterState(State next)
    {
        if (next == state && stateTime > 0f)
            return;

        state = next;
        stateTime = 0f;

        // 처음부터 다시 재생
        int i = (int)next;
        if (playables[i].IsValid())
            playables[i].SetTime(0d);
    }

    private void FadeWeights()
    {
        float step = fadeTime > 0f ? Time.deltaTime / fadeTime : 1f;

        for (int i = 0; i < StateCount; i++)
        {
            float target = i == (int)state ? 1f : 0f;
            weights[i] = Mathf.MoveTowards(weights[i], target, step);
        }

        ApplyWeights();
    }

    private void ApplyWeights()
    {
        for (int i = 0; i < StateCount; i++)
        {
            if (playables[i].IsValid())
                mixer.SetInputWeight(i, weights[i]);
        }
    }
}
