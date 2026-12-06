using UnityEngine;

namespace Project.Inventory
{
    public class HeldItemView : MonoBehaviour
    {
        [SerializeField] private InventoryManager inventory;
        [SerializeField] private Hotbar hotbar;

        [SerializeField, Tooltip("손 위치. 플레이어 카메라의 자식 오브젝트로 둔다")]
        private Transform holdPoint;

        [SerializeField] private float placeholderSize = 0.2f;
        [SerializeField, Tooltip("아이템을 들면 숨길 손 뼈 (예: LowerArm.R). 비우면 손을 숨기지 않는다")]
        private Transform handBone;

        [SerializeField, Tooltip("Hand Bone이 비어 있으면 플레이어에서 이 이름의 뼈를 자동으로 찾는다 (켜져 있는 모델만)")]
        private string handBoneName = "LowerArm.R";

        private Vector3 handOriginalScale = Vector3.one;

        private ItemData shownItem;
        private GameObject shownObject;

        private void Awake()
        {
            // 캐릭터 모델이 바뀌면 연결이 끊기므로, 비어 있으면 이름으로 찾는다
            if (handBone == null && holdPoint != null && !string.IsNullOrEmpty(handBoneName))
            {
                // 켜져 있는 오브젝트만 찾음 (꺼져 있는 예비 모델의 뼈는 제외)
                foreach (Transform t in holdPoint.root.GetComponentsInChildren<Transform>())
                {
                    if (t.name == handBoneName)
                    {
                        handBone = t;
                        break;
                    }
                }

                if (handBone == null)
                    Debug.LogWarning($"[HeldItemView] '{handBoneName}' 뼈를 찾지 못해 손을 숨기지 않습니다", this);
            }

            if (handBone != null) handOriginalScale = handBone.localScale;
        }

        private void OnEnable()
        {
            hotbar.OnSelectionChanged += OnSelectionChanged;
            inventory.OnInventoryChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            hotbar.OnSelectionChanged -= OnSelectionChanged;
            inventory.OnInventoryChanged -= Refresh;
            Clear();
        }

        // 애니메이션이 뼈를 움직인 뒤에 크기를 덮어써야 하므로 LateUpdate에서 처리
        private void LateUpdate()
        {
            if (handBone == null) return;
            handBone.localScale = shownItem != null ? Vector3.one * 0.0001f : handOriginalScale;
        }

        private void OnSelectionChanged(int index)
        {
            Refresh();
        }

        // 손에 든 아이템이 바뀐 경우에만 다시 만듦
        private void Refresh()
        {
            ItemData held = hotbar.HeldItem;
            if (held == shownItem) return;

            Clear();
            shownItem = held;
            if (held == null) return;

            if (held.heldPrefab != null)
            {
                shownObject = Instantiate(held.heldPrefab, holdPoint);
                shownObject.transform.localPosition = Vector3.zero;
                shownObject.transform.localRotation = Quaternion.identity;
            }
            else
            {
                shownObject = CreatePlaceholder(held);
            }
        }

        private void Clear()
        {
            if (shownObject != null) Destroy(shownObject);
            shownObject = null;
            shownItem = null;
        }

        private GameObject CreatePlaceholder(ItemData item)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = "HeldPlaceholder";
            obj.transform.SetParent(holdPoint, false);
            obj.transform.localScale = Vector3.one * placeholderSize;

            // 손에 든 물체가 충돌에 영향을 주지 않게 콜라이더 제거
            Destroy(obj.GetComponent<Collider>());

            obj.GetComponent<Renderer>().material.color = GetPlaceholderColor(item.category);
            return obj;
        }

        private static Color GetPlaceholderColor(ItemCategory category)
        {
            switch (category)
            {
                case ItemCategory.Platform:   return new Color(0.6f, 0.6f, 0.65f); // 회색
                case ItemCategory.Seed:       return new Color(0.3f, 0.8f, 0.3f);  // 초록
                case ItemCategory.Ingredient: return new Color(0.95f, 0.65f, 0.2f); // 주황
                case ItemCategory.Food:       return new Color(0.9f, 0.3f, 0.3f);  // 빨강
                case ItemCategory.Decor:      return new Color(0.5f, 0.4f, 0.9f);  // 보라
                default:                      return Color.white;
            }
        }
    }
}