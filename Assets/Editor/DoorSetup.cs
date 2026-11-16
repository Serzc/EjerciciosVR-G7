using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>Separa marco/hoja sin modificar ni volver a exportar el FBX de arquitectura.</summary>
public static class DoorSetup
{
    const string Folder = "Assets/GeneratedDoors";

    [MenuItem("Tools/Puertas/Preparar ambas escenas")]
    public static void PrepareBothScenes()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        PrepareProject();
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        EditorUtility.DisplayDialog("Puertas listas", "Las puertas de ambas escenas ya se pueden abrir y cerrar seleccionándolas en VR.", "Aceptar");
    }

    [MenuItem("Tools/Puertas/Preparar puertas de la escena")]
    public static void PrepareCurrentScene()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "GeneratedDoors");
        int count = 0;
        foreach (var root in scene.GetRootGameObjects())
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!filter.name.StartsWith("M_Puerta-", StringComparison.Ordinal) ||
                filter.GetComponentInChildren<DoorInteraction>(true) != null) continue;
            Prepare(filter);
            count++;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"DOORS_PREPARED {scene.name}: {count}");
    }

    static void Prepare(MeshFilter source)
    {
        var mesh = source.sharedMesh;
        var renderer = source.GetComponent<MeshRenderer>();
        if (mesh == null || renderer == null) throw new InvalidOperationException(source.name);
        var vertices = mesh.vertices;
        var bounds = mesh.bounds;
        // El FBX usa X como ancho; su eje más largo es el vertical. La conversión
        // de ejes de Unity puede dejar la altura en Y o Z.
        int up = bounds.size.y > bounds.size.z ? 1 : 2;
        int depth = up == 1 ? 2 : 1;
        float width = bounds.size.x;
        float height = bounds.size[up];
        float thickness = bounds.size[depth];
        // Los paneles decorativos aislados indican de qué lado está la hoja.
        // Estas proporciones corresponden a las puertas Revit del FBX PlanosFinal.
        float front = vertices.Where(v => Mathf.Abs(v.x - bounds.center.x) < width * .4f &&
            v[up] > bounds.min[up] + height * .05f && v[up] < bounds.max[up] - height * .05f)
            .Average(v => v[depth]);
        bool negativeSide = front < bounds.center[depth];
        float rebate = height * (0.082021f / 6.889764f);
        float low = negativeSide ? bounds.min[depth] : bounds.max[depth] - thickness * (0.11483f / 0.492126f);
        float high = negativeSide ? bounds.min[depth] + thickness * (0.11483f / 0.492126f) : bounds.max[depth];
        float tolerance = Mathf.Max(width, height) * .0001f;
        bool InLeaf(Vector3 v) => v.x >= bounds.min.x + rebate - tolerance &&
            v.x <= bounds.max.x - rebate + tolerance && v[up] <= bounds.max[up] - rebate + tolerance &&
            v[depth] >= low - tolerance && v[depth] <= high + tolerance;
        var frameTriangles = new List<int>[mesh.subMeshCount];
        var leafTriangles = new List<int>[mesh.subMeshCount];
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            frameTriangles[s] = new List<int>(); leafTriangles[s] = new List<int>();
            var triangles = mesh.GetTriangles(s);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var output = InLeaf(vertices[triangles[i]]) && InLeaf(vertices[triangles[i + 1]]) &&
                    InLeaf(vertices[triangles[i + 2]]) ? leafTriangles[s] : frameTriangles[s];
                output.Add(triangles[i]); output.Add(triangles[i + 1]); output.Add(triangles[i + 2]);
            }
        }
        if (leafTriangles.Sum(t => t.Count) == 0 || frameTriangles.Sum(t => t.Count) == 0)
            throw new InvalidOperationException("No se pudo separar " + source.name);

        string key = GlobalObjectId.GetGlobalObjectIdSlow(mesh).targetObjectId.ToString().Replace("-", "n");
        var frame = SaveMesh(mesh, frameTriangles, key + "_Marco");
        var leaf = SaveMesh(mesh, leafTriangles, key + "_Hoja");
        Undo.RecordObject(source, "Separar puerta");
        source.sharedMesh = frame;
        PrefabUtility.RecordPrefabInstancePropertyModifications(source);
        foreach (var col in source.GetComponents<MeshCollider>())
        {
            Undo.RecordObject(col, "Actualizar marco");
            col.sharedMesh = frame;
            PrefabUtility.RecordPrefabInstancePropertyModifications(col);
        }
        var hinge = new GameObject("Bisagra - seleccionar para abrir o cerrar");
        Undo.RegisterCreatedObjectUndo(hinge, "Crear puerta");
        hinge.transform.SetParent(source.transform, false);
        var center = leaf.bounds.center;
        center.x = leaf.bounds.min.x;
        center[up] = leaf.bounds.min[up];
        hinge.transform.localPosition = center;
        var panel = new GameObject("Hoja");
        panel.transform.SetParent(hinge.transform, false);
        panel.transform.localPosition = -center;
        panel.AddComponent<MeshFilter>().sharedMesh = leaf;
        var panelRenderer = panel.AddComponent<MeshRenderer>();
        panelRenderer.sharedMaterials = renderer.sharedMaterials;
        var box = panel.AddComponent<BoxCollider>();
        box.center = leaf.bounds.center;
        box.size = leaf.bounds.size;
        var body = hinge.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        var door = hinge.AddComponent<DoorInteraction>();
        door.hingeAxis = up == 1 ? Vector3.up : Vector3.forward;
        door.colliders.Clear();
        door.colliders.Add(box);
        Debug.Log($"DOOR {source.name}: frame={frame.triangles.Length / 3}, leaf={leaf.triangles.Length / 3}, axis={up}");
    }

    static Mesh SaveMesh(Mesh source, List<int>[] triangles, string name)
    {
        string path = $"{Folder}/{name}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;
        var indices = triangles.SelectMany(t => t).Distinct().ToArray();
        var map = new Dictionary<int, int>();
        for (int i = 0; i < indices.Length; i++) map.Add(indices[i], i);
        var mesh = new Mesh { name = name };
        mesh.vertices = indices.Select(i => source.vertices[i]).ToArray();
        if (source.normals.Length == source.vertexCount) mesh.normals = indices.Select(i => source.normals[i]).ToArray();
        if (source.tangents.Length == source.vertexCount) mesh.tangents = indices.Select(i => source.tangents[i]).ToArray();
        if (source.uv.Length == source.vertexCount) mesh.uv = indices.Select(i => source.uv[i]).ToArray();
        if (source.uv2.Length == source.vertexCount) mesh.uv2 = indices.Select(i => source.uv2[i]).ToArray();
        mesh.subMeshCount = source.subMeshCount;
        for (int s = 0; s < triangles.Length; s++) mesh.SetTriangles(triangles[s].Select(i => map[i]).ToArray(), s);
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    public static void PrepareProject()
    {
        foreach (string path in new[] { "Assets/Scenes/SampleScene.unity", "Assets/Scenes/PlanosEscena.unity" })
        {
            EditorSceneManager.OpenScene(path);
            PrepareCurrentScene();
            var doors = UnityEngine.Object.FindObjectsByType<DoorInteraction>(FindObjectsInactive.Include);
            if (doors.Length != 40) throw new InvalidOperationException($"{path}: se esperaban 40 puertas, hay {doors.Length}");
            foreach (var door in doors)
            {
                if (door.colliders.Count != 1 || door.GetComponent<Rigidbody>()?.isKinematic != true)
                    throw new InvalidOperationException("Puerta incompleta: " + door.name);
            }
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            PrepareCurrentScene(); // Una segunda ejecución no debe duplicar puertas.
            if (UnityEngine.Object.FindObjectsByType<DoorInteraction>(FindObjectsInactive.Include).Length != 40)
                throw new InvalidOperationException("Puertas duplicadas");
        }
        AssetDatabase.SaveAssets();
        Debug.Log("DOORS_VALIDATED: ambas escenas, 40 puertas cada una");
    }
}
