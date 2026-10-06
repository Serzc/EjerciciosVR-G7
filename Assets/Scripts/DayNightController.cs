using System;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Los tres momentos del día que ofrece el menú.</summary>
public enum TimeOfDay
{
    Dia = 0,
    Mediodia = 1,
    Noche = 2,
}

/// <summary>
/// Cambia el momento del día (día, mediodía, noche) con un fundido a negro
/// corto: la vista se oscurece, se cambia la luz y, al volver, ya se ve el
/// cambio.
///
/// Cada momento es un "preset" editable en el Inspector: posición, color e
/// intensidad del sol y de la luna, luz ambiente, niebla y el cielo.
///
/// Cielo (BOXOPHOBIC Skybox Cubemap Extended / Cubemap Blend):
///  - Pongan en "Skybox Material" un material con el shader
///    Skybox/Cubemap Extended o Skybox/Cubemap Blend.
///  - Cada preset puede cambiar el cubemap (_Tex), la exposición, el tinte y
///    la rotación. Con Cubemap Blend también el valor de mezcla
///    (_CubemapTransition) hacia el cubemap de _Tex_Blend (p. ej. un cielo
///    nocturno).
///  - Si el material no tiene alguna de esas propiedades, se ignora.
///
/// Pongan este componente en cualquier GameObject. SettingsMenu lo encuentra
/// (o lo crea con los valores por defecto).
/// </summary>
[DisallowMultipleComponent]
public class DayNightController : MonoBehaviour
{
    [Serializable]
    public class Preset
    {
        public string label = "Día";

        [Header("Sol")]
        [Tooltip("Rotación de la Directional Light del sol (X = altura sobre el horizonte, Y = dirección).")]
        public Vector3 sunRotation = new Vector3(25f, 60f, 0f);
        public Color sunColor = Color.white;
        public float sunIntensity = 1f;
        public bool sunShadows = true;

        [Header("Luna")]
        public Vector3 moonRotation = new Vector3(45f, 220f, 0f);
        public Color moonColor = new Color(0.6f, 0.7f, 1f);
        [Tooltip("0 = sin luna.")]
        public float moonIntensity = 0f;

        [Header("Ambiente")]
        [Tooltip("Color ambiente (se usa si Environment Lighting Source es Color o Gradient).")]
        public Color ambientColor = new Color(0.5f, 0.55f, 0.6f);
        [Tooltip("Intensidad ambiente (se usa si Environment Lighting Source es Skybox).")]
        public float ambientIntensity = 1f;
        public Color fogColor = new Color(0.75f, 0.8f, 0.85f);

        [Header("Cielo")]
        [Tooltip("Opcional. Cubemap para este momento (_Tex). Vacío = no cambia.")]
        public Cubemap skyCubemap;
        public float skyExposure = 1f;
        [Tooltip("Gris medio (0.5) = sin tinte.")]
        public Color skyTint = new Color(0.5f, 0.5f, 0.5f, 1f);
        [Tooltip("Rotación del cielo en grados (necesita 'Enable Rotation' en el material).")]
        public float skyRotation = 0f;
        [Tooltip("Solo Cubemap Blend: 0 = _Tex, 1 = _Tex_Blend.")]
        [Range(0f, 1f)]
        public float skyBlend = 0f;
    }

    [Header("Momento inicial")]
    public TimeOfDay startTime = TimeOfDay.Mediodia;

    [Header("Presets (Día, Mediodía, Noche)")]
    public Preset dia = new Preset
    {
        label = "Día",
        sunRotation = new Vector3(18f, 70f, 0f),
        sunColor = new Color(1f, 0.84f, 0.68f),
        sunIntensity = 1f,
        ambientColor = new Color(0.50f, 0.52f, 0.58f),
        ambientIntensity = 0.9f,
        fogColor = new Color(0.80f, 0.76f, 0.72f),
        skyExposure = 1f,
        skyTint = new Color(0.52f, 0.48f, 0.45f, 1f),
    };

    public Preset mediodia = new Preset
    {
        label = "Mediodía",
        sunRotation = new Vector3(75f, 30f, 0f),
        // Mediodía cálido / anaranjado.
        sunColor = new Color(1f, 0.72f, 0.42f),
        sunIntensity = 1.4f,
        ambientColor = new Color(0.70f, 0.58f, 0.46f),
        ambientIntensity = 1.1f,
        fogColor = new Color(0.92f, 0.74f, 0.55f),
        skyExposure = 1.3f,
        skyTint = new Color(0.62f, 0.48f, 0.36f, 1f),
    };

