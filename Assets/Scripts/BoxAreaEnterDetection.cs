using UnityEngine;

/// <summary>
/// Plays a sound effect when an object with a given tag enters the area.
/// Put this on "Cube Area Green" (or any copy of it). It automatically finds the
/// BoxCollider on the child named "Cube_COL", turns it into a trigger, and
/// listens for objects entering it.
/// </summary>
[DisallowMultipleComponent]
public class BoxAreaEnterDetection : MonoBehaviour
{
    [Header("Required")]

    [Tooltip("Sound effect played when a tagged object enters the area.")]
    public AudioClip soundEffect;

    [Tooltip("Only objects carrying this tag will trigger the sound.")]
    public string tagToLookFor = "GreenObject";

    [Header("Setup")]

    [Tooltip("Name of the child GameObject that holds the collider for the area.")]
    public string colliderChildName = "Cube_COL";

    [Tooltip("Volume of the sound effect (0 to 1).")]
    [Range(0f, 1f)]
    public float volume = 1f;

    [Tooltip("If the entering collider is untagged, also check the tag of the " +
             "Rigidbody it belongs to. Useful for grabbable objects whose collider " +
             "sits on a child while the tag lives on the root.")]
    public bool alsoCheckRigidbodyTag = true;

    [Tooltip("Ignore new entries while the sound is still playing.")]
    public bool ignoreWhileSoundPlaying = false;

    // --- internals -----------------------------------------------------------

    private AudioSource _audioSource;
    private Collider _areaCollider;

    private void Awake()
    {
        SetUpAudioSource();
        SetUpAreaCollider();
    }

    private void SetUpAudioSource()
    {
        _audioSource = GetComponent<AudioSource>();

        if (_audioSource == null)
            _audioSource = gameObject.AddComponent<AudioSource>();

        _audioSource.playOnAwake = false;
        _audioSource.spatialBlend = 1f; // 3D sound, positioned in the world (VR)
    }

    private void SetUpAreaCollider()
    {
        _areaCollider = FindAreaCollider();

        if (_areaCollider == null)
        {
            Debug.LogError(
                $"[{name}] BoxAreaEnterDetection could not find a collider. " +
                $"Expected a child named '{colliderChildName}' with a Collider on it.",
                this);
            return;
        }

        // Trigger events only fire on colliders marked as triggers.
        if (!_areaCollider.isTrigger)
        {
            _areaCollider.isTrigger = true;
            Debug.LogWarning(
                $"[{name}] The collider on '{_areaCollider.name}' was not a trigger. " +
                "It has been switched to Is Trigger at runtime. Tick 'Is Trigger' " +
                "on the collider in the Inspector to make this permanent.",
                _areaCollider);
        }

        // Unity delivers OnTriggerEnter to the GameObject that owns the collider.
        // Since the collider lives on a child, a small relay forwards the event here.
        if (_areaCollider.gameObject != gameObject)
        {
            var relay = _areaCollider.gameObject.GetComponent<BoxAreaTriggerRelay>();

            if (relay == null)
                relay = _areaCollider.gameObject.AddComponent<BoxAreaTriggerRelay>();

            relay.owner = this;
        }
    }

    private Collider FindAreaCollider()
    {
        // 1. A child with the expected name.
        foreach (var candidate in GetComponentsInChildren<Collider>(true))
        {
            if (candidate.name == colliderChildName)
                return candidate;
        }

        // 2. A collider on this GameObject itself.
        var own = GetComponent<Collider>();
        if (own != null)
            return own;

        // 3. Any collider anywhere below.
        return GetComponentInChildren<Collider>(true);
    }

    // --- trigger handling ----------------------------------------------------

    // Fires when the collider is on this GameObject.
    private void OnTriggerEnter(Collider other)
    {
        HandleEnter(other);
    }

    // Called by the relay when the collider is on a child.
    internal void HandleEnter(Collider other)
    {
        if (!HasWantedTag(other))
            return;

        if (ignoreWhileSoundPlaying && _audioSource.isPlaying)
            return;

        PlaySound();
    }

    private bool HasWantedTag(Collider other)
    {
        if (string.IsNullOrEmpty(tagToLookFor))
            return false;

        if (other.CompareTag(tagToLookFor))
            return true;

        if (alsoCheckRigidbodyTag &&
            other.attachedRigidbody != null &&
            other.attachedRigidbody.CompareTag(tagToLookFor))
            return true;

        return false;
    }

    private void PlaySound()
    {
        if (soundEffect == null)
        {
            Debug.LogWarning($"[{name}] No Sound Effect assigned.", this);
            return;
        }

        _audioSource.PlayOneShot(soundEffect, volume);
    }
}

/// <summary>
/// Forwards trigger events from the child collider up to BoxAreaEnterDetection.
/// Added automatically at runtime — you do not need to attach this yourself.
/// </summary>
[DisallowMultipleComponent]
public class BoxAreaTriggerRelay : MonoBehaviour
{
    [HideInInspector] public BoxAreaEnterDetection owner;

    private void OnTriggerEnter(Collider other)
    {
        if (owner != null)
            owner.HandleEnter(other);
    }
}
