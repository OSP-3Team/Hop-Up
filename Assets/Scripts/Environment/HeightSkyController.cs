using Project.UI;
using UnityEngine;

/// <summary>
/// 메인 카메라(시점)의 현재 높이에 따라 Procedural 스카이박스 색을 바꾼다.
/// 평소에는 카메라가 플레이어 눈에 붙어 있어 플레이어 높이와 같고, 오프닝처럼 카메라만 움직이는 연출에도 하늘이 따라간다.
/// 떨어지면 낮은 하늘로 돌아간다 (지대 단계 ZoneProgress와는 별개).
///
/// 씬의 빈 오브젝트(Environment)에 부착. 스카이박스는 Skybox/Procedural 셰이더여야 함.
/// 하늘은 75m 구간마다 한 단계씩 바뀌고(구간 안에서는 고정), 경계를 넘으면 transitionSeconds 동안 빠르게 넘어간다.
/// 구간 i(0~3)는 키 (i+1)/4를 쓴다: 0~75m 맑은 하늘, 75~150m 높은 하늘, 150~225m 성층권, 225m~ 우주.
/// 플레이어 발 높이로 처음 들어간 구간이면 GameNotice로 구간 이름을 띄운다(떨어졌다 다시 오르면 안 띄움).
/// 시작할 때 이 오브젝트 x·z를 중심으로 구름 모델을 고정 시드로 흩뿌린다(통과 가능). 카메라가 구름 안에 들어가면 안개를 켠다.
/// 구름은 cloudWind로 흘러가고, 가장자리에서 작아지며 사라졌다가 바람이 불어오는 쪽으로 옮겨져 다시 커진다(새로 만들지 않고 재활용).
/// 마지막 구간(225m~)에서는 카메라를 감싼 별 구가 하늘 전환과 함께 서서히 나타난다.
/// 행성 목록(planets)은 각자 정한 높이의 구간에 들어갈 때 먼 하늘에서 하늘 전환과 함께 커지며 나타난다.
/// 그라디언트·커브 키는 0 / 0.25 / 0.5 / 0.75 / 1 = 0 / 75 / 150 / 225 / 300m (maxHeight 300 기준)
/// </summary>
public class HeightSkyController : MonoBehaviour
{
    private static readonly int SkyTintId = Shader.PropertyToID("_SkyTint");
    private static readonly int GroundColorId = Shader.PropertyToID("_GroundColor");
    private static readonly int AtmosphereId = Shader.PropertyToID("_AtmosphereThickness");
    private static readonly int ExposureId = Shader.PropertyToID("_Exposure");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [SerializeField] private float maxHeight = 300f;
    [SerializeField, Min(0.01f), Tooltip("구간 경계를 넘었을 때 하늘이 다음 단계로 바뀌는 시간(초)")]
    private float transitionSeconds = 1.5f;
    [SerializeField, Tooltip("구간 1~3에 처음 들어갔을 때 띄울 이름 (0~75m 구간은 시작 구간이라 알림 없음)")]
    private string[] zoneNames = { "구름 위", "성층권", "우주 경계" };

    [Header("별")]
    [SerializeField, Tooltip("비워 두면 별 없음. SkyStars.mat (가산 혼합, 안쪽 면)")]
    private Material starsMaterial;
    [SerializeField, Min(1f), Tooltip("별 구 반지름(m). 카메라 Far Clip(1000)보다 작아야 보임")]
    private float starsRadius = 900f;

    [System.Serializable]
    private class Planet
    {
        [Tooltip("비워 두면 이 행성 없음. 불투명 Lit 재질이면 해가 비춰 음영이 생김")]
        public Material material;
        [Tooltip("하늘에서의 방향 (x = 방위각°, y = 올려본 각°)")]
        public Vector2 yawPitch = new Vector2(40f, 18f);
        [Min(0.1f), Tooltip("지름(m). 거리 700m에서 8m ≈ 보름달 크기")]
        public float size = 8f;
        [Tooltip("이 높이(m)가 속한 구간에 들어갈 때 커지며 나타남 (75m 단위 구간)")]
        public float appearHeight = 150f;
    }

    [Header("행성")]
    [SerializeField] private Planet[] planets;
    [SerializeField, Min(1f), Tooltip("카메라에서 행성 중심까지(m). 거리 + 크기/2가 Far Clip(1000)보다 작아야 보임")]
    private float planetDistance = 700f;

