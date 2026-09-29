using System;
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
/// Locomoción:
///  - Smooth walk: se camina con el joystick izquierdo. El teletransporte está apagado.
///  - Blink: el rayo láser de la mano derecha muestra el destino (joystick
///    derecho hacia adelante) y al soltar el jugador aparece ahí, con un
///    fundido a negro corto. Caminar con el joystick está apagado.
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

    [Header("Referencias (se buscan solas si se dejan vacías)")]

    public XROrigin xrOrigin;

    [Tooltip("ControllerInputActionManager del control izquierdo.")]
    public ControllerInputActionManager leftHandInput;

    [Tooltip("ControllerInputActionManager del control derecho.")]
    public ControllerInputActionManager rightHandInput;

    public ContinuousMoveProvider moveProvider;
    public TeleportationProvider teleportationProvider;

    [Tooltip("El rayo de teletransporte de la mano derecha (Teleport Interactor).")]
    public XRRayInteractor rightTeleportInteractor;

    // --- estado público ------------------------------------------------------

    public bool SmoothWalk { get; private set; }
    public bool SmoothTurn { get; private set; }

    /// <summary>Se dispara cuando cambia cualquiera de los dos modos.</summary>
    public event Action Changed;

    ScreenFader _fader;

    void Awake()
    {
        FindReferences();
    }

    void Start()
    {
        // La mano izquierda queda siempre en "movimiento continuo" dentro del
        // ControllerInputActionManager: así su joystick nunca teletransporta ni
        // gira. Si se camina o no lo decide el move provider (abajo).
        if (leftHandInput != null)
            leftHandInput.smoothMotionEnabled = true;

        // La mano derecha queda siempre en "teletransporte + giro": el
        // teletransporte se prende o apaga con su rayo.
        if (rightHandInput != null)
            rightHandInput.smoothMotionEnabled = false;

        var cam = xrOrigin != null && xrOrigin.Camera != null ? xrOrigin.Camera : Camera.main;
        _fader = ScreenFader.GetOrCreate(cam);

        if (teleportationProvider != null)
        {
            if (teleportationProvider.delayTime < blinkFadeOut)
                teleportationProvider.delayTime = blinkFadeOut;

            teleportationProvider.locomotionStateChanged += OnTeleportStateChanged;
        }

        SetSmoothWalk(startWithSmoothWalk);
        SetSmoothTurn(startWithSmoothTurn);
    }

    void OnDestroy()
    {
        if (teleportationProvider != null)
            teleportationProvider.locomotionStateChanged -= OnTeleportStateChanged;
    }

    // --- API -----------------------------------------------------------------

    /// <summary>true = smooth walk (joystick izquierdo), false = blink (rayo derecho).</summary>
    public void SetSmoothWalk(bool smooth)
    {
        SmoothWalk = smooth;

        if (moveProvider != null)
            moveProvider.enabled = smooth;

        if (rightTeleportInteractor != null)
            rightTeleportInteractor.enabled = !smooth;
        else if (teleportationProvider != null)
            teleportationProvider.enabled = !smooth;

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

        if (rightTeleportInteractor == null)
        {
            // Incluye inactivos: el Teleport Interactor empieza apagado y el
            // ControllerInputActionManager lo activa al empujar el joystick.
            foreach (var ray in xrOrigin.GetComponentsInChildren<XRRayInteractor>(true))
            {
                if (ray.name.ToLowerInvariant().Contains("teleport") &&
                    HandSide.IsRight(ray.transform, xrOrigin.transform))
                {
                    rightTeleportInteractor = ray;
                    break;
                }
            }
        }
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
