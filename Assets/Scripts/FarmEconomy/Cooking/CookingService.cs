using System;
using System.Collections.Generic;

namespace HopUp.FarmEconomy
{
    public static class EffectTypes
    {
        public const string FallProtection = "fall_protection";   // 추락 시 발판 파괴를 횟수만큼 막는다
        public const string JumpBoost = "jump_boost";             // 일정 시간 점프 높이 배율 증가
        public const string Fly = "fly";                          // 일정 시간 날기 모드
    }

    public enum CraftStatus { Success, UnknownRecipe, MissingIngredients, InventoryFull }
    public enum EatStatus { Success, NotFood, NotInInventory, EffectAtMax }

    public struct CraftResult
    {
        public CraftStatus Status;
        /// <summary>이 레시피를 처음 만들었는가(처음이면 이름·효과를 공개한다).</summary>
        public bool FirstTime;
        public RecipeDef Recipe;
    }

    /// <summary>
    /// 요리(SYS-08). 제작 순서: 재료 충분? → 결과물을 넣을 인벤토리 자리 있음? → (둘 다 통과해야) 재료 소모, 음식 생성,
    /// 처음이면 이름·효과 공개. 재료가 모자라면 MissingIngredients, 자리가 없으면 InventoryFull로 실패하고
    /// 이 두 경우 재료는 소모하지 않는다(바닥 드롭 없음).
    /// 음식 효과는 현재 "추락 방지"만 있다: 낙하 판정에서 TryConsumeFallProtection()이 true면 발판 파괴를 건너뛴다.
    /// </summary>
    public sealed class CookingService
    {
        readonly BalanceConfig cfg;
        readonly IInventory inventory;
        readonly CarrotStock stock;
        readonly HashSet<string> discovered = new HashSet<string>();

        public int FallProtectionCharges { get; private set; }

        // 시간제 효과(먹으면 시작, Tick으로 줄어든다). 저장하지 않는다.
        public float JumpBoostRemaining { get; private set; }
        public float JumpBoostMultiplier { get; private set; } = 1f;
        public float FlyRemaining { get; private set; }

        /// <summary>플레이어에게 적용할 점프 높이 배율(효과가 없으면 1).</summary>
        public float EffectiveJumpMultiplier { get { return JumpBoostRemaining > 0f ? JumpBoostMultiplier : 1f; } }
        public bool IsFlyActive { get { return FlyRemaining > 0f; } }

        public event Action<RecipeDef> Crafted;
        public event Action<RecipeDef> RecipeDiscovered;
        public event Action<int> FallProtectionChanged;
        /// <summary>시간제 효과가 시작되거나 끝났을 때.</summary>
        public event Action EffectsChanged;

        /// <param name="dropper">호환용 매개변수. 제작 결과를 바닥에 떨어뜨리지 않으므로 지금은 쓰지 않는다.</param>
        public CookingService(BalanceConfig cfg, IInventory inventory, CarrotStock stock, IItemDropper dropper)
        {
            this.cfg = cfg;
            this.inventory = inventory;
            this.stock = stock;
        }

        public IList<RecipeDef> Recipes { get { return cfg.cooking.recipes; } }
        public IReadOnlyCollection<string> DiscoveredRecipeIds { get { return discovered; } }
        public bool IsDiscovered(string recipeId) { return discovered.Contains(recipeId); }

        /// <summary>재료 하나의 보유량. 당근 재료는 CarrotStock, 그 외는 인벤토리에서 센다.</summary>
        public int CountAvailable(ItemStack ingredient)
        {
            string cropId = ItemIds.CropIdFromCarrot(ingredient.itemId);
            return cropId != null ? stock.Count(cropId) : inventory.CountOf(ingredient.itemId);
        }

        public bool CanCraft(RecipeDef recipe)
        {
            if (recipe == null) return false;
            foreach (ItemStack ing in recipe.ingredients)
                if (CountAvailable(ing) < ing.count) return false;
            return true;
        }

        /// <summary>
        /// 제작 가능 여부를 아무것도 바꾸지 않고 확인한다(제작 화면의 버튼 표시용).
        /// Success면 제작 가능성이 있음, MissingIngredients면 재료 부족, InventoryFull이면 결과물을 넣을 자리가 확실히 없음.
        /// 재료 부족과 자리 부족이 겹치면 재료 부족이 먼저 나온다.
        /// 당근이 인벤토리 아이템이면(재료를 쓰면 그 칸이 비어 자리가 생길 수 있으므로) 자리가 없어 보여도 여기서는 막지 않고,
        /// 최종 판단은 TryCraft가 한다(재료를 쓴 뒤에도 넣을 자리가 없으면 재료를 되돌리고 InventoryFull).
        /// </summary>
        public CraftStatus CheckCraftable(string recipeId)
        {
            RecipeDef recipe = cfg.FindRecipe(recipeId);
            if (recipe == null) return CraftStatus.UnknownRecipe;
            if (!CanCraft(recipe)) return CraftStatus.MissingIngredients;
            if (inventory.FreeCapacityFor(recipe.resultItemId) < 1 && !IngredientsMayFreeInventory(recipe))
                return CraftStatus.InventoryFull;
            return CraftStatus.Success;
        }

        // 재료가 인벤토리에 들어 있어서, 쓰면 칸이 비어 결과물이 들어갈 자리가 생길 수 있는가
        bool IngredientsMayFreeInventory(RecipeDef recipe)
        {
            foreach (ItemStack ing in recipe.ingredients)
            {
                if (ItemIds.CropIdFromCarrot(ing.itemId) == null) return true;   // 당근이 아닌 재료는 인벤토리에서 센다
                if (stock.UsesInventory) return true;                              // 플레이어 당근은 인벤토리 아이템이다
            }
            return false;
        }

