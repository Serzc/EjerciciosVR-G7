using UnityEngine;
using Unity.XR.CoreUtils;

/// <summary>
/// Turns a cube (or any object with a collider) into a teleporter pad.
///
/// Put this component on BOTH cubes (the orange one and the light blue one) and
/// drag each cube into the other's "Destination" field. When the player walks
/// into one pad, the XR Origin is moved so the player is standing on the other.
///
/// The script finds the collider automatically (a child named "Cube_COL", the
/// collider on this object, or the first one it finds underneath), forces it to
/// "Is Trigger", and forwards the trigger events if the collider sits on a child.
/// </summary>
[DisallowMultipleComponent]
public class TeleporterPad : MonoBehaviour
{
    [Header("Required")]

    [Tooltip("The pad the player is sent to when they step on THIS pad. " +
             "On the orange cube point this at the light blue one, and vice versa.")]
    public TeleporterPad destination;

    [Header("Arrival")]

    [Tooltip("Where the player lands, relative to the destination pad " +
             "(local space). Y is usually the height of the top of the cube.")]
    public Vector3 arrivalOffset = new Vector3(0f, 0.5f, 0f);

    [Tooltip("If ticked, the player is also turned to face the destination " +
             "pad's blue (forward) axis. If not, they keep looking the same way.")]
    public bool matchDestinationRotation = false;

    [Header("Behaviour")]

    [Tooltip("Seconds before this pad can teleport the player again.")]
    public float cooldown = 0.5f;

    [Tooltip("Sound played at the moment of teleporting. Optional.")]
    public AudioClip teleportSound;

    [Range(0f, 1f)]
    public float volume = 1f;

    [Header("Setup")]

    [Tooltip("Name of the child GameObject that holds the pad's collider.")]
    public string colliderChildName = "Cube_COL";

    [Tooltip("Tag used to recognise the player when no XR Origin is found " +
             "(useful when testing with a non-VR capsule).")]
    public string playerTag = "Player";

    // --- internals -----------------------------------------------------------

    private AudioSource _audioSource;
    private Collider _padCollider;
    private float _readyAtTime;

    /// <summary>
    /// True while the player is standing on this pad because they were just
    /// teleported here. Stops the two pads from bouncing the player back and forth.
    /// </summary>
    private bool _arrivedHere;

    private void Awake()
    {
        SetUpAudioSource();
        SetUpPadCollider();
    }

    private void SetUpAudioSource()
    {
        _audioSource = GetComponent<AudioSource>();

        if (_audioSource == null)
            _audioSource = gameObject.AddComponent<AudioSource>();

        _audioSource.playOnAwake = false;
        _audioSource.spatialBlend = 1f; // 3D sound, positioned in the world (VR)
    }

    private void SetUpPadCollider()
    {
        _padCollider = FindPadCollider();

        if (_padCollider == null)
        {
            Debug.LogError(
                $"[{name}] TeleporterPad could not find a collider. " +
                $"Expected a child named '{colliderChildName}' with a Collider on it.",
                this);
            return;
        }

        if (!_padCollider.isTrigger)
        {
            _padCollider.isTrigger = true;
            Debug.LogWarning(
                $"[{name}] The collider on '{_padCollider.name}' was not a trigger. " +
                "It has been switched to Is Trigger at runtime. Tick 'Is Trigger' " +
                "on the collider in the Inspector to make this permanent.",
                _padCollider);
        }

        // Unity delivers trigger events to the GameObject that owns the collider.
        // If the collider lives on a child, a small relay forwards them up here.
        if (_padCollider.gameObject != gameObject)
        {
            var relay = _padCollider.gameObject.GetComponent<TeleporterTriggerRelay>();

            if (relay == null)
                relay = _padCollider.gameObject.AddComponent<TeleporterTriggerRelay>();

            relay.owner = this;
        }
    }

    private Collider FindPadCollider()
    {
        foreach (var candidate in GetComponentsInChildren<Collider>(true))
        {
            if (candidate.name == colliderChildName)
                return candidate;
        }

        var own = GetComponent<Collider>();
        if (own != null)
            return own;

        return GetComponentInChildren<Collider>(true);
    }

    // --- trigger handling ----------------------------------------------------

    private void OnTriggerEnter(Collider other) => HandleEnter(other);
    private void OnTriggerExit(Collider other) => HandleExit(other);

    internal void HandleEnter(Collider other)
    {
        // The player was placed here by the other pad: wait until they step off.
        if (_arrivedHere)
            return;

        if (Time.time < _readyAtTime)
            return;

        if (destination == null)
        {
            Debug.LogWarning($"[{name}] No Destination assigned on this teleporter.", this);
            return;
        }

        if (destination == this)
        {
            Debug.LogWarning($"[{name}] Destination points at itself.", this);
            return;
        }

        var origin = FindXROrigin(other);

        if (origin != null)
        {
            TeleportRig(origin);
            return;
        }

        // Fallback for a plain (non-VR) player object, e.g. while testing in the editor.
        var player = FindTaggedPlayer(other);

        if (player != null)
            TeleportTransform(player);
    }

