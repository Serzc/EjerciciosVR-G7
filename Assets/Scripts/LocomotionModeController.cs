using System;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

/// <summary>
/// Formas de moverse y de girar la vista.
///
/// Locomoción (siempre con el joystick IZQUIERDO):
///  - Smooth walk: se camina de forma continua con el joystick izquierdo.
///  - Blink: se apunta con el rayo de la mano izquierda. Al empujar el joystick
///    hacia adelante aparece el arco y una chincheta (como el pin de Google
///    Maps) en el lugar exacto donde va a caer el jugador; al soltar el
///    joystick el jugador aparece ahí, con un fundido a negro corto.
///
/// El switch "Smooth walk / Blink" del menú de ajustes cambia entre las dos y
/// las dos usan el mismo joystick izquierdo.
///
/// Visión:
///  - Snapping: el joystick derecho gira en saltos de grados fijos.
///  - Panning: el joystick derecho gira de forma continua.
///
/// SettingsMenu lo agrega solo si no existe.
/// </summary>
[DisallowMultipleComponent]
public class LocomotionModeController : MonoBehaviour
{
    [Header("Estado inicial")]

    [Tooltip("true = smooth walk, false = blink (teletransporte).")]
    public bool startWithSmoothWalk = true;

    [Tooltip("true = panning (giro continuo), false = snapping (giro por pasos).")]
    public bool startWithSmoothTurn = false;

    [Header("Blink")]

    [Tooltip("Segundos que tarda en oscurecer antes del salto.")]
    public float blinkFadeOut = 0.08f;

    [Tooltip("Segundos que tarda en aclarar después del salto.")]
    public float blinkFadeIn = 0.18f;

    [Tooltip("Muestra una chincheta en el destino mientras se apunta, como el pin de Google Maps.")]
    public bool showDestinationPin = true;

    [Tooltip("Color de la chincheta del destino.")]
    public Color destinationPinColor = new Color(0.92f, 0.22f, 0.21f, 1f);

    [Header("Área de teletransporte")]

    [Tooltip("Si la escena no tiene ninguna zona de teletransporte activa, prende las que estén " +
             "apagadas (por ejemplo el 'Teleport Area Setup' del template). Sin zona activa el blink " +
             "no puede mover al jugador.")]
    public bool activateInactiveTeleportAreas = true;

    [Header("Referencias (se buscan solas si se dejan vacías)")]

    public XROrigin xrOrigin;

    [Tooltip("ControllerInputActionManager del control izquierdo.")]
    public ControllerInputActionManager leftHandInput;

    [Tooltip("ControllerInputActionManager del control derecho.")]
    public ControllerInputActionManager rightHandInput;

    public ContinuousMoveProvider moveProvider;
    public TeleportationProvider teleportationProvider;

    [Tooltip("El rayo de teletransporte de la mano izquierda (Teleport Interactor).")]
    public XRRayInteractor leftTeleportInteractor;

    [Tooltip("El rayo de teletransporte de la mano derecha. Queda siempre apagado.")]
    public XRRayInteractor rightTeleportInteractor;

    // --- estado público ------------------------------------------------------

    public bool SmoothWalk { get; private set; }
    public bool SmoothTurn { get; private set; }

    /// <summary>Se dispara cuando cambia cualquiera de los dos modos.</summary>
    public event Action Changed;

    ScreenFader _fader;
    Camera _camera;
    TeleportPin _pin;

    void Awake()
    {
        FindReferences();

        // La mano derecha queda siempre en "teletransporte + giro" dentro del
        // ControllerInputActionManager: así sus acciones de giro están
        // habilitadas. El rayo de teletransporte de esa mano se apaga aparte
        // (KeepRightTeleportOff), así que nunca teletransporta.
        if (rightHandInput != null)
            rightHandInput.smoothMotionEnabled = false;

        // Se aplica en Awake para que el menú ya lea los valores correctos
        // cuando arma sus switches en Start.
        SetSmoothTurn(startWithSmoothTurn);
        SetSmoothWalk(startWithSmoothWalk);
    }

    void Start()
    {
        _camera = xrOrigin != null && xrOrigin.Camera != null ? xrOrigin.Camera : Camera.main;
        _fader = ScreenFader.GetOrCreate(_camera);

        if (showDestinationPin)
            _pin = new TeleportPin(destinationPinColor, _camera);

        if (teleportationProvider != null)
        {
            if (teleportationProvider.delayTime < blinkFadeOut)
                teleportationProvider.delayTime = blinkFadeOut;

            teleportationProvider.locomotionStateChanged += OnTeleportStateChanged;
        }

        ActivateInactiveTeleportAreas();
    }

