using UnityEngine;

/// <summary>
/// Sonido del juego: ambiente según el momento del día, pasos y puertas.
/// Se crea solo al iniciar; los clips están en Resources/Audio (CC0, ver CREDITS.txt).
/// </summary>
[DisallowMultipleComponent]
public class GameAudio : MonoBehaviour
{
    [Header("Ambiente")]
    [Range(0f, 1f)] public float dayVolume = 0.12f;
    [Range(0f, 1f)] public float middayVolume = 0.07f;
    [Range(0f, 1f)] public float nightVolume = 0.15f;
    [Tooltip("Segundos del fundido al cambiar de momento del día.")]
    public float crossfade = 2f;

    [Header("Pasos")]
    [Range(0f, 1f)] public float stepVolume = 0.35f;
    [Tooltip("Metros entre pasos a tamaño real (se escala con la altura del jugador).")]
    public float strideLength = 0.75f;

    [Header("Puertas")]
    [Range(0f, 1f)] public float doorVolume = 0.8f;

    static GameAudio _instance;

    AudioClip _day, _night, _doorOpen;
    AudioClip[] _doorClose, _steps;
    AudioSource _ambA, _ambB, _stepSource;
    DayNightController _dayNight;
    Transform _origin, _head;
    Vector3 _lastFeet;
    float _walked;
    int _lastStep = -1;
    TimeOfDay _time;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate()
    {
        if (FindAnyObjectByType<GameAudio>() == null)
            new GameObject("Game Audio").AddComponent<GameAudio>();
    }

    /// <summary>Lo llama DoorInteraction al abrir o cerrar.</summary>
    public static void PlayDoor(Vector3 position, bool open)
    {
        if (_instance == null) return;
        var clip = open ? _instance._doorOpen : Pick(_instance._doorClose, -1);
        if (clip != null) PlayAt(clip, position, _instance.doorVolume);
    }

    void Awake()
    {
        _instance = this;
        _day = Resources.Load<AudioClip>("Audio/Ambient/ambient_day_birds");
        _night = Resources.Load<AudioClip>("Audio/Ambient/ambient_night_crickets");
        _doorOpen = Resources.Load<AudioClip>("Audio/Doors/door_open_01");
        _doorClose = Resources.LoadAll<AudioClip>("Audio/Doors");
        _doorClose = System.Array.FindAll(_doorClose, c => c.name.StartsWith("door_close"));
        _steps = Resources.LoadAll<AudioClip>("Audio/Steps");

        _ambA = NewSource(true); _ambB = NewSource(true);
        _stepSource = NewSource(false);
    }

    void Start()
    {
        _dayNight = FindAnyObjectByType<DayNightController>();
        var xr = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        if (xr != null) { _origin = xr.transform; _head = xr.Camera != null ? xr.Camera.transform : null; }
        if (_head == null && Camera.main != null) _head = Camera.main.transform;
        if (_head != null) _lastFeet = Feet();

        _time = _dayNight != null ? _dayNight.Current : TimeOfDay.Dia;
        var (clip, vol) = AmbientFor(_time);
        _ambA.clip = clip; _ambA.volume = vol;
        if (clip != null) _ambA.Play();
    }

    void Update()
    {
        UpdateAmbient();
        UpdateSteps();
    }

    // --- ambiente --------------------------------------------------------------

    (AudioClip, float) AmbientFor(TimeOfDay t) => t switch
    {
        TimeOfDay.Noche => (_night, nightVolume),
        TimeOfDay.Mediodia => (_day, middayVolume),
        _ => (_day, dayVolume),
    };

    void UpdateAmbient()
    {
        if (_dayNight != null && _dayNight.Current != _time)
        {
            _time = _dayNight.Current;
            // A queda sonando el nuevo, B se desvanece con el anterior.
            (_ambA, _ambB) = (_ambB, _ambA);
            var (clip, _) = AmbientFor(_time);
            if (_ambA.clip != clip || !_ambA.isPlaying) { _ambA.clip = clip; _ambA.volume = 0f; if (clip != null) _ambA.Play(); }
        }

        var (_, target) = AmbientFor(_time);
        float step = Time.deltaTime / Mathf.Max(0.01f, crossfade);
        _ambA.volume = Mathf.MoveTowards(_ambA.volume, target, step * Mathf.Max(target, 0.05f));
        _ambB.volume = Mathf.MoveTowards(_ambB.volume, 0f, step * 0.2f);
        if (_ambB.isPlaying && _ambB.volume <= 0f) _ambB.Stop();
    }

    // --- pasos -----------------------------------------------------------------

    Vector3 Feet()
    {
        var p = _head.position;
        if (_origin != null) p.y = _origin.position.y;
        return p;
    }

    void UpdateSteps()
    {
        if (_head == null || _steps.Length == 0) return;

        var feet = Feet();
        var delta = feet - _lastFeet;
        _lastFeet = feet;
        delta.y = 0f;

        float scale = _origin != null ? _origin.lossyScale.y : 1f;
        float d = delta.magnitude;

        // Un salto grande en un frame es un blink/teletransporte, no una caminata.
        if (d > 1f * scale) { _walked = 0f; return; }
        // Head sway while standing still is not walking.
        if (d < 0.3f * scale * Time.deltaTime) return;

        _walked += d;
        float stride = strideLength * scale;
        if (_walked < stride) return;
        _walked -= stride;

        var clip = Pick(_steps, _lastStep);
        _lastStep = System.Array.IndexOf(_steps, clip);
        _stepSource.pitch = Random.Range(0.92f, 1.08f) / Mathf.Sqrt(Mathf.Max(0.3f, scale)); // más pequeño = más agudo
        _stepSource.PlayOneShot(clip, stepVolume * Random.Range(0.85f, 1f));
    }

    // --- util ------------------------------------------------------------------

    AudioSource NewSource(bool loop)
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.loop = loop;
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        return s;
    }

    static AudioClip Pick(AudioClip[] clips, int avoid)
    {
        if (clips == null || clips.Length == 0) return null;
        int i = Random.Range(0, clips.Length);
        if (i == avoid && clips.Length > 1) i = (i + 1) % clips.Length;
        return clips[i];
    }

    static void PlayAt(AudioClip clip, Vector3 position, float volume)
    {
        var go = new GameObject("Door Sound");
        go.transform.position = position;
        var s = go.AddComponent<AudioSource>();
        s.clip = clip;
        s.volume = volume;
        s.spatialBlend = 1f;      // 3D: se oye desde la puerta
        s.minDistance = 1f;
        s.maxDistance = 15f;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.Play();
        Destroy(go, clip.length + 0.1f);
    }
}
