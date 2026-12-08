using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Project.Inventory
{
    public class InventorySlotUI : MonoBehaviour
    {
        [SerializeField] private Image iconImage;
        [SerializeField] private TMP_Text countText;
        [SerializeField] private TMP_Text keyLabelText;
        [SerializeField] private Outline selectionOutline;

        [Header("선택 표시 그림 (둘 다 넣으면 테두리 대신 바탕 그림을 바꿈)")]
        [SerializeField, Tooltip("비우면 이 오브젝트의 Image를 씀")] private Image background;
        [SerializeField] private Sprite normalSprite;
        [SerializeField] private Sprite selectedSprite;

        // 슬롯 내용에 맞게 아이콘과 개수를 그림
        public void Refresh(InventorySlot slot)
        {
            if (slot == null || slot.IsEmpty)
            {
                iconImage.enabled = false;
                countText.text = string.Empty;
                return;
            }

            iconImage.enabled = true;
            iconImage.sprite = slot.item.icon;
            countText.text = slot.count > 1 ? slot.count.ToString() : string.Empty;
        }

        // 칸 번호 표시: 인덱스 0~8 → 1~9, 인덱스 9 → 0
        public void SetKeyLabel(int index)
        {
            if (keyLabelText == null) return;
            keyLabelText.text = ((index + 1) % 10).ToString();
        }

        // 선택된 칸 표시: 선택 그림이 정해져 있으면 바탕 그림을 바꾸고, 아니면 테두리를 켬
        public void SetSelected(bool selected)
        {
            if (normalSprite != null && selectedSprite != null)
            {
                if (background == null) background = GetComponent<Image>();
                if (background != null) background.sprite = selected ? selectedSprite : normalSprite;
                if (selectionOutline != null) selectionOutline.enabled = false;
                return;
            }

            if (selectionOutline == null) return;
            selectionOutline.enabled = selected;
        }
    }
}