    void OnDestroy()
    {
        if (teleportationProvider != null)
            teleportationProvider.locomotionStateChanged -= OnTeleportStateChanged;

        _pin?.Destroy();
        _pin = null;
    }

    void LateUpdate()
    {
        KeepRightTeleportOff();
        UpdateDestinationPin();
    }

    // --- API -----------------------------------------------------------------

    /// <summary>
    /// true = smooth walk, false = blink. En los dos casos el movimiento sale
    /// del joystick izquierdo.
    /// </summary>
    public void SetSmoothWalk(bool smooth)
    {
        SmoothWalk = smooth;

        if (moveProvider != null)
            moveProvider.enabled = smooth;

        // El joystick izquierdo pasa de "caminar" a "apuntar y saltar": el
        // ControllerInputActionManager habilita Move en un modo y Teleport Mode
        // en el otro, y el Teleport Interactor de la mano izquierda ya está
        // enganchado a esa misma acción.
        if (leftHandInput != null)
            leftHandInput.smoothMotionEnabled = smooth;

        if (leftTeleportInteractor != null)
            leftTeleportInteractor.enabled = !smooth;
        else if (!smooth)
            Debug.LogWarning($"[{name}] No hay Teleport Interactor en la mano izquierda: el blink no va a andar.", this);

        if (smooth)
            _pin?.Hide();

        Changed?.Invoke();
    }

    /// <summary>true = panning (continuo), false = snapping (por pasos).</summary>
    public void SetSmoothTurn(bool smooth)
    {
        SmoothTurn = smooth;

        if (leftHandInput != null)
            leftHandInput.smoothTurnEnabled = smooth;

        if (rightHandInput != null)
            rightHandInput.smoothTurnEnabled = smooth;

        Changed?.Invoke();
    }

    // --- blink ---------------------------------------------------------------

    void OnTeleportStateChanged(LocomotionProvider provider, LocomotionState state)
    {
        if (_fader == null)
            return;

        switch (state)
        {
            case LocomotionState.Preparing:
                _fader.FadeTo(1f, blinkFadeOut);
                break;

            case LocomotionState.Moving:
                _fader.SetAlphaImmediate(1f);
                break;

            case LocomotionState.Ended:
            case LocomotionState.Idle:
                _fader.FadeTo(0f, blinkFadeIn);
                break;
        }
    }

    // --- destino -------------------------------------------------------------

    void UpdateDestinationPin()
    {
        if (_pin == null)
            return;

        if (!TryGetTeleportDestination(out var position, out var normal))
        {
            _pin.Hide();
            return;
        }

        _pin.Show(position, normal);
    }

    /// <summary>
    /// Punto exacto donde va a caer el jugador. Solo devuelve true cuando el
    /// rayo de la mano izquierda está apuntando a una zona de teletransporte.
    /// </summary>
    bool TryGetTeleportDestination(out Vector3 position, out Vector3 normal)
    {
        position = Vector3.zero;
        normal = Vector3.up;

        if (SmoothWalk || leftTeleportInteractor == null)
            return false;

        if (!leftTeleportInteractor.isActiveAndEnabled)
            return false;

        if (!leftTeleportInteractor.TryGetCurrent3DRaycastHit(out var hit) || hit.collider == null)
            return false;

        var area = hit.collider.GetComponentInParent<BaseTeleportationInteractable>();
        if (area == null)
            area = FindHoveredTeleportArea();

        if (area == null)
            return false;

        // En un ancla se aterriza en el ancla, no donde toca el rayo.
        if (area is TeleportationAnchor anchor && anchor.teleportAnchorTransform != null)
        {
            position = anchor.teleportAnchorTransform.position;
            normal = anchor.teleportAnchorTransform.up;
            return true;
        }

        position = hit.point;
        normal = hit.normal;
        return true;
    }

    BaseTeleportationInteractable FindHoveredTeleportArea()
    {
        var hovered = leftTeleportInteractor.interactablesHovered;

        for (var i = 0; i < hovered.Count; i++)
        {
            if (hovered[i] is BaseTeleportationInteractable area)
                return area;
        }

        return null;
    }

    // --- áreas de teletransporte --------------------------------------------

