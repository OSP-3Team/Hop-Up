using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Project.EditorTools
{
    /// <summary>
    /// 선택한 UI 창에 '밤하늘 유리판' 스타일을 한 번에 입히는 에디터 메뉴.
    /// 슬라이더·드롭다운·토글·버튼·글씨·판을 종류별로 찾아 그림과 색을 바꾼다.
    /// 그림은 Assets/Textures/UIStyle 폴더에 있어야 한다.
    /// </summary>
    public static class NightGlassStyler
    {
        private const string Folder = "Assets/Textures/UIStyle/";

        // 색 모음 (스타일 B)
        private static readonly Color Cream = Hex("F7F4EC");
        private static readonly Color Gold = Hex("E8C27A");
        private static readonly Color Orange = Hex("F0892B");
        private static readonly Color Navy = Hex("14203A");
        private static readonly Color Dim = new Color(0.02f, 0.03f, 0.09f, 0.8f);

        // 이 프로젝트는 리니어 색 공간이라 옅은 반투명색이 훨씬 밝게 보인다.
        // 그래서 '남색 창 위에 얹었을 때 보일 색'을 거의 불투명하게 직접 지정한다.
        private static readonly Color Track = new Color(0.204f, 0.231f, 0.286f, 1f);      // 슬라이더 홈
        private static readonly Color ScrollTrack = new Color(0.15f, 0.17f, 0.24f, 1f);  // 목록 스크롤 홈
        private static readonly Color ScrollGrip = new Color(0.31f, 0.43f, 0.55f, 1f);   // 목록 스크롤 손잡이
        private static readonly Color Warn = Hex("FF7B7B");                                // 코인 부족 등 경고 글씨
        private static readonly Color AreaTint = new Color(0.78f, 0.85f, 0.95f, 1f);      // 창 안의 큰 구역: 유리 칸을 살짝 어둡게

        // 그림 이름 → 9-slice 테두리 두께(픽셀). 0이면 늘이지 않는 그림
        private static readonly Dictionary<string, int> SpriteBorders = new Dictionary<string, int>
        {
            { "UI_GlassPanel", 52 }, { "UI_GlassField", 26 }, { "UI_GlassFieldOn", 26 }, { "UI_Round", 26 }, { "UI_Pill", 31 },
            { "UI_Knob", 0 }, { "UI_Check", 0 }, { "UI_CheckOn", 0 }, { "UI_Chevron", 0 }, { "UI_Star", 0 },
        };

        [MenuItem("Tools/Hop-Up/선택한 창에 밤하늘 스타일 입히기")]
        private static void ApplyToSelection()
        {
            GameObject root = Selection.activeGameObject;
            if (root == null)
            {
                EditorUtility.DisplayDialog("밤하늘 스타일", "스타일을 입힐 창(최상위 오브젝트)을 Hierarchy에서 선택해 주세요.", "확인");
                return;
            }

            if (!PrepareSprites()) return;

            Undo.RegisterFullObjectHierarchyUndo(root, "밤하늘 스타일 입히기");
            var log = new StringBuilder();
            var handled = new HashSet<Graphic>(); // 슬라이더 등에서 이미 바꾼 그림은 '판' 규칙에서 건너뜀

            var skipped = new HashSet<string>(); // 안에 들어 있는 다른 프리팹 (따로 열어서 실행해야 함)

            foreach (Slider s in Own(root.GetComponentsInChildren<Slider>(true), skipped)) StyleSlider(s, handled, log);
            foreach (TMP_Dropdown d in Own(root.GetComponentsInChildren<TMP_Dropdown>(true), skipped)) StyleDropdown(d, handled, log);
            foreach (Toggle t in Own(root.GetComponentsInChildren<Toggle>(true), skipped))
                if (t.GetComponentInParent<TMP_Dropdown>(true) == null) StyleToggle(t, handled, log);
            foreach (Button b in Own(root.GetComponentsInChildren<Button>(true), skipped)) StyleButton(b, handled, log);
            foreach (Image img in Own(root.GetComponentsInChildren<Image>(true), skipped))
                if (!handled.Contains(img)) StylePanel(img, log);
            foreach (TMP_Text t in Own(root.GetComponentsInChildren<TMP_Text>(true), skipped)) StyleText(t, log);
            foreach (MonoBehaviour mb in Own(root.GetComponentsInChildren<MonoBehaviour>(true), skipped)) StyleCodeColors(mb, log);

            if (skipped.Count > 0)
            {
                string list = string.Join(", ", skipped);
                log.AppendLine($"건너뜀(프리팹): {list}");
                EditorUtility.DisplayDialog("밤하늘 스타일",
                    $"이 안에 있는 프리팹은 건드리지 않았습니다:\n{list}\n\n그 프리팹을 더블클릭해서 연 뒤 따로 실행해 주세요.", "확인");
            }

            // 프리팹 편집 화면이면 프리팹을, 아니면 씬을 '바뀜'으로 표시해 저장되게 함
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            EditorSceneManager.MarkSceneDirty(stage != null ? stage.scene : root.scene);

            Debug.Log($"[밤하늘 스타일] '{root.name}'에 적용했습니다.\n{log}", root);
        }

        // ───────── 종류별 규칙 ─────────

        private static void StyleSlider(Slider s, HashSet<Graphic> handled, StringBuilder log)
        {
            // 홈: 가운데 높이 14짜리 옅은 알약
            Transform bg = s.transform.Find("Background");
            if (bg != null && bg.TryGetComponent(out Image bgImg))
            {
                SetImage(bgImg, "UI_Pill", Track, handled);
                CenterBar((RectTransform)bg, 14f);
            }

            // 채움: 주황 알약 (Fill Area도 같은 높이로)
            if (s.fillRect != null && s.fillRect.TryGetComponent(out Image fill))
            {
                SetImage(fill, "UI_Pill", Orange, handled);
                if (s.fillRect.parent is RectTransform fillArea) CenterBar(fillArea, 14f);
            }

            // 손잡이: 크림색 동그라미, 세로로 늘어나지 않게 36×36
            if (s.handleRect != null && s.handleRect.TryGetComponent(out Image knob))
            {
                SetImage(knob, "UI_Knob", Color.white, handled, Image.Type.Simple);
                RectTransform h = s.handleRect;
                h.anchorMin = new Vector2(h.anchorMin.x, 0.5f);
                h.anchorMax = new Vector2(h.anchorMax.x, 0.5f);
                h.sizeDelta = new Vector2(36f, 36f);
            }
            log.AppendLine($"슬라이더: {Path(s.transform)}");
        }

        private static void StyleDropdown(TMP_Dropdown d, HashSet<Graphic> handled, StringBuilder log)
        {
            if (d.targetGraphic is Image box) SetImage(box, "UI_GlassField", Color.white, handled);

            Transform arrow = d.transform.Find("Arrow");
            if (arrow != null && arrow.TryGetComponent(out Image arrowImg))
            {
                SetImage(arrowImg, "UI_Chevron", Orange, handled, Image.Type.Simple);
                ((RectTransform)arrow).sizeDelta = new Vector2(24f, 24f);
            }

            // 펼쳐지는 목록
            if (d.template != null)
            {
                if (d.template.TryGetComponent(out Image tplImg)) SetImage(tplImg, "UI_GlassPanel", Color.white, handled);

                foreach (Toggle item in d.template.GetComponentsInChildren<Toggle>(true))
                {
                    if (item.targetGraphic is Image itemBg)
                    {
                        // 평소엔 투명, 마우스를 올리면 주황빛
                        SetImage(itemBg, "UI_Round", Color.white, handled);
                        ColorBlock c = item.colors;
                        c.normalColor = new Color(1f, 1f, 1f, 0f);
                        c.highlightedColor = new Color(0.38f, 0.25f, 0.18f, 1f);
                        c.pressedColor = new Color(0.55f, 0.35f, 0.19f, 1f);
                        c.selectedColor = new Color(0.13f, 0.17f, 0.25f, 1f);
                        item.colors = c;
                        EditorUtility.SetDirty(item);
                    }
                    if (item.graphic is Image mark) SetImage(mark, "UI_Check", Orange, handled, Image.Type.Simple);
                }

                foreach (Scrollbar bar in d.template.GetComponentsInChildren<Scrollbar>(true))
                {
                    if (bar.TryGetComponent(out Image track)) SetImage(track, "UI_Pill", ScrollTrack, handled);
                    if (bar.handleRect != null && bar.handleRect.TryGetComponent(out Image grip))
                        SetImage(grip, "UI_Pill", ScrollGrip, handled);
                }

                // 마스크용 Viewport 그림은 그대로 둔다
                foreach (Mask m in d.template.GetComponentsInChildren<Mask>(true))
                    if (m.TryGetComponent(out Image vp)) handled.Add(vp);
            }
            log.AppendLine($"드롭다운: {Path(d.transform)}");
        }

        private static void StyleToggle(Toggle t, HashSet<Graphic> handled, StringBuilder log)
        {
            // 꺼짐: 유리 상자 / 켜짐: 주황 상자 + 남색 체크가 위를 덮음
            if (t.targetGraphic is Image box) SetImage(box, "UI_GlassField", Color.white, handled);
            if (t.graphic is Image mark)
            {
                SetImage(mark, "UI_CheckOn", Color.white, handled, Image.Type.Simple);
                var rt = (RectTransform)mark.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = Vector2.zero;
            }
            log.AppendLine($"토글: {Path(t.transform)}");
        }

        private static void StyleButton(Button b, HashSet<Graphic> handled, StringBuilder log)
        {
            // 그림이 UI_Round인 버튼은 '강조 버튼'(닫기·구매 등): 주황 바탕 + 남색 글씨로 맞춤
            bool primary = b.targetGraphic is Image cur && cur.sprite == Load("UI_Round");
            if (b.targetGraphic is Image img)
                SetImage(img, primary ? "UI_Round" : "UI_GlassField", primary ? Orange : Color.white, handled);

            ColorBlock c = b.colors;
            c.normalColor = Color.white;
            c.highlightedColor = Color.white;
            c.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            c.selectedColor = Color.white;
            c.disabledColor = new Color(1f, 1f, 1f, 0.4f);
            b.colors = c;
            EditorUtility.SetDirty(b);

            // 마우스를 올렸을 때 글씨 색 (MenuButtonFx가 버튼이나 그 자식 글씨에 있을 때만)
            foreach (MonoBehaviour fx in b.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (fx == null || fx.GetType().Name != "MenuButtonFx") continue;
                var so = new SerializedObject(fx);
                SetColor(so, "normalTextColor", primary ? Navy : Cream);
                SetColor(so, "hoverTextColor", primary ? Color.white : Orange);
                SetColor(so, "disabledTextColor", new Color(Cream.r, Cream.g, Cream.b, 0.35f));
                so.ApplyModifiedProperties();
            }
            // 강조 버튼의 글씨는 남색 + 굵게 (MenuButtonFx가 없을 때도 보이도록,
            // 밝은 바탕 위 어두운 글씨는 Linear 색 공간에서 가늘어 보여서 굵게 함)
            if (primary)
            {
                foreach (TMP_Text label in b.GetComponentsInChildren<TMP_Text>(true))
                {
                    Undo.RecordObject(label, "밤하늘 스타일");
                    label.color = Navy;
                    label.fontStyle |= FontStyles.Bold;
                    EditorUtility.SetDirty(label);
                }
            }
            log.AppendLine($"{(primary ? "강조 버튼" : "버튼")}: {Path(b.transform)}");
        }

        // 그림이 없는 Image: 화면 전체를 덮으면 어둡게 깔리는 판,
        // 크면 유리판 창(다른 유리판 안이면 구역), 작으면 유리 칸(목록 줄·인벤토리 칸)
        private static void StylePanel(Image img, StringBuilder log)
        {
            if (img.sprite != null) return; // 아이콘 등 그림이 있는 건 건드리지 않음
            if (img.GetComponent<Selectable>() != null) return;
            if (img.color.a <= 0.01f) return;       // 스크롤 영역처럼 클릭만 받는 투명한 판
            if (img.name.Contains("Icon")) return;  // 실행 중에 아이콘이 들어갈 자리

            var rt = (RectTransform)img.transform;
            bool fullScreen = rt.anchorMin == Vector2.zero && rt.anchorMax == Vector2.one && rt.sizeDelta == Vector2.zero;

            // 구분선처럼 얇거나 작은 그림은 판이 아니므로 건드리지 않음
            // (크기 0은 목록 줄 프리팹처럼 레이아웃이 크기를 정하는 경우라 판으로 봄)
            float w = rt.rect.width, h = rt.rect.height;
            bool thin = (w > 0f && w < 60f) || (h > 0f && h < 60f);
            if (!fullScreen && thin) return;

            Undo.RecordObject(img, "밤하늘 스타일");
            if (fullScreen)
            {
                img.color = Dim;
                log.AppendLine($"어두운 바탕: {Path(img.transform)}");
            }
            else
            {
                bool big = w >= 300f && h >= 300f;
                bool insideGlass = HasGlassParent(img.transform);
                img.type = Image.Type.Sliced;
                if (big && !insideGlass)
                {
                    img.sprite = Load("UI_GlassPanel");
                    img.color = Color.white;
                    log.AppendLine($"유리판: {Path(img.transform)}");
                }
                else if (big)
                {
                    img.sprite = Load("UI_GlassField");
                    img.color = AreaTint;
                    log.AppendLine($"구역: {Path(img.transform)}");
                }
                else
                {
                    img.sprite = Load("UI_GlassField");
                    img.color = Color.white;
                    log.AppendLine($"유리 칸: {Path(img.transform)}");
                }
            }
            EditorUtility.SetDirty(img);
        }

        // 부모 중에 이미 유리판·유리 칸이 있는지 (부모부터 먼저 칠하므로 바로 알 수 있음)
        private static bool HasGlassParent(Transform t)
        {
            Sprite panel = Load("UI_GlassPanel"), field = Load("UI_GlassField");
            for (Transform p = t.parent; p != null; p = p.parent)
                if (p.TryGetComponent(out Image pi) && (pi.sprite == panel || pi.sprite == field)) return true;
            return false;
        }

        // 무채색(흰색·회색) 글씨만 크림색으로. 'Value'·'KeyLabel'(칸 번호) 이름은 금색. 빨강 같은 의미 있는 색은 그대로
        private static void StyleText(TMP_Text t, StringBuilder log)
        {
            Color c = t.color;
            bool gray = Mathf.Abs(c.r - c.g) < 0.02f && Mathf.Abs(c.g - c.b) < 0.02f;
            if (!gray) return;

            Undo.RecordObject(t, "밤하늘 스타일");
            Color target = t.name == "Value" || t.name == "KeyLabel" ? Gold : Cream;
            t.color = new Color(target.r, target.g, target.b, c.a);
            EditorUtility.SetDirty(t);
        }

        // 실행 중에 코드가 칠하는 색·그림 칸을 스타일에 맞춤 (스크립트 이름과 칸 이름으로 찾음)
        private static void StyleCodeColors(MonoBehaviour mb, StringBuilder log)
        {
            if (mb == null) return;
            var so = new SerializedObject(mb);
            switch (mb.GetType().Name)
            {
                case "ShopWindowUI":   // 상점 탭: 평소엔 유리 상자, 선택하면 주황 + 남색 글씨
                    SetColor(so, "normalTabColor", Color.white);
                    SetColor(so, "selectedTabColor", Orange);
                    SetSprite(so, "normalTabSprite", "UI_GlassField");
                    SetSprite(so, "selectedTabSprite", "UI_Round");
                    SetColor(so, "normalTabTextColor", Cream);
                    SetColor(so, "selectedTabTextColor", Navy);
                    break;
                case "ShopEntryUI":    // 상점 항목: 선택하면 주황 테두리, 가격은 금색, 못 사면 빨강
                    SetColor(so, "normalColor", Color.white);
                    SetColor(so, "selectedColor", Color.white);
                    SetSprite(so, "normalSprite", "UI_GlassField");
                    SetSprite(so, "selectedSprite", "UI_GlassFieldOn");
                    SetColor(so, "priceNormalColor", Gold);
                    SetColor(so, "priceShortColor", Warn);
                    break;
                case "ShopPurchaseUI": // 구매 결과 안내 글씨
                    SetColor(so, "okColor", Cream);
                    SetColor(so, "failColor", Warn);
                    break;
                case "InventorySlotUI": // 인벤토리·핫바 칸: 선택하면 주황 테두리 칸
                    SetSprite(so, "normalSprite", "UI_GlassField");
                    SetSprite(so, "selectedSprite", "UI_GlassFieldOn");
                    break;
                case "RecipeEntryUI":  // 제작 버튼: 만들 수 있으면 주황 강조, 아니면 유리
                    SetSprite(so, "craftableSprite", "UI_Round");
                    SetSprite(so, "blockedSprite", "UI_GlassField");
                    SetColor(so, "craftableColor", Orange);
                    SetColor(so, "blockedColor", Color.white);
                    SetColor(so, "craftableTextColor", Navy);
                    SetColor(so, "blockedTextColor", Cream);
                    break;
                default:
                    return;
            }
            so.ApplyModifiedProperties();
            log.AppendLine($"코드 색 칸: {Path(mb.transform)} ({mb.GetType().Name})");
        }

        // ───────── 도우미 ─────────

        // 다른 프리팹에 속한 것은 빼고 돌려줌 (씬에서 실행해도 프리팹에 덮어쓴 값이 생기지 않게)
        private static IEnumerable<T> Own<T>(T[] items, HashSet<string> skipped) where T : Component
        {
            foreach (T c in items)
            {
                if (c != null && PrefabUtility.IsPartOfPrefabInstance(c))
                {
                    GameObject outer = PrefabUtility.GetOutermostPrefabInstanceRoot(c);
                    skipped.Add(outer != null ? outer.name : c.name);
                    continue;
                }
                yield return c;
            }
        }

        private static void SetSprite(SerializedObject so, string field, string sprite)
        {
            SerializedProperty p = so.FindProperty(field);
            if (p != null) p.objectReferenceValue = Load(sprite);
        }


        private static void SetImage(Image img, string sprite, Color color, HashSet<Graphic> handled, Image.Type type = Image.Type.Sliced)
        {
            Undo.RecordObject(img, "밤하늘 스타일");
            img.sprite = Load(sprite);
            img.type = type;
            img.color = color;
            if (type == Image.Type.Simple) img.preserveAspect = true;
            EditorUtility.SetDirty(img);
            handled.Add(img);
        }

        // 부모 높이와 상관없이 세로 가운데에 정해진 두께로
        private static void CenterBar(RectTransform rt, float height)
        {
            Undo.RecordObject(rt, "밤하늘 스타일");
            rt.anchorMin = new Vector2(rt.anchorMin.x, 0.5f);
            rt.anchorMax = new Vector2(rt.anchorMax.x, 0.5f);
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, height);
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, 0f);
        }

        private static void SetColor(SerializedObject so, string field, Color c)
        {
            SerializedProperty p = so.FindProperty(field);
            if (p != null) p.colorValue = c;
        }

        private static Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Folder + name + ".png");

        // 그림 가져오기 설정을 맞춤: Sprite, Single, 2배 해상도(PPU 200), 9-slice 테두리, 압축 안 함
        private static bool PrepareSprites()
        {
            var missing = new List<string>();
            foreach (KeyValuePair<string, int> kv in SpriteBorders)
            {
                string path = Folder + kv.Key + ".png";
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti))
                {
                    missing.Add(kv.Key);
                    continue;
                }

                var border = new Vector4(kv.Value, kv.Value, kv.Value, kv.Value);
                bool same = ti.textureType == TextureImporterType.Sprite && ti.spriteImportMode == SpriteImportMode.Single
                            && Mathf.Approximately(ti.spritePixelsPerUnit, 200f) && ti.spriteBorder == border
                            && !ti.mipmapEnabled && ti.alphaIsTransparency
                            && ti.textureCompression == TextureImporterCompression.Uncompressed;
                if (same) continue;

                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = 200f;
                ti.spriteBorder = border;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }

            if (missing.Count > 0)
            {
                EditorUtility.DisplayDialog("밤하늘 스타일", $"{Folder} 폴더에 그림이 없습니다:\n{string.Join(", ", missing)}", "확인");
                return false;
            }
            return true;
        }

        private static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color c);
            return c;
        }
    }
}