    [Header("구름")]
    [SerializeField, Tooltip("비워 두면 구름 없음. Quaternius_Clouds의 모델")]
    private GameObject[] cloudPrefabs;
    [SerializeField, Min(0)] private int cloudCount = 40;
    [SerializeField] private float cloudMinHeight = 60f;
    [SerializeField] private float cloudMaxHeight = 140f;
    [SerializeField, Min(1f), Tooltip("이 오브젝트 x·z에서 이 반경(m) 안에 흩뿌림")]
    private float cloudRadius = 250f;
    [SerializeField] private Vector2 cloudScale = new Vector2(4f, 9f);
    [SerializeField] private int cloudSeed = 20261209;
    [SerializeField, Tooltip("바람 방향과 속도(m/s, x·z). 0이면 구름이 멈춰 있음")]
    private Vector2 cloudWind = new Vector2(3f, 1f);
    [SerializeField, Range(0f, 0.9f), Tooltip("구름마다 속도가 이 비율만큼 다름 (0.3 = ±30%)")]
    private float cloudSpeedJitter = 0.3f;
    [SerializeField, Min(0.1f), Tooltip("가장자리에서 이 거리(m) 동안 작아지며 사라짐")]
    private float cloudEdgeFade = 60f;
    [SerializeField, Min(0f), Tooltip("구름 안에 있을 때 안개 밀도")]
    private float cloudFogDensity = 0.05f;
    [SerializeField] private Color cloudFogColor = new Color(0.92f, 0.94f, 0.97f);
    [SerializeField, Min(0.01f), Tooltip("구름에 들어가고 나올 때 안개가 바뀌는 시간(초)")]
    private float cloudFogFade = 0.5f;

    // 지상(기본 하늘) → 맑은 하늘 → 높은 하늘 → 성층권 → 우주
    [SerializeField] private Gradient skyTint = Grad(
        new Color(0.5f, 0.5f, 0.5f),
        new Color(0.45f, 0.6f, 0.85f),
        new Color(0.3f, 0.4f, 0.8f),
        new Color(0.3f, 0.22f, 0.55f),
        new Color(0.1f, 0.1f, 0.2f));

    // 아래쪽(지평선 밑) 색. 올라갈수록 구름 바다처럼 밝게
    [SerializeField] private Gradient groundColor = Grad(
        new Color(0.369f, 0.349f, 0.341f),
        new Color(0.6f, 0.65f, 0.7f),
        new Color(0.85f, 0.88f, 0.92f),
        new Color(0.7f, 0.72f, 0.8f),
        new Color(0.3f, 0.3f, 0.4f));

    [SerializeField] private AnimationCurve atmosphere = Curve(1f, 1f, 0.8f, 0.45f, 0.15f);
    [SerializeField] private AnimationCurve exposure = Curve(1.3f, 1.3f, 1.2f, 0.9f, 0.5f);

    private Transform cam;
    private Material sky;
    private int lastGiStep = -1;
    private float shownT = -1f;
    private PlayerController player;
    private int highestZone;

    private const int ZoneCount = 4;

    private readonly System.Collections.Generic.List<Renderer> clouds = new System.Collections.Generic.List<Renderer>();
    private float cloudFog;  // 0 = 구름 밖, 1 = 구름 안

    private struct Cloud { public Transform tr; public Vector3 baseScale; public float speed; }
    private readonly System.Collections.Generic.List<Cloud> drifting = new System.Collections.Generic.List<Cloud>();
    private System.Random cloudRng;
    private Renderer stars;
    private Renderer[] planetRenderers;  // planets와 같은 순서, 재질이 비었으면 null
    private bool sceneFog;
    private Color sceneFogColor;
    private float sceneFogDensity;

    private void Start()
    {
        Camera main = Camera.main;
        if (main != null) cam = main.transform;
        if (cam == null || RenderSettings.skybox == null)
        {
            Debug.LogWarning("[HeightSky] MainCamera 태그가 붙은 카메라 또는 스카이박스가 없어 비활성화");
            enabled = false;
            return;
        }

        // 원본 에셋을 직접 바꾸면 에디터에서 플레이 종료 후에도 변경이 남으므로 복사본 사용
        sky = new Material(RenderSettings.skybox);
        RenderSettings.skybox = sky;

        sceneFog = RenderSettings.fog;
        sceneFogColor = RenderSettings.fogColor;
        sceneFogDensity = RenderSettings.fogDensity;

        SpawnClouds();

        if (starsMaterial != null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "SkyStars";
            Destroy(go.GetComponent<Collider>());
            go.transform.localScale = Vector3.one * starsRadius * 2f;
            stars = go.GetComponent<Renderer>();
            stars.sharedMaterial = new Material(starsMaterial);  // 원본 에셋을 바꾸지 않게 복사본의 투명도를 바꿈
            stars.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            stars.receiveShadows = false;
            stars.enabled = false;
        }

        planetRenderers = new Renderer[planets?.Length ?? 0];
        for (int i = 0; i < planetRenderers.Length; i++)
        {
            if (planets[i].material == null) continue;
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "SkyPlanet" + i;
            Destroy(go.GetComponent<Collider>());
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = planets[i].material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;
            planetRenderers[i] = r;
        }
    }