    void ActivateInactiveTeleportAreas()
    {
        if (!activateInactiveTeleportAreas)
            return;

        var areas = FindObjectsByType<BaseTeleportationInteractable>(FindObjectsInactive.Include);

        if (areas.Length == 0)
        {
            Debug.LogWarning($"[{name}] La escena no tiene ninguna zona de teletransporte, así que " +
                             "el blink no va a poder mover al jugador. Agregá un Teleportation Area " +
                             "al piso (GameObject > XR > Teleport Area).", this);
            return;
        }

        foreach (var area in areas)
        {
            if (area.isActiveAndEnabled)
                return;
        }

        foreach (var area in areas)
        {
            if (!area.isActiveAndEnabled)
            {
                ActivateHierarchy(area.gameObject);

                if (!area.enabled)
                    area.enabled = true;

                Debug.Log($"[{name}] Se activó la zona de teletransporte '{area.name}'.", area);
            }
        }
    }

    /// <summary>
    /// Activa el objeto y todos sus padres apagados. Hace falta porque en las
    /// escenas del template la zona de teletransporte está dentro de un
    /// 'Teleport Area Setup' apagado, y prender el hijo solo no alcanza.
    /// </summary>
    static void ActivateHierarchy(GameObject go)
    {
        var toActivate = new List<GameObject>();

        for (var t = go.transform; t != null; t = t.parent)
        {
            if (!t.gameObject.activeSelf)
                toActivate.Add(t.gameObject);
        }

        for (var i = toActivate.Count - 1; i >= 0; i--)
            toActivate[i].SetActive(true);
    }

    // --- mano derecha --------------------------------------------------------

    /// <summary>
    /// La mano derecha solo gira e interactúa con el menú. El
    /// ControllerInputActionManager la prende cuando se empuja su joystick
    /// hacia adelante; acá se vuelve a apagar en el mismo frame para que el
    /// blink salga siempre de la mano izquierda.
    /// </summary>
    void KeepRightTeleportOff()
    {
        if (rightTeleportInteractor == null)
            return;

        if (rightTeleportInteractor.enabled)
            rightTeleportInteractor.enabled = false;

        if (rightTeleportInteractor.gameObject.activeSelf)
            rightTeleportInteractor.gameObject.SetActive(false);
    }

    // --- referencias ---------------------------------------------------------

    void FindReferences()
    {
        if (xrOrigin == null)
            xrOrigin = FindAnyObjectByType<XROrigin>();

        if (xrOrigin == null)
        {
            Debug.LogWarning($"[{name}] No se encontró un XR Origin en la escena.", this);
            return;
        }

        if (moveProvider == null)
            moveProvider = xrOrigin.GetComponentInChildren<ContinuousMoveProvider>(true);

        if (teleportationProvider == null)
            teleportationProvider = xrOrigin.GetComponentInChildren<TeleportationProvider>(true);

        if (leftHandInput == null || rightHandInput == null)
        {
            foreach (var manager in xrOrigin.GetComponentsInChildren<ControllerInputActionManager>(true))
            {
                if (leftHandInput == null && HandSide.IsLeft(manager.transform, xrOrigin.transform))
                    leftHandInput = manager;
                else if (rightHandInput == null && HandSide.IsRight(manager.transform, xrOrigin.transform))
                    rightHandInput = manager;
            }
        }

        if (leftTeleportInteractor == null || rightTeleportInteractor == null)
        {
            // Incluye inactivos: el Teleport Interactor empieza apagado y el
            // ControllerInputActionManager lo activa al empujar el joystick.
            foreach (var ray in xrOrigin.GetComponentsInChildren<XRRayInteractor>(true))
            {
                if (!ray.name.ToLowerInvariant().Contains("teleport"))
                    continue;

                if (leftTeleportInteractor == null && HandSide.IsLeft(ray.transform, xrOrigin.transform))
                    leftTeleportInteractor = ray;
                else if (rightTeleportInteractor == null && HandSide.IsRight(ray.transform, xrOrigin.transform))
                    rightTeleportInteractor = ray;
            }
        }

        WarnIfMissing();
    }

    void WarnIfMissing()
    {
        if (leftHandInput == null || rightHandInput == null)
            Debug.LogWarning($"[{name}] No se encontró el ControllerInputActionManager de las manos: " +
                             "no va a haber locomoción con joystick.", this);

        if (moveProvider == null)
            Debug.LogWarning($"[{name}] No se encontró un ContinuousMoveProvider: el smooth walk no va a andar.", this);

        if (teleportationProvider == null)
            Debug.LogWarning($"[{name}] No se encontró un TeleportationProvider: el blink no va a andar.", this);
    }
}

