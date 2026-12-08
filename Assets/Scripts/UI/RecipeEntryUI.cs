using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using HopUp.FarmEconomy;

namespace Project.UI
{
    public class RecipeEntryUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text effectText;
        [SerializeField] private TMP_Text ingredientsText;
        [SerializeField] private Button craftButton;
        [SerializeField] private TMP_Text craftButtonLabel;

        [Header("제작 버튼 모양 (두 그림을 모두 넣었을 때만 바꿈)")]
        [SerializeField] private Sprite craftableSprite;
        [SerializeField] private Sprite blockedSprite;
        [SerializeField] private Color craftableColor = Color.white;
        [SerializeField] private Color blockedColor = Color.white;
        [SerializeField] private Color craftableTextColor = Color.white;
        [SerializeField] private Color blockedTextColor = Color.white;

        public RecipeDef Recipe { get; private set; }

        public void Setup(RecipeDef recipe, Action<RecipeDef> onCraft)
        {
            Recipe = recipe;
            craftButton.onClick.RemoveAllListeners();
            craftButton.onClick.AddListener(() => onCraft?.Invoke(Recipe));
        }

        public void Refresh(string displayName, string effect, string ingredients, bool canCraft)
        {
            nameText.text = displayName;
            effectText.text = effect;
            ingredientsText.text = ingredients;

            // 재료가 모자라면 제작 불가로 표시하고 누를 수 없게 함
            craftButton.interactable = canCraft;
            craftButtonLabel.text = canCraft ? "제작" : "제작 불가";

            // 만들 수 있으면 강조 버튼(주황 + 남색 굵은 글씨), 아니면 유리 버튼
            if (craftableSprite != null && blockedSprite != null && craftButton.targetGraphic is Image buttonImage)
            {
                buttonImage.sprite = canCraft ? craftableSprite : blockedSprite;
                buttonImage.color = canCraft ? craftableColor : blockedColor;
                craftButtonLabel.color = canCraft ? craftableTextColor : blockedTextColor;
                craftButtonLabel.fontStyle = canCraft
                    ? craftButtonLabel.fontStyle | FontStyles.Bold
                    : craftButtonLabel.fontStyle & ~FontStyles.Bold;
            }

            // 색을 정한 뒤에 투명도를 줘야 흐리게 보임
            craftButtonLabel.alpha = canCraft ? 1f : 0.5f;
        }
    }
}