        public CraftResult TryCraft(string recipeId)
        {
            var result = new CraftResult();
            RecipeDef recipe = cfg.FindRecipe(recipeId);
            result.Recipe = recipe;

            result.Status = CheckCraftable(recipeId);
            if (result.Status != CraftStatus.Success) return result;   // 실패하면 재료를 건드리지 않는다

            foreach (ItemStack ing in recipe.ingredients)
            {
                string cropId = ItemIds.CropIdFromCarrot(ing.itemId);
                if (cropId != null) stock.TryRemove(cropId, ing.count);
                else inventory.TryRemove(ing.itemId, ing.count);
            }

            if (inventory.TryAdd(recipe.resultItemId, 1) < 1)
            {
                // 사전 확인을 통과했는데도 못 넣은 경우(인벤토리 구현 오류 등): 재료를 되돌리고 실패 처리
                RefundIngredients(recipe);
                result.Status = CraftStatus.InventoryFull;
                return result;
            }

            result.FirstTime = discovered.Add(recipe.id);
            result.Status = CraftStatus.Success;

            var crafted = Crafted;
            if (crafted != null) crafted(recipe);
            if (result.FirstTime)
            {
                var found = RecipeDiscovered;
                if (found != null) found(recipe);
            }
            return result;
        }

        void RefundIngredients(RecipeDef recipe)
        {
            foreach (ItemStack ing in recipe.ingredients)
            {
                string cropId = ItemIds.CropIdFromCarrot(ing.itemId);
                if (cropId != null) stock.Add(cropId, ing.count);
                else inventory.TryAdd(ing.itemId, ing.count);
            }
        }

        /// <summary>손에 든 음식을 먹는다(좌클릭). 효과가 이미 최대치면 음식을 소모하지 않는다.</summary>
        public EatStatus TryEat(string foodItemId)
        {
            RecipeDef recipe = FindByResult(foodItemId);
            if (recipe == null) return EatStatus.NotFood;
            if (inventory.CountOf(foodItemId) < 1) return EatStatus.NotInInventory;

            EffectDef eff = recipe.effect;
            if (eff != null && eff.type == EffectTypes.FallProtection)
            {
                int max = cfg.cooking.maxFallProtectionCharges;
                if (FallProtectionCharges >= max) return EatStatus.EffectAtMax;
                inventory.TryRemove(foodItemId, 1);
                SetCharges(Math.Min(max, FallProtectionCharges + Math.Max(1, eff.charges)));
                return EatStatus.Success;
            }

            inventory.TryRemove(foodItemId, 1);

            // 시간제 효과: 이미 켜져 있으면 남은 시간을 처음 길이로 다시 채운다(겹쳐 쌓이지 않는다)
            if (eff != null && eff.type == EffectTypes.JumpBoost)
            {
                JumpBoostRemaining = Math.Max(0f, eff.durationSeconds);
                JumpBoostMultiplier = Math.Max(1f, eff.multiplier);
                RaiseEffectsChanged();
            }
            else if (eff != null && eff.type == EffectTypes.Fly)
            {
                FlyRemaining = Math.Max(0f, eff.durationSeconds);
                RaiseEffectsChanged();
            }
            return EatStatus.Success;
        }

        /// <summary>시간제 효과를 deltaSeconds만큼 줄인다. EconomyHub.Update에서 매 프레임 호출한다.</summary>
        public void Tick(float deltaSeconds)
        {
            if (deltaSeconds <= 0f) return;
            bool changed = false;
            if (JumpBoostRemaining > 0f)
            {
                JumpBoostRemaining -= deltaSeconds;
                if (JumpBoostRemaining <= 0f)
                {
                    JumpBoostRemaining = 0f;
                    JumpBoostMultiplier = 1f;
                    changed = true;
                }
            }
            if (FlyRemaining > 0f)
            {
                FlyRemaining -= deltaSeconds;
                if (FlyRemaining <= 0f)
                {
                    FlyRemaining = 0f;
                    changed = true;
                }
            }
            if (changed) RaiseEffectsChanged();
        }

        void RaiseEffectsChanged()
        {
            var handler = EffectsChanged;
            if (handler != null) handler();
        }

        /// <summary>낙하 판정(이성재님)이 호출: 방지 효과가 있으면 1회 소진하고 true.</summary>
        public bool TryConsumeFallProtection()
        {
            if (FallProtectionCharges <= 0) return false;
            SetCharges(FallProtectionCharges - 1);
            return true;
        }

        RecipeDef FindByResult(string itemId)
        {
            if (itemId == null) return null;
            foreach (RecipeDef r in cfg.cooking.recipes)
                if (r.resultItemId == itemId) return r;
            return null;
        }

        void SetCharges(int value)
        {
            FallProtectionCharges = value;
            var handler = FallProtectionChanged;
            if (handler != null) handler(value);
        }

        public void RestoreState(IEnumerable<string> discoveredIds, int charges)
        {
            discovered.Clear();
            if (discoveredIds != null)
                foreach (string id in discoveredIds)
                    if (cfg.FindRecipe(id) != null) discovered.Add(id);
            FallProtectionCharges = Math.Max(0, Math.Min(charges, cfg.cooking.maxFallProtectionCharges));
            JumpBoostRemaining = 0f;
            JumpBoostMultiplier = 1f;
            FlyRemaining = 0f;
            var handler = FallProtectionChanged;
            if (handler != null) handler(FallProtectionCharges);
        }
    }
}
