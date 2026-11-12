using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Warm interior look for the apartment (reference: warm lamps, cream plaster,
// beige tile, wood). Menu: Tools > Planos. Run each item with PlanosEscena open.
// Everything it creates goes to Assets/Settings/Planos; it does not touch the
// VR template's shared profile or lighting settings.
static class PlanosInteriorLook
{
    const string Fbx = "Assets/Models/PlanosFinal/Proyecto blender.fbx";
    const string MatFolder = "Assets/Models/PlanosFinal/Materials";
    const string Out = "Assets/Settings/Planos";

    // ~2700 K, the warm white of household bulbs.
    static readonly Color Warm = new Color(1f, 0.69f, 0.42f);

    // 1. Color grading + bloom, and turn on post-processing in the cameras.
    [MenuItem("Tools/Planos/1. Look calido (post-procesado)")]
    static void CreateVolume()
    {
        EnsureFolder();
        string path = Out + "/Interior Calido Profile.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var tm = Add<Tonemapping>(profile);
            tm.mode.Override(TonemappingMode.Neutral);

            var ca = Add<ColorAdjustments>(profile);
            ca.postExposure.Override(0.2f);
            ca.contrast.Override(-10f);          // soft, lifted shadows
            ca.saturation.Override(-5f);
            ca.colorFilter.Override(new Color(1f, 0.95f, 0.88f));

            var wb = Add<WhiteBalance>(profile);
            wb.temperature.Override(20f);        // warmer
            wb.tint.Override(3f);

            // HDR is off in the URP assets, so the threshold must stay below 1.
            var bloom = Add<Bloom>(profile);
            bloom.threshold.Override(0.85f);
            bloom.intensity.Override(0.4f);
            bloom.scatter.Override(0.6f);
            bloom.tint.Override(new Color(1f, 0.85f, 0.65f));

            AssetDatabase.SaveAssets();
        }

        var go = GameObject.Find("Interior Look Volume");
        if (go == null)
        {
            go = new GameObject("Interior Look Volume");
            Undo.RegisterCreatedObjectUndo(go, "Interior Look Volume");
        }
        var volume = go.GetComponent<Volume>();
        if (volume == null) volume = Undo.AddComponent<Volume>(go);
        volume.isGlobal = true;
        volume.priority = 10;                    // wins over the template volume
        volume.sharedProfile = profile;

        // The XR Origin prefab ships with post-processing off on its camera.
        foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            var data = cam.GetUniversalAdditionalCameraData();
            Undo.RecordObject(data, "Enable post-processing");
            data.renderPostProcessing = true;
            PrefabUtility.RecordPrefabInstancePropertyModifications(data);
        }

        MarkSceneDirty();
        Debug.Log("[Planos] Volume calido listo y post-procesado activado en las camaras.");
    }

    static T Add<T>(VolumeProfile profile) where T : VolumeComponent
    {
        var c = profile.Add<T>(false);
        c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
        AssetDatabase.AddObjectToAsset(c, profile);
        EditorUtility.SetDirty(profile);
        return c;
    }

    // 2. Matte cream walls, slightly glossy tiles, warm wood, dark window frames.
    [MenuItem("Tools/Planos/2. Ajustar materiales del apartamento")]
    static void TuneMaterials()
    {
        int n = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { MatFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            string name = m.name.ToLowerInvariant();
            Undo.RecordObject(m, "Tune Planos materials");

            if (name.StartsWith("paredes base"))      Set(m, new Color(1f, 0.95f, 0.87f), 0.1f);
            else if (name.StartsWith("cielo raso"))   Set(m, new Color(0.96f, 0.92f, 0.85f), 0.05f);
            else if (name.StartsWith("piso"))         Set(m, new Color(1f, 0.94f, 0.84f), 0.45f);
            else if (name.StartsWith("madera"))       Set(m, new Color(1f, 0.88f, 0.76f), 0.35f);
            else if (name.StartsWith("concreto"))     Set(m, new Color(0.95f, 0.91f, 0.84f), 0.15f);
            else if (name.StartsWith("marcos"))       Set(m, new Color(0.12f, 0.1f, 0.08f), 0.4f);
            else continue;

            EditorUtility.SetDirty(m);
            n++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Planos] {n} materiales ajustados en {MatFolder}.");
    }

    static void Set(Material m, Color tint, float smoothness)
    {
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
    }

    // 3. Prefabs to drop into rooms: a lamp light, a ceiling downlight and a
    //    glowing material for lamp shades / bulbs. All baked (cheap on Quest).
    [MenuItem("Tools/Planos/3. Crear lamparas calidas (prefabs)")]
    static void CreateLamps()
    {
        EnsureFolder();

        var glow = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Lampara Emisiva" };
        glow.SetColor("_BaseColor", new Color(1f, 0.93f, 0.8f));
        glow.EnableKeyword("_EMISSION");
        glow.SetColor("_EmissionColor", Warm * 2f);
        glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        AssetDatabase.CreateAsset(glow, AssetDatabase.GenerateUniqueAssetPath(Out + "/Lampara Emisiva.mat"));

        // Table lamps, sconces, pendants, chandelier.
        SaveLight("Luz Lampara Calida", LightType.Point, 2f, 4f, 0f);
        // Recessed ceiling lights (kitchen, bedroom 2), pointing down.
        SaveLight("Luz Techo Calida", LightType.Spot, 3f, 5f, 110f);

        AssetDatabase.SaveAssets();
        Debug.Log("[Planos] Prefabs de lamparas creados en " + Out);
    }

    static void SaveLight(string name, LightType type, float intensity, float range, float spotAngle)
    {
        var go = new GameObject(name);
        var light = go.AddComponent<Light>();
        light.type = type;
        light.color = Warm;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.Soft;
        light.lightmapBakeType = LightmapBakeType.Baked;
        if (type == LightType.Spot)
        {
            light.spotAngle = spotAngle;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        }
        PrefabUtility.SaveAsPrefabAsset(go, AssetDatabase.GenerateUniqueAssetPath($"{Out}/{name}.prefab"));
        Object.DestroyImmediate(go);
    }

    // 4. Prepare the apartment for baked lighting.
    [MenuItem("Tools/Planos/4. Preparar iluminacion horneada")]
    static void PrepareBake()
    {
        EnsureFolder();

        // Lightmaps need a second, non-overlapping UV set.
        var importer = (ModelImporter)AssetImporter.GetAtPath(Fbx);
        if (!importer.generateSecondaryUV)
        {
            importer.generateSecondaryUV = true;
            importer.SaveAndReimport();
        }

        // The apartment never moves: mark it static so it receives baked light.
        var flags = StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic
                  | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic
                  | StaticEditorFlags.ReflectionProbeStatic;
        int roots = 0;
        foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root) != Fbx) continue;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                Undo.RecordObject(t.gameObject, "Mark static");
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
            }
            roots++;
        }

        // Own lighting settings (the template ones are shared with SampleScene).
        string lsPath = Out + "/Planos Lighting.lighting";
        var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(lsPath);
        if (ls == null)
        {
            ls = new LightingSettings { name = "Planos Lighting" };
            ls.bakedGI = true;
            ls.realtimeGI = false;
            ls.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            ls.lightmapResolution = 12;          // texels per meter; raise to 20 for the final bake
            ls.lightmapMaxSize = 2048;
            ls.maxBounces = 3;                   // soft bounce light off the cream walls
            ls.ao = true;
            ls.aoMaxDistance = 0.6f;
            ls.directionalityMode = LightmapsMode.NonDirectional; // cheaper on Quest
            AssetDatabase.CreateAsset(ls, lsPath);
        }
        Lightmapping.lightingSettings = ls;

        MarkSceneDirty();
        Debug.Log($"[Planos] Lightmap UVs activados, {roots} instancia(s) del apartamento marcadas Static, Lighting Settings asignados. " +
                  "Coloque lamparas y probes, luego Window > Rendering > Lighting > Generate Lighting.");
    }

    static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder(Out))
            AssetDatabase.CreateFolder(Path.GetDirectoryName(Out).Replace('\\', '/'), Path.GetFileName(Out));
    }

    static void MarkSceneDirty() =>
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
}
