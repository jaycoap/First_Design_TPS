using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>행성 사이 항해 씬 만들기. 우주선·행성은 <see cref="Voyage"/>가 짓고, 씬에는 카메라·태양·하늘·후처리만 둔다.</summary>
public static partial class GameFlowSceneSetup
{
    private const string VoyageScenePath = ScenesFolder + "/" + Voyage.Scene + ".unity";
    private const string VoyageArt = "Assets/Resources/Voyage";

    [MenuItem("Tools/TPS/게임 흐름/10. 행성 사이 항해 씬 만들기")]
    public static void BuildVoyageScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { VoyageArt }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) continue;
            bool tile = Path.GetFileName(path).StartsWith("surf_");
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.maxTextureSize = 2048;
            ti.mipmapEnabled = tile;
            ti.anisoLevel = tile ? 8 : 1;
            ti.wrapMode = tile ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            ti.alphaIsTransparency = !tile;
            ti.SaveAndReimport();
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/SpaceSkybox.mat");
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.10f, 0.09f, 0.16f);
        RenderSettings.fog = false;

        var cam = Camera.main;
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        var sun = Object.FindFirstObjectByType<Light>();
        sun.color = new Color(1f, 0.96f, 0.9f);
        sun.intensity = 1.9f;

        var volume = new GameObject("PostFX").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");

        new GameObject("Voyage").AddComponent<Voyage>();
        new GameObject("GameHUD").AddComponent<HudUI>();
        EditorSceneManager.SaveScene(scene, VoyageScenePath);
        FixBuildOrder();
    }
}
