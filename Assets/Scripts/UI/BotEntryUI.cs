using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using HopUp.FarmEconomy;

namespace Project.UI
{
    // 봇 목록의 한 줄: 상태 문구 + 개수(−/+, 꾹 누르면 빠르게) + 씨앗 넣기·빼기·당근 받기 버튼. 넣기·빼기는 고른 개수만큼 한다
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
            minusButton.onClick.AddListener(() => ClickStep(-1));
            plusButton.onClick.AddListener(() => ClickStep(1));
            AddHold(minusButton, -1);
            AddHold(plusButton, 1);
            SetAmount(amount);
        }

        // ───────── −/+ 꾹 누르기: 0.4초 뒤부터 빠르게 반복(30개까지 약 2초) ─────────

        private const float HoldDelay = 0.4f;
        private const float HoldRepeat = 0.06f;
        private int holdStep;          // 누르고 있는 버튼의 증감(0이면 안 누름)
        private float holdNext;
        private bool holdRepeated;     // 반복이 일어났으면 손을 뗄 때 오는 클릭 한 번을 무시

        private void AddHold(Button button, int step)
        {
            HoldRelay relay = button.GetComponent<HoldRelay>();  // ??는 Unity의 가짜 null을 못 걸러서 == null로 확인
            if (relay == null) relay = button.gameObject.AddComponent<HoldRelay>();
            relay.onHold = down =>
            {
                if (down) { holdStep = step; holdNext = Time.unscaledTime + HoldDelay; holdRepeated = false; }
                else if (holdStep == step) holdStep = 0;
            };
        }

        private void ClickStep(int step)
        {
            if (!holdRepeated) SetAmount(amount + step);
            holdRepeated = false;
        }

        private void Update()
        {
            if (holdStep == 0 || Time.unscaledTime < holdNext) return;
            holdNext = Time.unscaledTime + HoldRepeat;  // 창이 열려 게임이 멈춰도 돌게 unscaled
            holdRepeated = true;
            SetAmount(amount + holdStep);
        }

        private void OnDisable() { holdStep = 0; }

        private class HoldRelay : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
        {
            public Action<bool> onHold;
            public void OnPointerDown(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) onHold?.Invoke(true); }
            public void OnPointerUp(PointerEventData e) { onHold?.Invoke(false); }
            public void OnPointerExit(PointerEventData e) { onHold?.Invoke(false); }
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