    internal void HandleExit(Collider other)
    {
        if (!_arrivedHere)
            return;

        if (FindXROrigin(other) != null || FindTaggedPlayer(other) != null)
            _arrivedHere = false;
    }

    // --- player lookup -------------------------------------------------------

    private XROrigin FindXROrigin(Collider other)
    {
        var origin = other.GetComponentInParent<XROrigin>();

        if (origin == null && other.attachedRigidbody != null)
            origin = other.attachedRigidbody.GetComponentInParent<XROrigin>();

        return origin;
    }

    private Transform FindTaggedPlayer(Collider other)
    {
        if (string.IsNullOrEmpty(playerTag))
            return null;

        if (other.CompareTag(playerTag))
            return other.transform;

        if (other.attachedRigidbody != null && other.attachedRigidbody.CompareTag(playerTag))
            return other.attachedRigidbody.transform;

        return null;
    }

    // --- teleporting ---------------------------------------------------------

    /// <summary>World position the player should end up standing on.</summary>
    public Vector3 ArrivalPoint => transform.TransformPoint(arrivalOffset);

    private void TeleportRig(XROrigin origin)
    {
        var rig = origin.transform;
        var camera = origin.Camera != null ? origin.Camera.transform : Camera.main.transform;

        // Where the player is standing right now: the camera, projected down to
        // the floor of the rig. Moving the rig by the difference keeps the head
        // set / play area alignment intact.
        var feet = new Vector3(camera.position.x, rig.position.y, camera.position.z);
        var arrival = destination.ArrivalPoint;

        // A CharacterController (if the rig has one) would fight a direct move.
        var controller = origin.GetComponentInChildren<CharacterController>();
        var hadController = controller != null && controller.enabled;

        if (hadController)
            controller.enabled = false;

        if (matchDestinationRotation)
        {
            var currentYaw = Vector3.ProjectOnPlane(camera.forward, Vector3.up);
            var wantedYaw = Vector3.ProjectOnPlane(destination.transform.forward, Vector3.up);

            if (currentYaw.sqrMagnitude > 0.0001f && wantedYaw.sqrMagnitude > 0.0001f)
            {
                var angle = Vector3.SignedAngle(currentYaw, wantedYaw, Vector3.up);
                rig.RotateAround(feet, Vector3.up, angle);

                // Rotating around the feet moved the camera, so recompute it.
                feet = new Vector3(camera.position.x, rig.position.y, camera.position.z);
            }
        }

        rig.position += arrival - feet;

        if (hadController)
            controller.enabled = true;

        FinishTeleport();
    }

    private void TeleportTransform(Transform player)
    {
        var controller = player.GetComponent<CharacterController>();
        var hadController = controller != null && controller.enabled;

        if (hadController)
            controller.enabled = false;

        player.position = destination.ArrivalPoint;

        if (matchDestinationRotation)
        {
            var wantedYaw = Vector3.ProjectOnPlane(destination.transform.forward, Vector3.up);

            if (wantedYaw.sqrMagnitude > 0.0001f)
                player.rotation = Quaternion.LookRotation(wantedYaw, Vector3.up);
        }

        if (hadController)
            controller.enabled = true;

        var body = player.GetComponent<Rigidbody>();

        if (body != null && !body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        FinishTeleport();
    }

    private void FinishTeleport()
    {
        PlaySound();

        _readyAtTime = Time.time + cooldown;

        // The player is now inside the other pad's trigger: tell it not to send
        // them straight back.
        destination._arrivedHere = true;
        destination._readyAtTime = Time.time + cooldown;
    }

    private void PlaySound()
    {
        if (teleportSound == null)
            return;

        _audioSource.PlayOneShot(teleportSound, volume);
    }

    // --- editor helpers ------------------------------------------------------

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(ArrivalPoint, 0.15f);

        if (destination == null || destination == this)
            return;

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(ArrivalPoint, destination.ArrivalPoint);
    }
}

/// <summary>
/// Forwards trigger events from a child collider up to the TeleporterPad.
/// Added automatically at runtime — you do not need to attach this yourself.
/// </summary>
[DisallowMultipleComponent]
public class TeleporterTriggerRelay : MonoBehaviour
{
    [HideInInspector] public TeleporterPad owner;

    private void OnTriggerEnter(Collider other)
    {
        if (owner != null)
            owner.HandleEnter(other);
    }

    private void OnTriggerExit(Collider other)
    {
        if (owner != null)
            owner.HandleExit(other);
    }
}
