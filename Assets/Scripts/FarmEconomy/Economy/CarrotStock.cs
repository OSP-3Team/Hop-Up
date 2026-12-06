using System;
using System.Collections.Generic;

namespace HopUp.FarmEconomy
{
    /// <summary>
    /// 당근 창고(작물 ID별 개수).
    /// - 기본 생성자: 이 클래스가 직접 센다 (봇이 가진 당근, 테스트).
    /// - 인벤토리 생성자: 플레이어 당근을 인벤토리의 carrot_{작물} 아이템으로 넣고 뺀다 (UI-04 당근 아이템화).
    /// 수확·판매·요리·봇 수령·UI는 어느 방식인지 몰라도 같은 방법으로 쓴다.
    /// </summary>
    public sealed class CarrotStock
    {
        readonly Dictionary<string, int> counts = new Dictionary<string, int>();
        readonly IInventory inventory;   // null이면 직접 센다
        readonly List<string> cropIds;   // 인벤토리 방식에서 Total을 셀 작물 목록

        public event Action Changed;

        public CarrotStock() { }

        /// <summary>플레이어용: 당근을 인벤토리 아이템(carrot_{작물})으로 보관한다.</summary>
        public CarrotStock(IInventory inventory, IEnumerable<string> cropIds)
        {
            this.inventory = inventory;
            this.cropIds = cropIds != null ? new List<string>(cropIds) : new List<string>();
        }

        /// <summary>인벤토리에 보관하는 창고인지 (플레이어 창고면 true)</summary>
        public bool UsesInventory { get { return inventory != null; } }

        public int Total
        {
            get
            {
                int sum = 0;
                if (inventory != null)
                {
                    foreach (string id in cropIds) sum += Count(id);
                }
                else
                {
                    foreach (int n in counts.Values) sum += n;
                }
                return sum;
            }
        }

        public int Count(string cropId)
        {
            if (string.IsNullOrEmpty(cropId)) return 0;
            if (inventory != null) return inventory.CountOf(ItemIds.Carrot(cropId));

            int n;
            return counts.TryGetValue(cropId, out n) ? n : 0;
        }

        /// <summary>이 당근을 지금 더 넣을 수 있는 개수. 직접 세는 창고는 제한이 없다.</summary>
        public int FreeCapacityFor(string cropId)
        {
            if (string.IsNullOrEmpty(cropId)) return 0;
            return inventory != null ? inventory.FreeCapacityFor(ItemIds.Carrot(cropId)) : int.MaxValue;
        }

        /// <summary>당근을 넣고, 실제로 넣은 개수를 반환한다 (인벤토리에 자리가 모자라면 들어가는 만큼만).</summary>
        public int Add(string cropId, int amount)
        {
            if (string.IsNullOrEmpty(cropId) || amount <= 0) return 0;

            int added;
            if (inventory != null)
            {
                added = inventory.TryAdd(ItemIds.Carrot(cropId), amount);
            }
            else
            {
                counts[cropId] = Count(cropId) + amount;
                added = amount;
            }

            if (added > 0) Raise();
            return added;
        }

        /// <summary>count개가 모두 있을 때만 빼고 true. 모자라면 아무것도 빼지 않고 false.</summary>
        public bool TryRemove(string cropId, int count)
        {
            if (count < 0 || Count(cropId) < count) return false;
            if (count == 0) return true;

            if (inventory != null)
            {
                int removed = inventory.TryRemove(ItemIds.Carrot(cropId), count);
                if (removed > 0) Raise();
                return removed == count;
            }

            int left = Count(cropId) - count;
            if (left == 0) counts.Remove(cropId);
            else counts[cropId] = left;
            Raise();
            return true;
        }

        /// <summary>저장용 복사본(0개인 항목은 빼고). 인벤토리 방식은 인벤토리 세이브에 들어가므로 빈 값.</summary>
        public Dictionary<string, int> Snapshot()
        {
            var copy = new Dictionary<string, int>();
            if (inventory != null) return copy;

            foreach (KeyValuePair<string, int> kv in counts)
                if (kv.Value > 0) copy[kv.Key] = kv.Value;
            return copy;
        }

        /// <summary>
        /// 불러오기. 인벤토리 방식은 인벤토리 세이브가 기준이라 아무것도 하지 않는다
        /// (예전 세이브에 남은 창고 당근은 옮기지 않음).
        /// </summary>
        public void Restore(IDictionary<string, int> data)
        {
            if (inventory != null)
            {
                Raise(); // 화면만 새로고침
                return;
            }

            counts.Clear();
            if (data != null)
                foreach (KeyValuePair<string, int> kv in data)
                    if (!string.IsNullOrEmpty(kv.Key) && kv.Value > 0) counts[kv.Key] = kv.Value;
            Raise();
        }

        void Raise()
        {
            var handler = Changed;
            if (handler != null) handler();
        }
    }
}