/// <summary>
/// Chincheta con forma de pin de Google Maps que marca dónde va a caer el
/// jugador mientras apunta con el rayo de teletransporte.
/// Se arma por código con primitivas para no depender de ningún prefab.
/// </summary>
sealed class TeleportPin
{
    const int IgnoreRaycastLayer = 2;

    readonly Transform _root;
    readonly Camera _camera;

    public TeleportPin(Color color, Camera camera)
    {
        _camera = camera;

        var go = new GameObject("Teleport Destination Pin");
        go.layer = IgnoreRaycastLayer;
        _root = go.transform;

        var material = CreateUnlitMaterial(color);

        var stem = CreatePart(PrimitiveType.Cylinder, "Stem", _root, material);
        stem.localPosition = new Vector3(0f, 0.05f, 0f);
        stem.localScale = new Vector3(0.02f, 0.05f, 0.02f);

        var head = CreatePart(PrimitiveType.Sphere, "Head", _root, material);
        head.localPosition = new Vector3(0f, 0.125f, 0f);
        head.localScale = Vector3.one * 0.07f;

        var hole = CreatePart(PrimitiveType.Sphere, "Hole", _root, CreateUnlitMaterial(Color.white));
        hole.localPosition = new Vector3(0f, 0.125f, 0.03f);
        hole.localScale = Vector3.one * 0.026f;

        go.SetActive(false);
    }

    public void Show(Vector3 position, Vector3 normal)
    {
        if (normal.sqrMagnitude < 0.0001f)
            normal = Vector3.up;
        else
            normal.Normalize();

        var viewer = _camera != null ? _camera.transform.position : position - Vector3.forward;
        var forward = Vector3.ProjectOnPlane(viewer - position, normal);

        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.ProjectOnPlane(Vector3.forward, normal);

        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.ProjectOnPlane(Vector3.right, normal);

        // Flota un poco, como el pin animado de Google Maps.
        var bob = 0.008f + 0.008f * Mathf.Sin(Time.time * 3.5f);

        var rotation = forward.sqrMagnitude < 0.0001f
            ? Quaternion.FromToRotation(Vector3.up, normal)
            : Quaternion.LookRotation(forward, normal);

        _root.SetPositionAndRotation(position + normal * bob, rotation);

        if (!_root.gameObject.activeSelf)
            _root.gameObject.SetActive(true);
    }

    public void Hide()
    {
        if (_root.gameObject.activeSelf)
            _root.gameObject.SetActive(false);
    }

    public void Destroy()
    {
        if (_root != null)
            UnityEngine.Object.Destroy(_root.gameObject);
    }

    static Transform CreatePart(PrimitiveType type, string partName, Transform parent, Material material)
    {
        var part = GameObject.CreatePrimitive(type);
        part.name = partName;
        part.layer = IgnoreRaycastLayer;

        var partCollider = part.GetComponent<Collider>();

        if (partCollider != null)
        {
            partCollider.enabled = false;
            UnityEngine.Object.Destroy(partCollider);
        }

        var renderer = part.GetComponent<MeshRenderer>();

        if (material != null)
            renderer.sharedMaterial = material;

        part.transform.SetParent(parent, false);

        return part.transform;
    }

    static Material CreateUnlitMaterial(Color color)
    {
        var shader = Shader.Find("Universal Render Pipeline/Unlit");

        if (shader == null)
            shader = Shader.Find("Unlit/Color");

        if (shader == null)
            shader = Shader.Find("Sprites/Default");

        if (shader == null)
            return null;

        var material = new Material(shader) { name = "Teleport Pin" };

        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", color);

        if (material.HasProperty("_Color"))
            material.SetColor("_Color", color);

        return material;
    }
}

/// <summary>Ayuda para saber de qué lado está un objeto del XR Origin.</summary>
public static class HandSide
{
    public static bool IsLeft(Transform t, Transform stopAt) => PathContains(t, stopAt, "left");

    public static bool IsRight(Transform t, Transform stopAt) => PathContains(t, stopAt, "right");

    static bool PathContains(Transform t, Transform stopAt, string word)
    {
        for (; t != null && t != stopAt; t = t.parent)
        {
            if (t.name.ToLowerInvariant().Contains(word))
                return true;
        }

        return false;
    }
}