    public Preset noche = new Preset
    {
        label = "Noche",
        sunRotation = new Vector3(-30f, 60f, 0f),
        sunIntensity = 0f,
        sunShadows = false,
        moonRotation = new Vector3(50f, 220f, 0f),
        moonColor = new Color(0.55f, 0.65f, 1f),
        moonIntensity = 0.25f,
        ambientColor = new Color(0.05f, 0.07f, 0.14f),
        ambientIntensity = 0.35f,
        fogColor = new Color(0.03f, 0.04f, 0.08f),
        skyExposure = 0.15f,
        skyTint = new Color(0.28f, 0.32f, 0.5f, 1f),
    };

    [Header("Luces (se buscan / crean solas si se dejan vacías)")]

    [Tooltip("Directional Light del sol. Vacío = la primera Directional Light de la escena.")]
    public Light sun;

    [Tooltip("Directional Light de la luna. Vacío = se crea una.")]
    public Light moon;

    [Tooltip("Opcional. Objeto visible del sol en el cielo; se coloca en la dirección de la luz.")]
    public Transform sunVisual;

    [Tooltip("Opcional. Objeto visible de la luna en el cielo.")]
    public Transform moonVisual;

    [Tooltip("Distancia a la que se colocan los objetos visibles del sol y la luna.")]
    public float celestialDistance = 400f;

    [Header("Cielo")]

    [Tooltip("Material del skybox (Cubemap Extended o Cubemap Blend). Vacío = el de la escena.")]
    public Material skyboxMaterial;

    [Header("Transición")]

    public float fadeOutTime = 0.25f;
    public float holdTime = 0.1f;
    public float fadeInTime = 0.35f;

    // --- estado público ------------------------------------------------------

    public TimeOfDay Current { get; private set; }

    /// <summary>true mientras dura el fundido.</summary>
    public bool IsTransitioning { get; private set; }

    /// <summary>Se dispara cuando el cambio ya se aplicó (con la vista en negro).</summary>
    public event Action<TimeOfDay> Changed;

    Material _skyInstance;

    static readonly int TexId = Shader.PropertyToID("_Tex");
    static readonly int ExposureId = Shader.PropertyToID("_Exposure");
    static readonly int TintId = Shader.PropertyToID("_TintColor");
    static readonly int RotationId = Shader.PropertyToID("_Rotation");
    static readonly int BlendId = Shader.PropertyToID("_CubemapTransition");

    void Awake()
    {
        FindLights();

        // Copia del material: así no se modifica el asset mientras se prueba en el editor.
        var source = skyboxMaterial != null ? skyboxMaterial : RenderSettings.skybox;

        if (source != null)
        {
            _skyInstance = new Material(source);
            RenderSettings.skybox = _skyInstance;
        }

        Current = startTime;
        Apply(GetPreset(startTime));
    }

    void OnDestroy()
    {
        if (_skyInstance != null)
            Destroy(_skyInstance);
    }

    // --- API -----------------------------------------------------------------

    /// <summary>Cambia al momento del día con el fundido a negro.</summary>
    public void SetTimeOfDay(TimeOfDay time)
    {
        if (IsTransitioning)
            return;

        var cam = Camera.main;
        var origin = FindAnyObjectByType<XROrigin>();

        if (origin != null && origin.Camera != null)
            cam = origin.Camera;

        var fader = ScreenFader.GetOrCreate(cam);

        if (fader == null)
        {
            ApplyNow(time);
            return;
        }

        IsTransitioning = true;

        fader.FadeOutIn(fadeOutTime, holdTime, fadeInTime, () =>
        {
            ApplyNow(time);
            IsTransitioning = false;
        });
    }

    /// <summary>Versión con int, para conectarla desde eventos de UI en el Inspector.</summary>
    public void SetTimeOfDay(int time) => SetTimeOfDay((TimeOfDay)time);

    /// <summary>Cambia al instante, sin fundido.</summary>
    public void ApplyNow(TimeOfDay time)
    {
        Current = time;
        Apply(GetPreset(time));
        Changed?.Invoke(time);
    }

    public Preset GetPreset(TimeOfDay time)
    {
        switch (time)
        {
            case TimeOfDay.Dia: return dia;
            case TimeOfDay.Noche: return noche;
            default: return mediodia;
        }
    }

