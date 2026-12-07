using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 맞았을 때 화면 가장자리가 빨개졌다가 사라지는 효과
///
/// GameSystems 오브젝트에 붙입니다. Canvas와 이미지는 스크립트가 직접 만들어서 따로 만들 필요 없음.
/// Player는 비워 두면 씬에서 PlayerController를 자동으로 찾습니다.
///
/// [소리] 맞았을 때(새/운석 칸 구분)와 낙하로 발판이 부서질 때, Inspector에 넣은 소리를 2D로 재생.
///        볼륨은 설정창 효과음(SFX) 슬라이더에 연결됨. 낙하 소리는 Flash On Fall 체크와 상관없음.
///
/// [빨개지는 때]
///  - 장애물(새·운석)에 맞아 밀려날 때 (PlayerController.Knocked)
///  - 낙하 거리가 Penalty Distance(10m) 이상으로 착지했을 때 (FallController.HardFallLanded)
///    → Flash On Fall 체크를 끄면 낙하 때는 안 빨개짐
/// </summary>
public class HitFlashUI : MonoBehaviour
{
    [Header("참조")]
    [SerializeField, Tooltip("비워 두면 씬에서 자동으로 찾음")]
    private PlayerController player;

    [Header("소리 (비워 두면 소리 없음)")]   // [소리]
    [SerializeField, Tooltip("새에 맞았을 때")]
    private AudioClip birdHitSound;   // [소리]
    [SerializeField, Range(0f, 1f)] private float birdHitVolume = 1f;   // [소리]
    [SerializeField, Tooltip("운석에 맞았을 때")]
    private AudioClip meteorHitSound;   // [소리]
    [SerializeField, Range(0f, 1f)] private float meteorHitVolume = 1f;   // [소리]
    [SerializeField, Tooltip("10m 이상 낙하해서 발판이 부서질 때")]
    private AudioClip fallBreakSound;   // [소리]
    [SerializeField, Range(0f, 1f)] private float fallBreakVolume = 1f;   // [소리]

    [Header("효과")]
    [SerializeField, Tooltip("체크를 끄면 10m 이상 낙하 때는 빨개지지 않음 (장애물에 맞았을 때는 그대로)")]
    private bool flashOnFall = true;
    [SerializeField, Range(0f, 1f), Tooltip("가장 진할 때의 빨간색 진하기 (0 투명 ~ 1 불투명)")]
    private float intensity = 0.5f;
    [SerializeField, Range(0.02f, 0.5f), Tooltip("가장자리 두께 (화면 크기 대비 비율). 0.12 = 약 12%")]
    private float thickness = 0.12f;
    [SerializeField, Min(0.05f), Tooltip("사라지는 데 걸리는 시간(초)")]
    private float duration = 0.5f;
    [SerializeField] private Color color = new Color(0.9f, 0f, 0f, 1f);
    [SerializeField, Tooltip("UI가 겹칠 때 숫자가 클수록 위에 보임")]
    private int sortingOrder = 100;

    private RawImage image;
    private Texture2D texture;
    private float timeLeft;

    private FallController fall;
    private bool subscribed;
    private AudioSource audioSource;   // [소리] 2D 재생용

    private void Awake()
    {
        BuildUI();

        audioSource = gameObject.AddComponent<AudioSource>();   // [소리]
        audioSource.playOnAwake = false;   // [소리]
        audioSource.spatialBlend = 0f;   // [소리] 2D: 내가 맞은 소리라 위치감 불필요
    }

    private void Update()
    {
        if (!subscribed) TrySubscribe();

        if (timeLeft > 0f)
        {
            // 일시정지(timeScale 0) 중에도 사라지도록 unscaled 사용
            timeLeft -= Time.unscaledDeltaTime;
            SetAlpha(Mathf.Clamp01(timeLeft / duration) * intensity);
        }
    }

    private void OnDestroy()
    {
        if (player != null) player.Knocked -= OnKnocked;
        if (fall != null) fall.HardFallLanded -= OnHardFall;
        if (fall != null) fall.FallPlatformBroken -= OnFallPlatformBroken;   // [소리]
        if (texture != null) Destroy(texture);
    }

    private void TrySubscribe()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerController>();
            if (player == null) return;
        }

        player.Knocked += OnKnocked;

        fall = player.GetComponent<FallController>();
        if (fall != null) fall.HardFallLanded += OnHardFall;
        if (fall != null) fall.FallPlatformBroken += OnFallPlatformBroken;   // [소리]

        subscribed = true;
    }

    private void OnKnocked(PlayerController.KnockSource source)   // [소리]
    {
        Flash();

        // [소리] 새/운석에 따라 다른 소리
        if (source == PlayerController.KnockSource.Bird)
            PlaySound(birdHitSound, birdHitVolume);
        else if (source == PlayerController.KnockSource.Meteor)
            PlaySound(meteorHitSound, meteorHitVolume);
    }

    // [소리] 낙하로 발판이 부서질 때 (화면 효과의 Flash On Fall 체크와는 상관없이 남)
    private void OnFallPlatformBroken()
    {
        PlaySound(fallBreakSound, fallBreakVolume);
    }

    // [소리] 설정창 효과음(SFX) 볼륨을 곱해서 재생
    private void PlaySound(AudioClip clip, float volume)
    {
        if (clip == null || audioSource == null) return;
        audioSource.PlayOneShot(clip, volume * Project.Core.GameSettings.SfxVolume);
    }

    private void OnHardFall()
    {
        if (flashOnFall) Flash();
    }

    private void Flash()
    {
        timeLeft = duration;
        SetAlpha(intensity);
    }

    private void SetAlpha(float a)
    {
        if (image == null) return;
        Color c = color;
        c.a = a;
        image.color = c;
    }

    // Canvas + 테두리 이미지를 코드로 만듦
    private void BuildUI()
    {
        GameObject canvasGo = new GameObject("HitFlashCanvas");
        canvasGo.transform.SetParent(transform, false);

        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        GameObject imageGo = new GameObject("Vignette");
        imageGo.transform.SetParent(canvasGo.transform, false);

        RectTransform rt = imageGo.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        image = imageGo.AddComponent<RawImage>();
        image.raycastTarget = false;   // 클릭을 가로채지 않음
        texture = BuildTexture();
        image.texture = texture;
        SetAlpha(0f);
    }

    // 가운데는 투명, 가장자리로 갈수록 진해지는 테두리 텍스처
    private Texture2D BuildTexture()
    {
        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size;
                float v = (y + 0.5f) / size;
                float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));   // 가장자리 0 ~ 가운데 0.5
                float t = Mathf.Clamp01(1f - edge / thickness);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, t * t));
            }
        }

        tex.Apply();
        return tex;
    }
}
