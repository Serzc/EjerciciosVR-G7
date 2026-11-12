using System.IO;
using UnityEditor;

// Import settings for the ambientCG textures used by the apartment model (PlanosFinal).
// Without this, Unity imports every map as a color (sRGB) texture:
// normal maps then shade wrong and URP materials ask to "Fix Now".
// To apply to textures already in the project: right-click
// Assets/Models/PlanosFinal/Texturas Blender proyecto > Reimport.
class PlanosTextureImportFixer : AssetPostprocessor
{
    const string Folder = "Assets/Models/PlanosFinal/";

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Folder)) return;

        var importer = (TextureImporter)assetImporter;
        string name = Path.GetFileNameWithoutExtension(assetPath);

        // Unity expects OpenGL-style normal maps (Y+), so use NormalGL, not NormalDX.
        if (name.EndsWith("_NormalGL"))
        {
            importer.textureType = TextureImporterType.NormalMap;
        }
        else if (name.EndsWith("_Roughness") || name.EndsWith("_AmbientOcclusion")
              || name.EndsWith("_Displacement") || name.EndsWith("_NormalDX"))
        {
            // Data maps, not colors: read them linearly.
            importer.sRGBTexture = false;
        }
    }
}