    [ContextMenu("Vista previa: Día")]
    void PreviewDia() => PreviewInEditor(TimeOfDay.Dia);

    [ContextMenu("Vista previa: Mediodía")]
    void PreviewMediodia() => PreviewInEditor(TimeOfDay.Mediodia);

    [ContextMenu("Vista previa: Noche")]
    void PreviewNoche() => PreviewInEditor(TimeOfDay.Noche);

    void PreviewInEditor(TimeOfDay time)
    {
        // Solo luces: el cielo y el ambiente se tocan en Play para no modificar assets.
        FindLights(false);
        ApplyLights(GetPreset(time));
    }

    // --- aplicar -------------------------------------------------------------

    void Apply(Preset p)
    {
        if (p == null)
            return;

        ApplyLights(p);

        switch (RenderSettings.ambientMode)
        {
            case AmbientMode.Skybox:
                RenderSettings.ambientIntensity = p.ambientIntensity;
                break;

            case AmbientMode.Trilight:
                RenderSettings.ambientSkyColor = p.ambientColor;
                RenderSettings.ambientEquatorColor = p.ambientColor * 0.75f;
                RenderSettings.ambientGroundColor = p.ambientColor * 0.45f;
                break;

            default:
                RenderSettings.ambientLight = p.ambientColor;
                break;
        }

        RenderSettings.fogColor = p.fogColor;

        if (_skyInstance != null)
        {
            if (p.skyCubemap != null && _skyInstance.HasProperty(TexId))
                _skyInstance.SetTexture(TexId, p.skyCubemap);

            if (_skyInstance.HasProperty(ExposureId))
                _skyInstance.SetFloat(ExposureId, p.skyExposure);

            if (_skyInstance.HasProperty(TintId))
                _skyInstance.SetColor(TintId, p.skyTint);

            if (_skyInstance.HasProperty(RotationId))
                _skyInstance.SetFloat(RotationId, p.skyRotation);

            if (_skyInstance.HasProperty(BlendId))
                _skyInstance.SetFloat(BlendId, p.skyBlend);
        }

        // Recalcula la luz ambiente y los reflejos que vienen del cielo. Es
        // caro, pero pasa una sola vez y con la vista en negro.
        DynamicGI.UpdateEnvironment();
    }

    void ApplyLights(Preset p)
    {
        if (sun != null)
        {
            sun.transform.rotation = Quaternion.Euler(p.sunRotation);
            sun.color = p.sunColor;
            sun.intensity = p.sunIntensity;
            sun.enabled = p.sunIntensity > 0.001f;
            sun.shadows = p.sunShadows ? LightShadows.Soft : LightShadows.None;
            RenderSettings.sun = sun;
        }

        if (moon != null)
        {
            moon.transform.rotation = Quaternion.Euler(p.moonRotation);
            moon.color = p.moonColor;
            moon.intensity = p.moonIntensity;
            moon.enabled = p.moonIntensity > 0.001f;
            moon.shadows = LightShadows.None;
        }

        PlaceVisual(sunVisual, sun, p.sunIntensity > 0.001f);
        PlaceVisual(moonVisual, moon, p.moonIntensity > 0.001f);
    }

    void PlaceVisual(Transform visual, Light light, bool visible)
    {
        if (visual == null)
            return;

        visual.gameObject.SetActive(visible && light != null);

        if (light == null)
            return;

        // La luz apunta hacia la escena; el astro está en la dirección contraria.
        visual.position = -light.transform.forward * celestialDistance;
        visual.rotation = Quaternion.LookRotation(light.transform.forward);
    }

    void FindLights(bool createMoon = true)
    {
        if (sun == null)
            sun = RenderSettings.sun;

        if (sun == null)
        {
            foreach (var light in Resources.FindObjectsOfTypeAll<Light>())
            {
                // FindObjectsOfTypeAll también devuelve prefabs: solo sirven los de la escena.
                if (light.gameObject.scene.IsValid() && light.type == LightType.Directional && light != moon)
                {
                    sun = light;
                    break;
                }
            }
        }

        if (sun == null)
            Debug.LogWarning($"[{name}] No se encontró la Directional Light del sol.", this);

        if (moon == null && createMoon && Application.isPlaying)
        {
            var go = new GameObject("Moon");
            go.transform.SetParent(transform, false);
            moon = go.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.shadows = LightShadows.None;
            moon.enabled = false;
        }
    }
}
