using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

// Cau hinh do hoa chi ap dung cho Quest (asset Mobile + OpenXR Android), ban PC giu nguyen
public static class QuestRenderSettingsOptimizer
{
    private const string MOBILE_PIPELINE_PATH = "Assets/Settings/Mobile_RPAsset.asset";
    private const string FOVEATION_FEATURE_ID = "com.unity.openxr.feature.foveatedrendering";
    private const string FOVEATION_API_PROPERTY = "m_foveatedRenderingApi";
    private const float SHADOW_DISTANCE = 30f;
    // Du cho 2 den cot, moi den 1 o 1024
    private const int LAMP_SHADOW_ATLAS = 2048;

    private const string GREEN_SWAT_MATERIAL_FOLDER = "Assets/_Project/Materials/Characters/CHR_GreenSwat";
    private const string PROPERTY_SURFACE = "_Surface";
    private const string PROPERTY_ALPHA_CLIP = "_AlphaClip";
    private const string PROPERTY_QUEUE_CONTROL = "_QueueControl";
    private const float SURFACE_OPAQUE = 0f;
    private const float QUEUE_CONTROL_AUTO = 0f;

    public static string ApplyPipeline()
    {
        UniversalRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(MOBILE_PIPELINE_PATH);
        if (pipeline == null)
        {
            return $"not found at {MOBILE_PIPELINE_PATH}.";
        }

        pipeline.supportsHDR = false;
        pipeline.shadowDistance = SHADOW_DISTANCE;
        EditorUtility.SetDirty(pipeline);
        return $"HDR off, shadow distance {SHADOW_DISTANCE:0} m.";
    }

    // Asset Mobile tat bong cua den phu -> den cot khong do bong tren kinh. Chi ton GPU khi co den bat (ban dem)
    public static string EnableLampShadows()
    {
        UniversalRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(MOBILE_PIPELINE_PATH);
        if (pipeline == null)
        {
            return $"not found at {MOBILE_PIPELINE_PATH}.";
        }

        pipeline.additionalLightsShadowmapResolution = LAMP_SHADOW_ATLAS;
        // URP khong cho gan truc tiep tu ngoai (internal set)
        SerializedObject serialized = new SerializedObject(pipeline);
        serialized.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true;
        serialized.FindProperty("m_AnyShadowsSupported").boolValue = true;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(pipeline);
        return "enabled.";
    }

    // Can ca 2 cho: MetaQuestFeature ghi de len OpenXRSettings luc build
    public static string EnableFoveation()
    {
        OpenXRFeature foveation = FeatureHelpers.GetFeatureWithIdForBuildTarget(BuildTargetGroup.Android, FOVEATION_FEATURE_ID);
        OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
        if (foveation == null || settings == null)
        {
            return "OpenXR Foveated Rendering feature not found for Android.";
        }

        foveation.enabled = true;
        EditorUtility.SetDirty(foveation);
        settings.foveatedRenderingApi = OpenXRSettings.BackendFovationApi.SRPFoveation;
        EditorUtility.SetDirty(settings);

        MetaQuestFeature quest = settings.GetFeature<MetaQuestFeature>();
        if (quest == null)
        {
            return "enabled, but the Meta Quest Support feature was not found.";
        }

        SerializedObject serialized = new SerializedObject(quest);
        serialized.FindProperty(FOVEATION_API_PROPERTY).intValue = (int)OpenXRSettings.BackendFovationApi.SRPFoveation;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(quest);
        return "enabled (SRP Foveation). Strength: Foveation Level on NET_Player > Vr Rig Controller.";
    }

    public static string MakeGreenSwatOpaque()
    {
        if (!Directory.Exists(GREEN_SWAT_MATERIAL_FOLDER))
        {
            return "materials not found, run Compress Character Textures first.";
        }

        List<string> names = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new string[] { GREEN_SWAT_MATERIAL_FOLDER }))
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            material.SetFloat(PROPERTY_SURFACE, SURFACE_OPAQUE);
            material.SetFloat(PROPERTY_ALPHA_CLIP, 0f);
            material.SetFloat(PROPERTY_QUEUE_CONTROL, QUEUE_CONTROL_AUTO);
            // Tu dat lai blend, ZWrite, keyword, render queue va pass DepthOnly theo _Surface
            BaseShaderGUI.SetupMaterialBlendMode(material);
            EditorUtility.SetDirty(material);
            names.Add(material.name);
        }

        return $"{names.Count} materials are now opaque.";
    }
}
