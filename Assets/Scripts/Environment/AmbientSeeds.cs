using UnityEngine;

/// <summary>
/// 카메라 둘레에 민들레 씨앗·꽃가루 같은 작은 가루를 천천히 날린다. 장식 전용(콜라이더·충돌 없음).
/// 가루는 월드 공간에 남으므로 움직이면 그 사이를 지나쳐 간다. 상자(방출 범위)만 카메라를 따라간다.
/// 카메라 높이(0~maxHeight)에 따라 양이 줄고(우주에서는 거의 없음) 색이 크림색 → 옅은 하늘색으로 바뀐다.
/// Environment 오브젝트(HeightSkyController 옆)에 부착. 재질은 URP의 ParticlesUnlit을 연결(비우면 꺼짐).
/// </summary>
public class AmbientSeeds : MonoBehaviour
{
    [SerializeField, Tooltip("URP 패키지의 ParticlesUnlit. 비워 두면 가루 없음")]
    private Material seedMaterial;
    [SerializeField] private float maxHeight = 300f;
    [SerializeField, Min(1)] private int maxParticles = 150;
    [SerializeField, Min(0f), Tooltip("가장 많을 때 초당 방출 개수")]
    private float maxRate = 15f;
    [SerializeField, Tooltip("카메라를 감싸는 방출 상자 크기(m)")]
    private Vector3 area = new Vector3(30f, 15f, 30f);
    [SerializeField] private Vector2 size = new Vector2(0.05f, 0.12f);
    [SerializeField] private Vector2 lifetime = new Vector2(8f, 12f);
    [SerializeField, Tooltip("가루가 흘러가는 속도(m/s, 월드)")]
    private Vector3 wind = new Vector3(0.4f, 0.1f, 0.2f);
    [SerializeField, Min(0f), Tooltip("살랑이는 세기")]
    private float wobble = 0.3f;

    [SerializeField, Tooltip("높이 0~1(= 0~maxHeight) → 방출량 배율")]
    private AnimationCurve rateByHeight = new AnimationCurve(
        new Keyframe(0f, 1f), new Keyframe(0.25f, 1f), new Keyframe(0.5f, 0.3f), new Keyframe(0.75f, 0.05f), new Keyframe(1f, 0f));
    [SerializeField, Tooltip("높이 0~1 → 새로 나오는 가루 색")]
    private Gradient colorByHeight = MakeColors();

    private Transform cam;
    private ParticleSystem ps;

    private void Start()
    {
        Camera main = Camera.main;
        if (main == null || seedMaterial == null)
        {
            Debug.LogWarning("[AmbientSeeds] MainCamera 또는 재질이 없어 비활성화");
            enabled = false;
            return;
        }
        cam = main.transform;

        // 꺼 둔 채로 설정하고 켜야 prewarm(처음부터 가루가 차 있음)이 먹는다
        var go = new GameObject("AmbientSeeds");
        go.SetActive(false);
        go.transform.SetParent(transform, false);
        ps = go.AddComponent<ParticleSystem>();

        var m = ps.main;
        m.loop = true;
        m.prewarm = true;
        m.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
        m.startSpeed = 0f;
        m.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        m.maxParticles = maxParticles;
        m.simulationSpace = ParticleSystemSimulationSpace.World;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = area;

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = wind.x;
        vel.y = wind.y;
        vel.z = wind.z;

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = wobble;
        noise.frequency = 0.3f;
        noise.scrollSpeed = 0.2f;

        // 생겨날 때와 사라질 때 투명하게: 갑자기 튀어나오지 않게
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = fade;

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = seedMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;

        Apply();
        go.SetActive(true);
    }

    private void LateUpdate() => Apply();

    // 상자를 카메라로 옮기고 높이에 맞춰 양·색을 바꾼다 (이미 나온 가루는 그대로)
    private void Apply()
    {
        ps.transform.position = cam.position;
        float h = Mathf.Clamp01(cam.position.y / maxHeight);
        var em = ps.emission;
        em.rateOverTime = maxRate * Mathf.Max(0f, rateByHeight.Evaluate(h));
        var m = ps.main;
        m.startColor = colorByHeight.Evaluate(h);
    }

    private static Gradient MakeColors()
    {
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.97f, 0.85f), 0f), new GradientColorKey(new Color(1f, 0.97f, 0.85f), 0.25f), new GradientColorKey(new Color(0.8f, 0.9f, 1f), 0.5f) },
            new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.9f, 1f) });
        return g;
    }
}
