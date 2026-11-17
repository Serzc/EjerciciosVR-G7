using System;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;

/// <summary>
/// Cambia la altura del jugador (agrandar / encoger) escalando el XR Origin
/// completo. La altura se pide en centímetros, entre Min y Max (60 a 195 cm).
///
/// La escala se calcula comparando la altura pedida con la altura real del
/// jugador, que se mide con el casco (altura de los ojos + la parte de arriba
/// de la cabeza). Así una persona de 160 cm y otra de 185 cm que piden
/// "120 cm" ven el mundo a la misma altura.
///
/// XRI ya multiplica la velocidad de caminata por la escala del Origin. Por
/// defecto se compensa para caminar igual de rápido con cualquier tamaño.
///
/// SettingsMenu lo agrega solo si no existe.
/// </summary>
[DisallowMultipleComponent]
public class PlayerHeightController : MonoBehaviour
{
    [Header("Rango")]

    [Tooltip("Altura mínima en centímetros.")]
    public float minHeightCm = 60f;

    [Tooltip("Altura máxima en centímetros.")]
    public float maxHeightCm = 195f;

    [Header("Altura real del jugador")]

    [Tooltip("Medir la altura real con el casco. Si se desmarca se usa Fallback Real Height.")]
    public bool measureRealHeight = true;

    [Tooltip("Distancia de los ojos a la parte de arriba de la cabeza, en cm.")]
    public float eyesToTopOfHeadCm = 11f;

    [Tooltip("Altura real que se usa si no se puede medir (o si la medición es absurda).")]
    public float fallbackRealHeightCm = 170f;

    [Header("Velocidad")]

    [Tooltip("Marcado: grande = más rápido, pequeño = más lento (lo que hace XRI). Desmarcado: misma velocidad con cualquier tamaño.")]
    public bool scaleMoveSpeed = false;

    [Header("Referencias (se buscan solas si se dejan vacías)")]

    public XROrigin xrOrigin;
    public ContinuousMoveProvider moveProvider;

    // --- estado público ------------------------------------------------------

    /// <summary>Escala actual del XR Origin (1 = tamaño real).</summary>
    public float Scale { get; private set; } = 1f;

    /// <summary>Altura real medida del jugador, en cm.</summary>
    public float RealHeightCm
    {
        get
        {
            if (measureRealHeight && xrOrigin != null)
            {
                // CameraInOriginSpaceHeight está en espacio local del Origin, así
                // que no depende de la escala actual.
                var measured = xrOrigin.CameraInOriginSpaceHeight * 100f + eyesToTopOfHeadCm;

                // Menos de 1 m suele significar que el casco todavía no tiene
                // tracking (o que la persona está sentada en el piso).
                if (measured >= 100f && measured <= 230f)
                    return measured;
            }

            return fallbackRealHeightCm;
        }
    }

    /// <summary>Altura que el jugador "tiene" ahora mismo en el mundo, en cm.</summary>
    public float CurrentHeightCm => RealHeightCm * Scale;

    /// <summary>Se dispara después de aplicar una altura nueva (en cm).</summary>
    public event Action<float> HeightChanged;

    float _baseMoveSpeed = -1f;

    void Awake()
    {
        if (xrOrigin == null)
            xrOrigin = FindAnyObjectByType<XROrigin>();

        if (moveProvider == null && xrOrigin != null)
            moveProvider = xrOrigin.GetComponentInChildren<ContinuousMoveProvider>(true);

        if (xrOrigin != null)
            Scale = xrOrigin.transform.localScale.y;
    }

    void Start()
    {
        if (moveProvider != null)
            _baseMoveSpeed = moveProvider.moveSpeed * (scaleMoveSpeed ? 1f : Scale);
    }

    // --- API -----------------------------------------------------------------

    /// <summary>Aplica una altura nueva en centímetros.</summary>
    public void SetHeightCm(float heightCm)
    {
        heightCm = Mathf.Clamp(heightCm, minHeightCm, maxHeightCm);
        SetScale(heightCm / Mathf.Max(1f, RealHeightCm));
        HeightChanged?.Invoke(heightCm);
    }

    /// <summary>Vuelve al tamaño real.</summary>
    public void ResetHeight()
    {
        SetScale(1f);
        HeightChanged?.Invoke(CurrentHeightCm);
    }

    void SetScale(float scale)
    {
        Scale = Mathf.Max(0.05f, scale);

        if (xrOrigin != null)
        {
            var origin = xrOrigin.transform;
            var cam = xrOrigin.Camera != null ? xrOrigin.Camera.transform : null;

            // El Origin se escala desde su pivote (el centro del área de juego).
            // Si el jugador no está parado justo ahí, se correría: guardamos el
            // punto del piso bajo su cabeza y lo devolvemos a ese lugar.
            var before = cam != null ? FloorPointUnder(origin, cam.position) : origin.position;

            origin.localScale = Vector3.one * Scale;

            if (cam != null)
                origin.position += before - FloorPointUnder(origin, cam.position);
        }

        // PhysX recommends skin ~10% of the radius. The rig ships with 0.08 on a 0.1 radius;
        // shrinking the rig makes that margin dominate and the capsule keeps depenetrating (sliding).
        var cc = xrOrigin != null ? xrOrigin.Origin.GetComponent<CharacterController>() : null;
        if (cc != null)
        {
            cc.skinWidth = Mathf.Max(0.001f, cc.radius * 0.1f * Scale);
            cc.minMoveDistance = 0f;
        }

        if (moveProvider != null && _baseMoveSpeed >= 0f)
            moveProvider.moveSpeed = _baseMoveSpeed * (scaleMoveSpeed ? 1f : 1f / Scale); // XRI ya aplica la escala
    }

    static Vector3 FloorPointUnder(Transform origin, Vector3 worldPoint)
    {
        var local = origin.InverseTransformPoint(worldPoint);
        local.y = 0f;
        return origin.TransformPoint(local);
    }
}
