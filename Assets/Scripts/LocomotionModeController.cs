using System;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

/// <summary>
/// Formas de moverse y de girar la vista.
///
/// Locomoción (siempre con el joystick IZQUIERDO):
///  - Smooth walk: se camina de forma continua con el joystick izquierdo.
///  - Blink: se apunta con la mano izquierda. Al empujar el joystick hacia
///    adelante aparece un punto plano (tipo el pin de Google Maps) en el
///    destino, y al soltar el joystick el jugador salta ahí, con un fundido a
///    negro corto. El arco del rayo está oculto: solo se ve el punto.
///
/// Los destinos del blink son los Teleport Pins del piso de la escena
/// (TeleportationAnchor), no cualquier punto del suelo.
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

    [Tooltip("Muestra un punto en el destino mientras se apunta, tipo el pin de Google Maps.")]
    public bool showDestinationPin = true;

    [Tooltip("Material opcional para el punto del destino. Vacío = se crea uno translúcido con 'destinationPinColor'.")]
    public Material destinationPinMaterial;

    [Tooltip("Color del punto del destino cuando no se asignó un material.")]
    public Color destinationPinColor = new Color(1f, 1f, 1f, 0.55f);

    [Tooltip("Oculta el arco del rayo de teletransporte: solo se ve el punto del destino. " +
             "El rayo también pasa a ser recto, porque un arco invisible no se puede apuntar.")]
    public bool hideTeleportArc = false;

    [Tooltip("Marcador flotante sobre cada Teleport Pin, visible solo mientras se apunta el rayo.")]
    public bool showPinMarkers = true;

    public Color pinMarkerColor = new Color(1f, 0.78f, 0.45f, 0.85f);

    [Tooltip("Ancho (m) y alto (m) del área de contacto de cada pin. Más grande = más fácil de apuntar.")]
    public Vector2 pinHitArea = new Vector2(1.2f, 1.6f);

    [Tooltip("Muestra los Teleport Pins del piso solo en modo blink: con smooth walk quedan invisibles.")]
    public bool hideDestinationPadsWhenWalking = true;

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
    readonly List<Transform> _markers = new List<Transform>();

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
            _pin = new TeleportPin(destinationPinColor, destinationPinMaterial);

        HideTeleportArc();
        MakePinsWalkThrough();

        if (teleportationProvider != null)
        {
            if (teleportationProvider.delayTime < blinkFadeOut)
                teleportationProvider.delayTime = blinkFadeOut;

            teleportationProvider.locomotionStateChanged += OnTeleportStateChanged;
        }

        WarnIfNoTeleportTargets();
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
        UpdatePinMarkers();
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

        SetDestinationPadsVisible(!smooth);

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

    // --- marcadores de pins ----------------------------------------------------

    static Transform CreateMarker(Transform anchor, Material material)
    {
        // Rombo: un cubo girado 45° en X y Z, con la punta hacia abajo.
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "Pin Marker";
        Destroy(go.GetComponent<Collider>());
        go.layer = 2; // Ignore Raycast
        var r = go.GetComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        if (material != null) r.sharedMaterial = material;
        go.transform.SetParent(anchor, false);
        go.SetActive(false);
        return go.transform;
    }

    void UpdatePinMarkers()
    {
        if (_markers.Count == 0)
            return;

        bool aiming = !SmoothWalk && leftTeleportInteractor != null && leftTeleportInteractor.isActiveAndEnabled;
        float scale = xrOrigin != null ? xrOrigin.transform.lossyScale.y : 1f;
        float t = Time.time;

        foreach (var m in _markers)
        {
            if (m == null) continue;
            if (m.gameObject.activeSelf != aiming) m.gameObject.SetActive(aiming);
            if (!aiming) continue;

            // Flota a la altura del pecho del jugador (escalado), sube y baja, y gira.
            var anchor = m.parent;
            m.position = anchor.position + anchor.up * (scale * (1.1f + 0.06f * Mathf.Sin(t * 2.5f)));
            m.rotation = Quaternion.AngleAxis(t * 90f, anchor.up) * Quaternion.Euler(45f, 0f, 45f);
            m.localScale = Vector3.one;
            var ls = m.lossyScale;
            m.localScale = new Vector3(0.12f * scale / ls.x, 0.12f * scale / ls.y, 0.12f * scale / ls.z);
        }
    }

    // --- arco y destinos -----------------------------------------------------

    void HideTeleportArc()
    {
        if (!hideTeleportArc || leftTeleportInteractor == null)
            return;

        // Un arco que no se ve no se puede apuntar: con el arco oculto el rayo
        // va recto desde la mano.
        leftTeleportInteractor.lineType = XRRayInteractor.LineType.StraightLine;

        var lineVisual = leftTeleportInteractor.GetComponentInChildren<XRInteractorLineVisual>(true);

        if (lineVisual != null)
            lineVisual.enabled = false;
    }

    /// <summary>
    /// Los Teleport Pins pasan a ser triggers: el jugador los atraviesa, y el
    /// rayo de blink se configura para seguir chocando con triggers.
    /// </summary>
    void MakePinsWalkThrough()
    {
        Material markerMaterial = showPinMarkers ? TeleportPin.CreateTranslucentMaterial(pinMarkerColor) : null;

        foreach (var anchor in FindObjectsByType<TeleportationAnchor>(FindObjectsInactive.Include))
        {
            foreach (var col in anchor.GetComponentsInChildren<Collider>(true))
            {
                col.isTrigger = true;
                // Same collider object, resized: the interactable already registered it.
                // A tall box also catches the ray when it passes just over the pin.
                if (col is BoxCollider box)
                {
                    var s = box.transform.lossyScale;
                    box.size = new Vector3(pinHitArea.x / Mathf.Max(s.x, 1e-4f), pinHitArea.y / Mathf.Max(s.y, 1e-4f), pinHitArea.x / Mathf.Max(s.z, 1e-4f));
                    box.center = new Vector3(0f, box.size.y * 0.5f, 0f);
                }
            }

            if (showPinMarkers)
                _markers.Add(CreateMarker(anchor.transform, markerMaterial));
        }

        if (leftTeleportInteractor != null)
            leftTeleportInteractor.raycastTriggerInteraction = QueryTriggerInteraction.Collide;
    }

    /// <summary>
    /// Prende o apaga el dibujo de los Teleport Pins del piso. Solo toca los
    /// Renderers: los anchors siguen activos, así que el blink no se rompe.
    /// </summary>
    void SetDestinationPadsVisible(bool visible)
    {
        if (!hideDestinationPadsWhenWalking)
            return;

        foreach (var anchor in FindObjectsByType<TeleportationAnchor>(FindObjectsInactive.Include))
        {
            foreach (var padRenderer in anchor.GetComponentsInChildren<Renderer>(true))
                padRenderer.enabled = visible;
        }
    }

    void WarnIfNoTeleportTargets()
    {
        var targets = FindObjectsByType<BaseTeleportationInteractable>(FindObjectsInactive.Exclude);

        foreach (var target in targets)
        {
            if (target.isActiveAndEnabled)
                return;
        }

        Debug.LogWarning($"[{name}] La escena no tiene destinos de teletransporte activos, así que el " +
                         "blink no va a poder mover al jugador. Agregá Teleport Pins al piso.", this);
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
/// Punto plano que marca dónde va a caer el jugador mientras apunta con el
/// rayo de teletransporte. Es apenas un disco translúcido en el piso, para que
/// el destino se lea sin tapar la escena.
/// </summary>
sealed class TeleportPin
{
    const int IgnoreRaycastLayer = 2;
    const float Diameter = 0.30f;
    const float Thickness = 0.006f;

    // Flota apenas sobre el piso: así no pelea con el brillo (z-fighting) de
    // los Teleport Pins que ya están dibujados en la escena.
    const float HoverHeight = 0.02f;

    readonly Transform _root;

    public TeleportPin(Color color, Material material)
    {
        var go = new GameObject("Teleport Destination Pin");
        go.layer = IgnoreRaycastLayer;
        _root = go.transform;

        var disc = CreateDisc(_root, material != null ? material : CreateTranslucentMaterial(color));
        disc.localPosition = new Vector3(0f, Thickness * 0.5f, 0f);
        disc.localScale = new Vector3(Diameter, Thickness * 0.5f, Diameter);

        go.SetActive(false);
    }

    public void Show(Vector3 position, Vector3 normal)
    {
        if (normal.sqrMagnitude < 0.0001f)
            normal = Vector3.up;
        else
            normal.Normalize();

        _root.SetPositionAndRotation(position + normal * HoverHeight, Quaternion.FromToRotation(Vector3.up, normal));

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

    static Transform CreateDisc(Transform parent, Material material)
    {
        var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.name = "Disc";
        disc.layer = IgnoreRaycastLayer;

        var discCollider = disc.GetComponent<Collider>();

        if (discCollider != null)
        {
            discCollider.enabled = false;
            UnityEngine.Object.Destroy(discCollider);
        }

        var renderer = disc.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        if (material != null)
            renderer.sharedMaterial = material;

        disc.transform.SetParent(parent, false);

        return disc.transform;
    }

    public static Material CreateTranslucentMaterial(Color color)
    {
        var shader = Shader.Find("Universal Render Pipeline/Unlit");

        if (shader == null)
            shader = Shader.Find("Sprites/Default");

        if (shader == null)
            return null;

        var material = new Material(shader) { name = "Teleport Destination Pin" };

        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", color);

        if (material.HasProperty("_Color"))
            material.SetColor("_Color", color);

        if (material.HasProperty("_Surface"))
        {
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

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
