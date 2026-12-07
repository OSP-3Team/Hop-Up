using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using Project.Inventory;

/// <summary>
/// 프리팹을 찍어서 투명 배경 아이콘(PNG, 스프라이트)을 만든다. (IN-02, UI-03)
/// - 아이템: 손 모델(heldPrefab)을 앞면(-Z, 1인칭 카메라 쪽)에서 찍어 Assets/Icons/Items/<id>.png로 저장하고 ItemData.icon에 넣는다.
/// - 아이템이 아닌 것(코인·밭·봇 등): 선택한 프리팹을 정면(+Z, Unity 관례)에서 찍어 Assets/Icons/UI/<프리팹 이름>.png로 저장한다.
/// 3D 글자(TextMeshPro·TextMesh)는 숨기고 찍는다. 투명 배경은 검은·흰 배경으로 두 번 찍어 차이로 계산한다.
/// </summary>
public static class ItemIconMaker
{
    private const string ItemFolder = "Assets/Icons/Items";
    private const string PrefabFolder = "Assets/Icons/UI";
    private const int Size = 256;

    [MenuItem("Tools/Hop-Up/아이템 아이콘 만들기 (선택한 아이템)")]
    private static void MakeSelected()
    {
        int made = 0;
        foreach (Object obj in Selection.objects)
        {
            if (obj is ItemData item && MakeItemIcon(item)) made++;
        }
        Finish(made, ItemFolder);
    }

    [MenuItem("Tools/Hop-Up/아이템 아이콘 만들기 (손 모델이 있는 모든 아이템)")]
    private static void MakeAll()
    {
        int made = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:ItemData"))
        {
            var item = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid));
            if (item != null && item.heldPrefab != null && MakeItemIcon(item)) made++;
        }
        Finish(made, ItemFolder);
    }

    [MenuItem("Tools/Hop-Up/선택한 프리팹으로 아이콘 만들기 (아이템이 아닌 것)")]
    private static void MakeFromSelectedPrefabs()
    {
        int made = 0;
        foreach (Object obj in Selection.objects)
        {
            // Project 창의 프리팹 파일만 (씬의 오브젝트는 제외)
            if (obj is GameObject prefab && PrefabUtility.IsPartOfPrefabAsset(prefab))
            {
                SaveIcon(prefab, $"{PrefabFolder}/{prefab.name}.png", frontIsPlusZ: true);
                made++;
            }
        }
        Finish(made, PrefabFolder);
    }

    private static void Finish(int made, string folder)
    {
        AssetDatabase.SaveAssets();
        Debug.Log($"[ItemIconMaker] 아이콘 {made}개를 만들었습니다 → {folder}");
    }

    private static bool MakeItemIcon(ItemData item)
    {
        if (item.heldPrefab == null)
        {
            Debug.LogWarning($"[ItemIconMaker] {item.name}: Held Prefab이 없어 건너뜁니다", item);
            return false;
        }

        item.icon = SaveIcon(item.heldPrefab, $"{ItemFolder}/{item.id}.png", frontIsPlusZ: false);
        EditorUtility.SetDirty(item);
        return true;
    }

    // 프리팹을 찍어 투명 배경 PNG로 저장하고, 스프라이트로 가져와서 돌려준다
    private static Sprite SaveIcon(GameObject prefab, string path, bool frontIsPlusZ)
    {
        Texture2D onBlack = Render(prefab, Color.black, frontIsPlusZ);
        Texture2D onWhite = Render(prefab, Color.white, frontIsPlusZ);
        Texture2D icon = CombineToTransparent(onBlack, onWhite);
        Object.DestroyImmediate(onBlack);
        Object.DestroyImmediate(onWhite);

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, icon.EncodeToPNG());
        Object.DestroyImmediate(icon);

        // 스프라이트로 가져오기 설정
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();

        Debug.Log($"[ItemIconMaker] {prefab.name} → {path}", prefab);
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // 프리팹을 미리보기 전용 공간에 놓고, 앞쪽 오른쪽 위에서 비스듬히 찍는다
    private static Texture2D Render(GameObject prefab, Color background, bool frontIsPlusZ)
    {
        var preview = new PreviewRenderUtility();
        try
        {
            GameObject go = preview.InstantiatePrefabInScene(prefab);
            HideTextRenderers(go);
            Bounds bounds = CalcBounds(go);

            Camera cam = preview.camera;
            cam.fieldOfView = 20f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;

            // 손 모델은 -Z(1인칭 카메라 쪽), 일반 모델은 +Z가 앞면
            Vector3 direction = new Vector3(frontIsPlusZ ? -0.5f : 0.5f, 0.4f, frontIsPlusZ ? 1f : -1f).normalized;
            float radius = Mathf.Max(bounds.extents.magnitude, 0.001f);
            float distance = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
            cam.transform.position = bounds.center + direction * distance;
            cam.transform.LookAt(bounds.center);
            cam.nearClipPlane = distance * 0.01f;
            cam.farClipPlane = distance * 4f;

            preview.lights[0].intensity = 1.2f;
            preview.lights[0].transform.rotation = Quaternion.LookRotation(-direction + Vector3.down * 0.6f);
            preview.lights[1].intensity = 0.6f;
            preview.ambientColor = new Color(0.4f, 0.4f, 0.4f);

            preview.BeginStaticPreview(new Rect(0, 0, Size, Size));
            preview.Render(true);
            return preview.EndStaticPreview();
        }
        finally
        {
            preview.Cleanup();
        }
    }

    // 머리 위 상태 글자 같은 3D 글자는 아이콘에 필요 없으므로 끈다
    private static void HideTextRenderers(GameObject go)
    {
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            if (r.GetComponent<TMP_Text>() != null || r.GetComponent<TextMesh>() != null)
                r.enabled = false;
        }
    }

    // 켜져 있는 렌더러만으로 크기를 잰다
    private static Bounds CalcBounds(GameObject go)
    {
        Bounds bounds = new Bounds();
        bool found = false;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled) continue;
            if (!found) { bounds = r.bounds; found = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return found ? bounds : new Bounds(go.transform.position, Vector3.one * 0.1f);
    }

    // 검은 배경 사진과 흰 배경 사진의 차이 = 배경이 비쳐 보이는 정도 → 1에서 빼면 불투명도
    private static Texture2D CombineToTransparent(Texture2D onBlack, Texture2D onWhite)
    {
        Color[] black = onBlack.GetPixels();
        Color[] white = onWhite.GetPixels();
        var pixels = new Color[black.Length];

        for (int i = 0; i < black.Length; i++)
        {
            float diff = ((white[i].r - black[i].r) + (white[i].g - black[i].g) + (white[i].b - black[i].b)) / 3f;
            float alpha = Mathf.Clamp01(1f - diff);
            pixels[i] = alpha > 0.001f
                ? new Color(Mathf.Clamp01(black[i].r / alpha), Mathf.Clamp01(black[i].g / alpha), Mathf.Clamp01(black[i].b / alpha), alpha)
                : new Color(0f, 0f, 0f, 0f);
        }

        var result = new Texture2D(onBlack.width, onBlack.height, TextureFormat.RGBA32, false);
        result.SetPixels(pixels);
        result.Apply();
        return result;
    }
}