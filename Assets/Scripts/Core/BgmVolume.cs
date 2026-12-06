using UnityEngine;

namespace Project.Core
{
    /// <summary>
    /// 배경음악 AudioSource의 볼륨을 설정 창의 "배경음악" 값에 맞춘다. (UI-08)
    /// 실제 볼륨 = AudioSource에 정해 둔 원래 볼륨 × GameSettings.BgmVolume
    /// 마스터 볼륨은 AudioListener.volume으로 모든 소리에 따로 적용되므로 여기서는 곱하지 않는다.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class BgmVolume : MonoBehaviour
    {
        [SerializeField, Tooltip("켜면 ESC 일시정지 중에도 배경음악이 계속 나온다 (효과음만 멈춤)")]
        private bool playDuringPause = true;

        private AudioSource source;
        private float baseVolume;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            baseVolume = source.volume; // Inspector에 정해 둔 볼륨(예: 0.5)을 기준으로 삼음
            source.ignoreListenerPause = playDuringPause;
        }

        private void OnEnable()
        {
            GameSettings.Changed += Apply; // 설정 슬라이더를 움직이면 바로 반영
            Apply();
        }

        private void OnDisable()
        {
            GameSettings.Changed -= Apply;
        }

        private void Apply()
        {
            if (source == null) return;
            source.volume = baseVolume * GameSettings.BgmVolume;
        }
    }
}