    private void Update()
    {
        // 오프닝에서는 카메라만 높이 있으므로 하늘은 카메라, 알림은 플레이어 발 높이 기준
        float target = (Zone(cam.position.y) + 1) / (float)ZoneCount;
        shownT = shownT < 0f ? target : Mathf.MoveTowards(shownT, target, Time.deltaTime / (ZoneCount * transitionSeconds));
        float t = shownT;

        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (player != null)
        {
            int zone = Zone(player.FootHeight);
            if (zone > highestZone)
            {
                highestZone = zone;
                if (zone - 1 < zoneNames.Length)
                    GameNotice.Show($"{zoneNames[zone - 1]} ({Mathf.RoundToInt(zone * maxHeight / ZoneCount)}m)");
            }
        }

        sky.SetColor(SkyTintId, skyTint.Evaluate(t));
        sky.SetColor(GroundColorId, groundColor.Evaluate(t));
        sky.SetFloat(AtmosphereId, atmosphere.Evaluate(t));
        sky.SetFloat(ExposureId, exposure.Evaluate(t));

        UpdateCloud();
        UpdateStars(t);
        UpdatePlanets(t);

        // 환경광 갱신은 비싸서 매 프레임 대신 높이 5% 구간(15m)마다 한 번
        int step = Mathf.RoundToInt(t * 20f);
        if (step != lastGiStep)
        {
            lastGiStep = step;
            DynamicGI.UpdateEnvironment();
        }
    }

    private void SpawnClouds()
    {
        if (cloudPrefabs == null || cloudPrefabs.Length == 0) return;

        cloudRng = new System.Random(cloudSeed);  // 시드 고정: 매번 같은 하늘
        var rng = cloudRng;
        float R() => (float)rng.NextDouble();
        var root = new GameObject("Clouds").transform;
        for (int i = 0; i < cloudCount; i++)
        {
            GameObject prefab = cloudPrefabs[rng.Next(cloudPrefabs.Length)];
            if (prefab == null) continue;

            Vector2 d = Random2(R(), R()) * cloudRadius;
            Vector3 pos = new Vector3(transform.position.x + d.x, Mathf.Lerp(cloudMinHeight, cloudMaxHeight, R()), transform.position.z + d.y);
            GameObject go = Instantiate(prefab, pos, Quaternion.Euler(0f, R() * 360f, 0f), root);
            go.transform.localScale *= Mathf.Lerp(cloudScale.x, cloudScale.y, R());
            drifting.Add(new Cloud { tr = go.transform, baseScale = go.transform.localScale, speed = 1f + (R() * 2f - 1f) * cloudSpeedJitter });

            foreach (Collider c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                clouds.Add(r);
            }
        }
    }

    // 원판 안에 고르게 퍼진 점 (반경에 sqrt를 써야 가운데로 몰리지 않음)
    private static Vector2 Random2(float u, float v)
    {
        float a = u * Mathf.PI * 2f;
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Mathf.Sqrt(v);
    }

