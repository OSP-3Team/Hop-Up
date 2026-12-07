using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Project.UI
{
    /// <summary>
    /// 메인 메뉴용 글씨 버튼: 상자 없이 글씨만 보이고,
    /// 마우스를 올리면 글씨가 당근 주황색으로 바뀌며 왼쪽에 작은 마름모 표시가 나타난다.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class MenuTextButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField, Tooltip("비우면 자식에서 자동으로 찾음")] private TMP_Text label;
        [SerializeField] private Color normalColor = new Color32(0xF7, 0xF4, 0xEC, 0xFF);   // 크림색
        [SerializeField] private Color hoverColor = new Color32(0xF0, 0x89, 0x2B, 0xFF);    // 당근 주황
        [SerializeField] private Color disabledColor = new Color32(0xF7, 0xF4, 0xEC, 0x59); // 흐린 크림색

        [Header("마름모 표시")]
        [SerializeField, Tooltip("마름모 한 변 길이(픽셀)")] private float markerSize = 12f;
        [SerializeField, Tooltip("버튼 왼쪽 끝에서 마름모 중심까지 거리(픽셀)")] private float markerX = 12f;

        private Button button;
        private Image marker;
        private bool hovered;
        // 상태가 바뀔 때만 다시 칠하기 위한 이전 상태 (-1 = 아직 안 칠함)
        private int lastState = -1;

        private void Awake()
        {
            button = GetComponent<Button>();
            if (label == null) label = GetComponentInChildren<TMP_Text>();
            marker = CreateMarker();
        }

        private void OnDisable()
        {
            hovered = false;
            lastState = -1;
        }

        public void OnPointerEnter(PointerEventData eventData) => hovered = true;
        public void OnPointerExit(PointerEventData eventData) => hovered = false;

        private void LateUpdate()
        {
            // 0 = 평소, 1 = 마우스 올림, 2 = 누를 수 없음 (저장 파일 없는 이어하기 등)
            int state = !button.interactable ? 2 : (hovered ? 1 : 0);
            if (state == lastState) return;
            lastState = state;

            if (label != null)
                label.color = state == 2 ? disabledColor : (state == 1 ? hoverColor : normalColor);
            marker.enabled = state == 1;
        }

        // 버튼 왼쪽에 45도 돌린 작은 정사각형(마름모)을 만든다. 처음엔 숨겨 둠
        private Image CreateMarker()
        {
            var go = new GameObject("Marker", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(transform, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(markerSize, markerSize);
            rt.anchoredPosition = new Vector2(markerX, 0f);
            rt.localRotation = Quaternion.Euler(0f, 0f, 45f);

            var img = go.GetComponent<Image>();
            img.color = hoverColor;
            img.raycastTarget = false;
            img.enabled = false;
            return img;
        }
    }
}