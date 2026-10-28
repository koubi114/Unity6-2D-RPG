using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// 生成中文 TMP 字体资产，并把它挂到现有三个字体资产（SyneMono / NerkoOne /
/// LiberationSans）的 fallback 列表里 —— 这样不用改任何 UI 引用，中文自动走中文字体。
/// </summary>
public static class LocalizeSetup
{
    private const string FontPath = "Assets/Fonts/SimHei.ttf";
    private const string AssetPath = "Assets/TextMesh Pro/Fonts/SimHei CJK SDF.asset";

    private static readonly string[] TargetGuids =
    {
        "6386db319290f5c4db310add3950fc28",
        "5d421d1b4b334394d99ed6c5fd68ea0f",
        "8f586378b4e144a9851e7b34d9b748ee",
    };

    public static void Run()
    {
        var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        if (font == null)
        {
            Debug.LogError("[LOC] font not imported: " + FontPath);
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetPath) != null)
            AssetDatabase.DeleteAsset(AssetPath);

        var cjk = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA,
            1024, 1024, AtlasPopulationMode.Dynamic, true);

        if (cjk == null)
        {
            Debug.LogError("[LOC] CreateFontAsset failed");
            return;
        }

        cjk.name = "SimHei CJK SDF";
        AssetDatabase.CreateAsset(cjk, AssetPath);

        cjk.material.name = "SimHei CJK SDF Material";
        AssetDatabase.AddObjectToAsset(cjk.material, cjk);
        if (cjk.atlasTexture != null)
            AssetDatabase.AddObjectToAsset(cjk.atlasTexture, cjk);

        AssetDatabase.SaveAssets();
        Debug.Log("[LOC] created " + AssetPath);

        foreach (var guid in TargetGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var target = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (target == null)
            {
                Debug.LogWarning("[LOC] missing font asset for guid " + guid);
                continue;
            }

            if (target.fallbackFontAssetTable == null)
                target.fallbackFontAssetTable = new List<TMP_FontAsset>();

            if (target.fallbackFontAssetTable.Contains(cjk) == false)
                target.fallbackFontAssetTable.Add(cjk);

            EditorUtility.SetDirty(target);
            Debug.Log("[LOC] fallback added to " + target.name + " (" + target.fallbackFontAssetTable.Count + ")");
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 让默认字体也带上 fallback（新建文本时生效）
        var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset");
        if (settings != null)
        {
            var so = new SerializedObject(settings);
            var prop = so.FindProperty("m_fallbackFontAssets");
            if (prop != null)
            {
                bool exists = false;
                for (int i = 0; i < prop.arraySize; i++)
                {
                    if (prop.GetArrayElementAtIndex(i).objectReferenceValue == cjk)
                        exists = true;
                }

                if (exists == false)
                {
                    prop.InsertArrayElementAtIndex(prop.arraySize);
                    prop.GetArrayElementAtIndex(prop.arraySize - 1).objectReferenceValue = cjk;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                Debug.Log("[LOC] TMP settings fallback list size " + prop.arraySize);
            }
        }

        Debug.Log("[LOC] DONE");
    }
}
