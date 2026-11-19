using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Measures every furniture instance in SampleScene (world-space renderer bounds,
// scale, colliders) and writes Logs/furniture-audit.tsv. Batchmode entry point:
//   Unity -batchmode -projectPath . -executeMethod FurnitureAudit.Run -quit
static class FurnitureAudit
{
    const string Scene = "Assets/Scenes/SampleScene.unity";

    [MenuItem("Tools/Muebles/Medir (log)")]
    public static void Run()
    {
        if (!Application.isBatchMode) EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        EditorSceneManager.OpenScene(Scene);
        var sb = new StringBuilder("path\tsource\tsizeX\tsizeY\tsizeZ\tscale\tcolliders\trigidbody\n");
        foreach (var go in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Select(t => t.gameObject))
        {
            if (!PrefabUtility.IsOutermostPrefabInstanceRoot(go)) continue;
            string src = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
            if (src.StartsWith("Assets/Samples") || src.StartsWith("Assets/VRTemplateAssets/Prefabs/Setup") || src.StartsWith("Assets/Models/PlanosFinal")) continue;
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) continue;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            sb.Append($"{Path(go.transform)}\t{src}\t{b.size.x:F3}\t{b.size.y:F3}\t{b.size.z:F3}\t{go.transform.lossyScale.x:F3}\t" +
                      $"{go.GetComponentsInChildren<Collider>(true).Length}\t{go.GetComponentInChildren<Rigidbody>(true) != null}\n");
        }
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/furniture-audit.tsv", sb.ToString());
        Debug.Log("[Muebles] Logs/furniture-audit.tsv");
    }

    static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
}
