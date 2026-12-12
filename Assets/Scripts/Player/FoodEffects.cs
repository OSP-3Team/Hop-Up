using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Project.Inventory;
using Project.UI;

namespace HopUp.FarmEconomy
{
    /// <summary>
    /// 먹은 음식의 시간제 효과를 플레이어에게 적용한다(Player 오브젝트에 붙는다, 아래 FoodEffectBootstrap이 자동으로 붙여 준다).
    /// - 점프력 증가(jump_boost): PlayerController.JumpHeightMultiplier를 효과 동안 올린다.
    /// - 날기(fly): PlayerController.SetFlyMode(true)를 효과 동안 켠다(Space 상승 / Left Shift 하강).
    /// 추락 방지(fall_protection)는 FallController가 직접 CookingService를 읽으므로 여기서 다루지 않는다.
    /// </summary>
    public sealed class FoodEffectApplier : MonoBehaviour
    {
        /// <summary>음식으로 날 때 상승 속도 배율(0.5 = 절반). 하강·수평 이동은 그대로.</summary>
        const float FoodFlyAscendMultiplier = 0.5f;

        PlayerController player;
        bool flyApplied;

        void Awake()
        {
            player = GetComponent<PlayerController>();
        }

        void Update()
        {
            EconomyHub hub = EconomyHub.Instance;
            if (player == null || hub == null || hub.Cooking == null) return;

            CookingService cooking = hub.Cooking;
            player.JumpHeightMultiplier = cooking.EffectiveJumpMultiplier;

            bool wantFly = cooking.IsFlyActive;
            if (wantFly != flyApplied)
            {
                player.FlyAscendMultiplier = wantFly ? FoodFlyAscendMultiplier : 1f;
                player.SetFlyMode(wantFly);
                flyApplied = wantFly;
            }
        }

        void OnDisable()
        {
            if (player == null) return;
            player.JumpHeightMultiplier = 1f;
            if (flyApplied)
            {
                player.FlyAscendMultiplier = 1f;
                player.SetFlyMode(false);
            }
            flyApplied = false;
        }
    }

    /// <summary>
    /// 음식을 손에 들고 좌클릭하면 먹는다(CookingService.TryEat).
    /// 커서가 잠겨 있을 때만 동작한다(창이 열렸거나 에디터에서 Esc로 커서를 풀었을 때는 무시).
    /// </summary>
    public sealed class FoodEatInteractor : MonoBehaviour
    {
        [SerializeField] Hotbar hotbar;

        bool wasLocked;

        void Awake()
        {
            if (hotbar == null) hotbar = FindAnyObjectByType<Hotbar>();
        }

        void Update()
        {
            bool locked = Cursor.lockState == CursorLockMode.Locked;
            bool gameplay = locked && wasLocked;
            wasLocked = locked;
            if (!gameplay) return;

            if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return;

            EconomyHub hub = EconomyHub.Instance;
            if (hub == null || hub.Cooking == null || hotbar == null) return;

            ItemData held = hotbar.HeldItem;
            if (held == null || held.category != ItemCategory.Food) return;

            RecipeDef recipe = FindRecipeByResult(hub, held.id);
            EatStatus result = hub.Cooking.TryEat(held.id);
            switch (result)
            {
                case EatStatus.Success:
                    GameNotice.Show(held.displayName + " 먹음! " + Describe(recipe != null ? recipe.effect : null));
                    break;
                case EatStatus.EffectAtMax:
                    GameNotice.Show("이 효과는 더 쌓을 수 없어요");
                    break;
            }
        }

        static RecipeDef FindRecipeByResult(EconomyHub hub, string itemId)
        {
            foreach (RecipeDef r in hub.Config.cooking.recipes)
                if (r.resultItemId == itemId) return r;
            return null;
        }

        static string Describe(EffectDef effect)
        {
            if (effect == null) return "";
            switch (effect.type)
            {
                case EffectTypes.FallProtection: return "(추락 방지 +" + effect.charges + "회)";
                case EffectTypes.JumpBoost: return "(점프력 증가 " + effect.durationSeconds.ToString("0.#") + "초)";
                case EffectTypes.Fly: return "(" + effect.durationSeconds.ToString("0.#") + "초간 날 수 있어요)";
            }
            return "";
        }
    }

    /// <summary>
    /// 씬이 열릴 때 Player에 위 두 컴포넌트가 없으면 자동으로 붙인다.
    /// 씬·프리팹 파일을 수정하지 않으므로 팀원과 병합 충돌이 생기지 않는다.
    /// </summary>
    static class FoodEffectBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Attach();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Attach();
        }

        static void Attach()
        {
            PlayerController p = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
            if (p == null) return;
            GameObject go = p.gameObject;
            if (go.GetComponent<FoodEffectApplier>() == null) go.AddComponent<FoodEffectApplier>();
            if (go.GetComponent<FoodEatInteractor>() == null) go.AddComponent<FoodEatInteractor>();
        }
    }
}
