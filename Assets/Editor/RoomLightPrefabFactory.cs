using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

static class RoomLightPrefabFactory
{
    const string PrefabFolder = "Assets/Prefabs/RoomLighting";
    const string MaterialFolder = "Assets/Settings/RoomLighting";
    const string PrefabPath = PrefabFolder + "/Room Light Switch.prefab";

    static readonly Color WarmYellow = new Color(1f, 0.68f, 0.32f);

    [MenuItem("Tools/Apartment/Create Room Light Switch Prefab")]
    static void CreatePrefab()
    {
        EnsureFolder(PrefabFolder);
        EnsureFolder(MaterialFolder);

        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null &&
            !EditorUtility.DisplayDialog(
                "Replace Room Light Switch Prefab?",
                "The existing prefab will be replaced.",
                "Replace",
                "Cancel"))
            return;

        var bulbMaterial = CreateMaterial(
            MaterialFolder + "/Warm Bulb.mat",
            "Warm Bulb",
            WarmYellow,
            WarmYellow * 2f);
        var plateMaterial = CreateMaterial(
            MaterialFolder + "/Switch Plate.mat",
            "Switch Plate",
            new Color(0.92f, 0.91f, 0.87f));
        var rockerMaterial = CreateMaterial(
            MaterialFolder + "/Switch Rocker.mat",
            "Switch Rocker",
            new Color(0.68f, 0.68f, 0.64f));
        var socketMaterial = CreateMaterial(
            MaterialFolder + "/Bulb Socket.mat",
            "Bulb Socket",
            new Color(0.45f, 0.43f, 0.39f));

        var root = new GameObject("Room Light Switch");
        try
        {
            var fixture = new GameObject("Ceiling Fixture");
            fixture.transform.SetParent(root.transform, false);
            fixture.transform.localPosition = new Vector3(0f, 2.4f, 0f);

            var bulb = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bulb.name = "Bulb";
            bulb.transform.SetParent(fixture.transform, false);
            bulb.transform.localPosition = new Vector3(0f, -0.019f, 0f);
            bulb.transform.localScale = new Vector3(0.145f, 0.004f, 0.145f);
            UnityEngine.Object.DestroyImmediate(bulb.GetComponent<Collider>());
            var bulbRenderer = bulb.GetComponent<Renderer>();
            bulbRenderer.sharedMaterial = bulbMaterial;

            var socket = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            socket.name = "Fixture Housing";
            socket.transform.SetParent(fixture.transform, false);
            socket.transform.localScale = new Vector3(0.16f, 0.015f, 0.16f);
            UnityEngine.Object.DestroyImmediate(socket.GetComponent<Collider>());
            socket.GetComponent<Renderer>().sharedMaterial = socketMaterial;

            var light = fixture.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = WarmYellow;
            light.intensity = 25f;
            light.range = 5f;
            light.shadows = LightShadows.None;
            light.lightmapBakeType = LightmapBakeType.Realtime;

            var switchRoot = new GameObject("Wall Switch");
            switchRoot.transform.SetParent(root.transform, false);
            switchRoot.transform.localPosition = new Vector3(0f, 1.1f, 0f);

            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "Plate";
            plate.transform.SetParent(switchRoot.transform, false);
            plate.transform.localPosition = new Vector3(0f, 0f, 0.012f);
            plate.transform.localScale = new Vector3(0.12f, 0.18f, 0.025f);
            UnityEngine.Object.DestroyImmediate(plate.GetComponent<Collider>());
            plate.GetComponent<Renderer>().sharedMaterial = plateMaterial;

            var rocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rocker.name = "Rocker";
            rocker.transform.SetParent(switchRoot.transform, false);
            rocker.transform.localPosition = new Vector3(0f, 0f, 0.04f);
            rocker.transform.localScale = new Vector3(0.05f, 0.08f, 0.025f);
            rocker.GetComponent<Renderer>().sharedMaterial = rockerMaterial;

            rocker.AddComponent<XRSimpleInteractable>();
            var roomSwitch = rocker.AddComponent<RoomLightSwitch>();
            roomSwitch.controlledLight = light;
            roomSwitch.bulbRenderer = bulbRenderer;
            roomSwitch.rocker = rocker.transform;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            if (prefab == null)
                throw new InvalidOperationException($"Could not create prefab at {PrefabPath}.");

            AssetDatabase.SaveAssets();
            Debug.Log($"[Apartment] Room light switch prefab created: {PrefabPath}");
            EditorUtility.DisplayDialog(
                "Room Light Switch Ready",
                "Prefab created. Drag it into each room, then move Ceiling Fixture to the ceiling and Wall Switch to the wall by the entrance.",
                "OK");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    static Material CreateMaterial(string path, string materialName, Color baseColor, Color? emission = null)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        var material = existing;
        if (material == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                throw new InvalidOperationException("Could not find the Universal Render Pipeline/Lit shader.");

            material = new Material(shader) { name = materialName };
            AssetDatabase.CreateAsset(material, path);
        }

        material.SetColor("_BaseColor", baseColor);
        if (emission.HasValue)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission.Value);
        }

        EditorUtility.SetDirty(material);
        return material;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
        string folderName = System.IO.Path.GetFileName(path);
        if (string.IsNullOrEmpty(parent))
            throw new InvalidOperationException($"Parent folder does not exist: {parent}");

        if (!AssetDatabase.IsValidFolder(parent))
            EnsureFolder(parent);

        AssetDatabase.CreateFolder(parent, folderName);
    }
}
