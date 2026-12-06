using System.IO;
using UnityEditor;
using UnityEngine;
using Project.Inventory;

/// <summary>
/// 아이템의 손 모델(heldPrefab)을 찍어서 투명 배경 아이콘(PNG)을 만들고 ItemData.icon에 넣는다. (IN-02)
/// 메뉴: Tools > Hop-Up > 아이템 아이콘 만들기
/// 투명 배경은 검은 배경·흰 배경으로 두 번 찍은 뒤 차이로 계산한다.
/// </summary>
public static class ItemIconMaker
{
    private const string OutputFolder = "Assets/Icons/Items";
    private const int Size = 256;

    [MenuItem("Tools/Hop-Up/아이템 아이콘 만들기 (선택한 아이템)")]
    private static void MakeSelected()
    {
        int made = 0;
        foreach (Object obj in Selection.objects)
        {
            if (obj is ItemData item && MakeIcon(item)) made++;
        }
        Finish(made);
    }

    [MenuItem("Tools/Hop-Up/아이템 아이콘 만들기 (손 모델이 있는 모든 아이템)")]
    private static void MakeAll()
    {
        int made = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:ItemData"))
        {
            var item = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid));
            if (item != null && item.heldPrefab != null && MakeIcon(item)) made++;
        }
        Finish(made);
    }

    private static void Finish(int made)
    {
        AssetDatabase.SaveAssets();
        Debug.Log($"[ItemIconMaker] 아이콘 {made}개를 만들었습니다 → {OutputFolder}");
    }

    private static bool MakeIcon(ItemData item)
    {
        if (item.heldPrefab == null)
        {
            Debug.LogWarning($"[ItemIconMaker] {item.name}: Held Prefab이 없어 건너뜁니다", item);
            return false;
        }

        Texture2D onBlack = Render(item.heldPrefab, Color.black);
        Texture2D onWhite = Render(item.heldPrefab, Color.white);
        Texture2D icon = CombineToTransparent(onBlack, onWhite);
        Object.DestroyImmediate(onBlack);
        Object.DestroyImmediate(onWhite);

        Directory.CreateDirectory(OutputFolder);
        string path = $"{OutputFolder}/{item.id}.png";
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

        item.icon = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        EditorUtility.SetDirty(item);
        Debug.Log($"[ItemIconMaker] {item.name} → {path}", item);
        return true;
    }

    // 프리팹을 미리보기 전용 공간에 놓고, 앞쪽 오른쪽 위에서 비스듬히 찍는다
    private static Texture2D Render(GameObject prefab, Color background)
    {
        var preview = new PreviewRenderUtility();
        try
        {
            GameObject go = preview.InstantiatePrefabInScene(prefab);
            Bounds bounds = CalcBounds(go);

            Camera cam = preview.camera;
            cam.fieldOfView = 20f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;

            // 손 모델의 앞면(-Z, 1인칭 카메라 쪽)이 보이도록
            Vector3 direction = new Vector3(0.5f, 0.4f, -1f).normalized;
            float radius = Mathf.Max(bounds.extents.magnitude, 0.001f);
            float distance = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
            cam.transform.position = bounds.center + direction * distance;
            cam.transform.LookAt(bounds.center);
            cam.nearClipPlane = distance * 0.01f;
            cam.farClipPlane = distance * 4f;

            preview.lights[0].intensity = 1.2f;
            preview.lights[0].transform.rotation = Quaternion.Euler(40f, -30f, 0f);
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

    private static Bounds CalcBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.1f);

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds;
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