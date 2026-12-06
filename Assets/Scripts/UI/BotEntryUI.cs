using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using HopUp.FarmEconomy;

namespace Project.UI
{
    // 봇 목록의 한 줄: 상태 문구 + 개수(−/+) + 씨앗 넣기·빼기·당근 받기 버튼. 넣기·빼기는 고른 개수만큼 한다
    public class BotEntryUI : MonoBehaviour
    {
        // shortcut: 봇에 넣을 수 있는 작물이 일반·빠른 둘뿐이라 버튼을 고정함, botAllowed 작물이 늘면 버튼을 작물 목록으로 만들기
        public static readonly string NormalSeedId = ItemIds.Seed("normal");
        public static readonly string FastSeedId = ItemIds.Seed("fast");

        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private Button normalSeedButton;
        [SerializeField] private Button fastSeedButton;
        [SerializeField] private Button collectButton;
        [SerializeField] private Button withdrawButton;
        [SerializeField] private Button minusButton;
        [SerializeField] private Button plusButton;
        [SerializeField] private TMP_Text amountText;
        [SerializeField, Range(1, BotModel.MaxSeeds)] private int amount = 10;

        public int BotIndex { get; private set; }

        public void Setup(int botIndex, Action<int, string, int> onInsertSeed, Action<int, int> onWithdraw, Action<int> onCollect)
        {
            BotIndex = botIndex;
            foreach (Button b in new[] { normalSeedButton, fastSeedButton, collectButton, withdrawButton, minusButton, plusButton })
                b.onClick.RemoveAllListeners();
            normalSeedButton.onClick.AddListener(() => onInsertSeed?.Invoke(BotIndex, NormalSeedId, amount));
            fastSeedButton.onClick.AddListener(() => onInsertSeed?.Invoke(BotIndex, FastSeedId, amount));
            withdrawButton.onClick.AddListener(() => onWithdraw?.Invoke(BotIndex, amount));
            collectButton.onClick.AddListener(() => onCollect?.Invoke(BotIndex));
            minusButton.onClick.AddListener(() => SetAmount(amount - 1));
            plusButton.onClick.AddListener(() => SetAmount(amount + 1));
            SetAmount(amount);
        }

        public void Refresh(string displayName, string status, bool canNormal, bool canFast, bool canWithdraw, bool canCollect)
        {
            nameText.text = displayName;
            statusText.text = status;
            normalSeedButton.interactable = canNormal;
            fastSeedButton.interactable = canFast;
            withdrawButton.interactable = canWithdraw;
            collectButton.interactable = canCollect;
        }

        private void SetAmount(int value)
        {
            amount = Mathf.Clamp(value, 1, BotModel.MaxSeeds);
            amountText.text = amount + "개";
            minusButton.interactable = amount > 1;
            plusButton.interactable = amount < BotModel.MaxSeeds;
        }
    }
}
