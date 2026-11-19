using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Real-world sizes + colliders for the furniture in SampleScene.
// Scales were derived from measured mesh parts (Logs/furniture-parts.txt, 18-11-2026):
//   Bed18: frame 4.961 long, mattress top 1.28 at scale 1. Real 0.43 (2.13 m) hits the closet and walls;
//          0.38 gives 1.89 m frame / 0.49 m mattress top (a full-size bed) and fits.
//   Toilet01: seat at 0.84 at scale 1 -> 0.50 gives a 0.42 m seat.
//   ShowerSystem01: kept at 0.49 (1.66 m column): it is wall-mounted and 2.0 m reaches the ceiling.
//   SectionalSofaFabric: back 0.707, ottoman 0.343 at scale 1. Real 1.20 hits walls and doors;
//          1.05 gives a 0.74 m back / 0.36 m seat and fits.
// Batchmode: Unity -batchmode -projectPath . -executeMethod FurnitureFix.Run -quit
static class FurnitureFix
{
    const string Scene = "Assets/Scenes/SampleScene.unity";

    static readonly Dictionary<string, float> Scales = new Dictionary<string, float>
    {
        { "Assets/Furniture Mega Pack/Prefabs/Beds/Bed18.prefab", 0.38f },
        { "Assets/Furniture Mega Pack/Prefabs/Bathroom/Toilet01.prefab", 0.50f },
        { "Assets/Furniture Mega Pack/Prefabs/Bathroom/ShowerSystem01.prefab", 0.49f },
        { "Assets/Furniture Mega Pack/FBX/Sofa/SectionalSofaFabric.fbx", 1.05f },
    };

    // Furniture and pots get colliders; walk-through ground cover does not.
    static bool WantsColliders(string src) =>
        src.StartsWith("Assets/Furniture Mega Pack/") || src.Contains("potted_plant");

    [MenuItem("Tools/Muebles/Tamaño real y colisiones")]
    public static void Run()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(Scene);
        var log = new StringBuilder();
        int scaled = 0, collided = 0;

        var roots = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
            .Select(t => t.gameObject).Where(PrefabUtility.IsOutermostPrefabInstanceRoot).ToList();

        foreach (var go in roots)
        {
            string src = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
            var t = go.transform;

            if (Scales.TryGetValue(src, out float s) && !Mathf.Approximately(t.localScale.x, s))
            {
                // Scale around the bottom-center so it stays on the floor in the same spot.
                var before = Bounds(go);
                Undo.RecordObject(t, "Furniture scale");
                t.localScale = Vector3.one * s;
                var after = Bounds(go);
                t.position += new Vector3(before.center.x - after.center.x, before.min.y - after.min.y, before.center.z - after.center.z);
                scaled++;
                log.AppendLine($"scaled {go.name}: {before.size} -> {Bounds(go).size}");
            }

            if (WantsColliders(src) && go.GetComponentInChildren<Collider>(true) == null)
            {
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null) Undo.AddComponent<BoxCollider>(mf.gameObject); // auto-fits the mesh
                collided++;
            }
        }

        // Check: after resizing, does any furniture poke into the apartment's walls?
        Physics.SyncTransforms();
        foreach (var go in roots)
        {
            string src = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
            if (!Scales.ContainsKey(src)) continue;
            var b = Bounds(go);
            var hits = Physics.OverlapBox(b.center + Vector3.up * 0.03f, b.extents - Vector3.one * 0.03f)
                .Where(c => !c.transform.IsChildOf(go.transform) && c.GetComponentInParent<Rigidbody>() == null)
                .Select(c => c.name).Distinct().ToList();
            if (hits.Count > 0) log.AppendLine($"OVERLAP {go.name} ({b.center}): {string.Join(", ", hits)}");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        log.Insert(0, $"scaled={scaled} withNewColliders={collided}\n");
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/furniture-fix.txt", log.ToString());
        Debug.Log("[Muebles] " + log);
    }

    static Bounds Bounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }
}