    private void DriftClouds()
    {
        if (cloudWind == Vector2.zero) return;

        Vector3 wind = new Vector3(cloudWind.x, 0f, cloudWind.y);
        Vector3 w = wind.normalized;
        Vector3 center = new Vector3(transform.position.x, 0f, transform.position.z);
        for (int i = 0; i < drifting.Count; i++)
        {
            Cloud c = drifting[i];
            if (c.tr == null) continue;

            Vector3 p = c.tr.position + wind * (c.speed * Time.deltaTime);
            Vector3 d = new Vector3(p.x - center.x, 0f, p.z - center.z);
            float dist = d.magnitude;

            // 원판 밖으로 바람 따라 나가면: 바람 방향 성분만 뒤집어 반대편(바람이 오는 쪽)으로. 거리는 같아서 크기 0인 채로 옮겨짐
            if (dist > cloudRadius && Vector3.Dot(d, w) > 0f)
            {
                d -= 2f * Vector3.Dot(d, w) * w;
                Debug.Assert(Vector3.Dot(d, w) <= 0f && Mathf.Abs(d.magnitude - dist) < 0.01f, "[HeightSky] 구름 재활용 위치 계산 오류");
                p = new Vector3(center.x + d.x, Mathf.Lerp(cloudMinHeight, cloudMaxHeight, (float)cloudRng.NextDouble()), center.z + d.z);
                c.tr.rotation = Quaternion.Euler(0f, (float)cloudRng.NextDouble() * 360f, 0f);
            }
            c.tr.position = p;

            // 가장자리 cloudEdgeFade 안에서 0까지 작아짐: 사라지고 나타나는 순간이 안 보이게
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((cloudRadius - dist) / cloudEdgeFade));
            c.tr.localScale = c.baseScale * k;
        }
    }

    // 마지막 구간의 하늘 값(0.75 → 1)으로 넘어가는 동안 0 → 1
    private void UpdateStars(float t)
    {
        if (stars == null) return;
        float alpha = Mathf.InverseLerp((ZoneCount - 1f) / ZoneCount, 1f, t);
        stars.enabled = alpha > 0f;
        if (!stars.enabled) return;
        stars.transform.position = cam.position;
        stars.sharedMaterial.SetColor(BaseColorId, new Color(1f, 1f, 1f, alpha));
    }

    // 행성마다 appearHeight 구간의 하늘 값(z/4 → (z+1)/4)으로 넘어가는 동안 0에서 커지며 나타남. 카메라를 따라가 무한히 먼 것처럼 보임
    private void UpdatePlanets(float t)
    {
        for (int i = 0; i < planetRenderers.Length; i++)
        {
            Renderer r = planetRenderers[i];
            if (r == null) continue;
            Planet p = planets[i];
            int z = Zone(p.appearHeight);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(z / (float)ZoneCount, (z + 1f) / ZoneCount, t));
            r.enabled = k > 0f;
            if (!r.enabled) continue;
            Vector3 dir = Quaternion.Euler(-p.yawPitch.y, p.yawPitch.x, 0f) * Vector3.forward;
            r.transform.SetPositionAndRotation(cam.position + dir * planetDistance, Quaternion.identity);
            r.transform.localScale = Vector3.one * (p.size * k);
        }
    }

    private void UpdateCloud()
    {
        DriftClouds();

        bool inside = false;
        Vector3 p = cam.position;
        for (int i = 0; i < clouds.Count && !inside; i++)
            inside = clouds[i].bounds.Contains(p);  // shortcut: 회전한 구름의 축 정렬 상자라 모서리 쪽은 실제보다 넓음, 어색하면 메시 콜라이더로 검사

        cloudFog = Mathf.MoveTowards(cloudFog, inside ? 1f : 0f, Time.deltaTime / cloudFogFade);
        if (cloudFog > 0f)
        {
            RenderSettings.fog = true;
            RenderSettings.fogColor = cloudFogColor;
            RenderSettings.fogDensity = cloudFogDensity * cloudFog;
        }
        else
        {
            RenderSettings.fog = sceneFog;
            RenderSettings.fogColor = sceneFogColor;
            RenderSettings.fogDensity = sceneFogDensity;
        }
    }

    // 높이를 구간 번호 0~3으로
    private int Zone(float height) => Mathf.Clamp(Mathf.FloorToInt(height / (maxHeight / ZoneCount)), 0, ZoneCount - 1);

    private void OnDestroy()
    {
        if (sky != null) Destroy(sky);
        if (stars != null) Destroy(stars.sharedMaterial);
        RenderSettings.fog = sceneFog;
    }

    // 색을 0~1 구간에 같은 간격으로 배치
    private static Gradient Grad(params Color[] colors)
    {
        var keys = new GradientColorKey[colors.Length];
        for (int i = 0; i < colors.Length; i++)
            keys[i] = new GradientColorKey(colors[i], i / (float)(colors.Length - 1));

        var g = new Gradient();
        g.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return g;
    }

    // 값을 0~1 구간에 같은 간격으로 배치
    private static AnimationCurve Curve(params float[] values)
    {
        var keys = new Keyframe[values.Length];
        for (int i = 0; i < values.Length; i++)
            keys[i] = new Keyframe(i / (float)(values.Length - 1), values[i]);
        return new AnimationCurve(keys);
    }
}
