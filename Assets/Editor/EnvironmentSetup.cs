using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Poly Haven assets (CC0) in Assets/Environment: two sky HDRIs and four plants.
// Run Tools > Entorno > Preparar cielo y plantas once per scene.
class EnvironmentSetup : AssetPostprocessor
{
    const string Root = "Assets/Environment";
    const string DaySky = Root + "/Sky/lilienstein_2k.hdr";
    const string NightSky = Root + "/Sky/kloppenheim_02_2k.hdr";

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Root)) return;
        var ti = (TextureImporter)assetImporter;
        if (assetPath.EndsWith(".hdr"))
        {
            ti.textureShape = TextureImporterShape.TextureCube;
            ti.maxTextureSize = 2048;
        }
        else if (assetPath.Contains("_nor_gl_"))
            ti.textureType = TextureImporterType.NormalMap;
    }

    [MenuItem("Tools/Entorno/Preparar cielo y plantas")]
    static void Setup()
    {
        foreach (string fbx in Directory.GetFiles(Root + "/Plants", "*.fbx", SearchOption.AllDirectories))
            SetupPlant(fbx.Replace('\\', '/'));

        var day = AssetDatabase.LoadAssetAtPath<Cubemap>(DaySky);
        var night = AssetDatabase.LoadAssetAtPath<Cubemap>(NightSky);
        if (day == null || night == null) { Debug.LogError("[Entorno] Los HDR no se importaron como Cube."); return; }

        // The skybox material is shared by both scenes, so this applies everywhere.
        var sky = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/skybox.mat");
        if (sky != null && sky.HasProperty("_Tex")) { Undo.RecordObject(sky, "Sky"); sky.SetTexture("_Tex", day); EditorUtility.SetDirty(sky); }

        foreach (var dn in Object.FindObjectsByType<DayNightController>(FindObjectsSortMode.None))
        {
            Undo.RecordObject(dn, "Sky presets");
            dn.dia.skyCubemap = day;
            dn.mediodia.skyCubemap = day;
            dn.noche.skyCubemap = night;
            PrefabUtility.RecordPrefabInstancePropertyModifications(dn);
            EditorUtility.SetDirty(dn);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[Entorno] Cielo y plantas listos. Arrastre las plantas desde " + Root + "/Plants a la escena.");
    }

    static void SetupPlant(string fbx)
    {
        string dir = Path.GetDirectoryName(fbx).Replace('\\', '/');
        string id = Path.GetFileNameWithoutExtension(fbx).Replace("_1k", "");
        string tex = $"{dir}/textures/{id}";
        string matPath = $"{dir}/{id}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetTexture("_BaseMap", BaseMapWithAlpha(tex));
            var nor = AssetDatabase.LoadAssetAtPath<Texture2D>($"{tex}_nor_gl_1k.exr");
            if (nor != null) { mat.SetTexture("_BumpMap", nor); mat.EnableKeyword("_NORMALMAP"); }
            mat.SetFloat("_Smoothness", 0.25f);
            if (File.Exists($"{tex}_alpha_1k.png"))
            {
                // Leaves are flat cards: cut out by alpha and visible from both sides.
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.5f);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetFloat("_Cull", (float)CullMode.Off);
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            AssetDatabase.CreateAsset(mat, matPath);
        }

        var importer = (ModelImporter)AssetImporter.GetAtPath(fbx);
        foreach (var m in AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Material>())
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(m), mat);
        importer.SaveAndReimport();
    }

    // URP Lit reads cutout alpha from the base map, but Poly Haven ships it as a separate file.
    static Texture2D BaseMapWithAlpha(string tex)
    {
        string diff = $"{tex}_diff_1k.jpg", alpha = $"{tex}_alpha_1k.png";
        if (!File.Exists(alpha)) return AssetDatabase.LoadAssetAtPath<Texture2D>(diff);

        string outPath = $"{tex}_diff_alpha_1k.png";
        if (!File.Exists(outPath))
        {
            var c = new Texture2D(2, 2); c.LoadImage(File.ReadAllBytes(diff));
            var a = new Texture2D(2, 2); a.LoadImage(File.ReadAllBytes(alpha));
            Debug.Assert(c.width == a.width && c.height == a.height, "Alpha y color de distinto tamaño: " + tex);
            var px = c.GetPixels(); var ap = a.GetPixels();
            for (int i = 0; i < px.Length; i++) px[i].a = ap[i].r;
            var result = new Texture2D(c.width, c.height, TextureFormat.RGBA32, true);
            result.SetPixels(px);
            File.WriteAllBytes(outPath, result.EncodeToPNG());
            AssetDatabase.ImportAsset(outPath);
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
    }
}
