using System.Collections.Generic;
using UnityEngine;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Turns a cube (or any object with a collider) into a teleporter pad.
///
/// Put this component on BOTH cubes (the orange one and the light blue one) and
/// drag each cube into the other's "Destination" field. Whatever enters the pad's
/// trigger volume — the player, or a thrown/dropped object — comes out at the
/// other pad.
///
/// IMPORTANT: this script never modifies the cube's own collider. It creates a
/// separate, invisible trigger volume as a child at runtime, so the cube keeps
/// colliding with the ground and with everything else exactly as before.
/// </summary>
[DisallowMultipleComponent]
public class TeleporterPad : MonoBehaviour
{
    [Header("Required")]

    [Tooltip("The pad that things are sent to when they enter THIS pad. " +
             "On the orange cube point this at the light blue one, and vice versa.")]
    public TeleporterPad destination;

    [Header("Arrival")]

    [Tooltip("Where the player lands, relative to the destination pad " +
             "(local space). Y is usually the height of the top of the cube.")]
    public Vector3 arrivalOffset = new Vector3(0f, 0.5f, 0f);

    [Tooltip("If ticked, the player is also turned to face the destination " +
             "pad's blue (forward) axis. If not, they keep looking the same way.")]
    public bool matchDestinationRotation = false;

    [Header("Objects")]

    [Tooltip("Teleport objects (balls, dice, grabbables...) that enter the pad, " +
             "not just the player.")]
    public bool teleportObjects = true;

    [Tooltip("Only objects with this tag are teleported. Leave empty to allow any object.")]
    public string objectTag = "";

    [Tooltip("Only teleport objects that have a Rigidbody. Keeps static scenery out.")]
    public bool requireRigidbody = true;

    [Tooltip("Only objects on these layers are teleported.")]
    public LayerMask objectLayers = ~0;

    [Tooltip("Do not teleport an object while the player is holding it. " +
             "Recommended — teleporting a held object fights the grab interactor.")]
    public bool ignoreHeldObjects = true;

    [Tooltip("Objects keep their position and angle relative to the pad, so a group " +
             "arriving together stays spread out. If unticked, everything lands on " +
             "the destination's arrival point.")]
    public bool keepRelativeObjectPlacement = true;

    [Tooltip("Objects keep their speed and spin through the teleport, rotated to " +
             "match the destination pad's facing. Unticked, they arrive at rest.")]
    public bool preserveObjectVelocity = true;

    [Header("Behaviour")]

    [Tooltip("Seconds before the same target can be teleported again.")]
    public float cooldown = 0.5f;

    [Tooltip("Sound played at the moment of teleporting. Optional.")]
    public AudioClip teleportSound;

    [Range(0f, 1f)]
    public float volume = 1f;

    [Header("Trigger volume")]

    [Tooltip("Name of the child GameObject whose collider gives the pad its size. " +
             "This collider is only measured — it is never turned into a trigger.")]
    public string colliderChildName = "Cube_COL";

    [Tooltip("How far the trigger volume reaches ABOVE the pad, in metres. " +
             "The player stands on top of the cube, so this needs to cover them.")]
    public float triggerHeightAbovePad = 2f;

    [Tooltip("Extra margin added around the sides of the trigger volume, in metres.")]
    public float triggerSidePadding = 0.05f;

    [Header("Setup")]

    [Tooltip("Tag used to recognise the player when no XR Origin is found " +
             "(useful when testing with a non-VR capsule).")]
    public string playerTag = "Player";

    // --- internals -----------------------------------------------------------

    private enum TargetKind { None, Rig, TaggedPlayer, Object }

    private AudioSource _audioSource;

    /// <summary>Targets that are on this pad because they were just teleported here.
    /// They are ignored until they leave, so the two pads cannot bounce them back
    /// and forth forever.</summary>
    private readonly HashSet<Transform> _restingHere = new HashSet<Transform>();

    /// <summary>Per-target cooldown, so one object being teleported does not block
    /// the others.</summary>
    private readonly Dictionary<Transform, float> _ignoreUntil = new Dictionary<Transform, float>();

    private void Awake()
    {
        SetUpAudioSource();
        BuildTriggerVolume();
    }

    private void SetUpAudioSource()
    {
        _audioSource = GetComponent<AudioSource>();

        if (_audioSource == null)
            _audioSource = gameObject.AddComponent<AudioSource>();

        _audioSource.playOnAwake = false;
        _audioSource.spatialBlend = 1f; // 3D sound, positioned in the world (VR)
    }

    // --- trigger volume ------------------------------------------------------

    /// <summary>
    /// Creates a child GameObject holding a trigger BoxCollider that matches the
    /// pad's footprint and reaches upward over it. The pad's real collider is
    /// left completely alone, so its physics behaviour does not change.
    /// </summary>
    private void BuildTriggerVolume()
    {
        var reference = FindReferenceCollider();

        if (reference == null)
        {
            Debug.LogError(
                $"[{name}] TeleporterPad found no collider to measure. " +
                $"Expected a child named '{colliderChildName}' with a Collider on it.",
                this);
            return;
        }

        // World-space bounds of the pad, converted into this object's local space.
        var worldBounds = reference.bounds;
        var localCenter = transform.InverseTransformPoint(worldBounds.center);

        var scale = transform.lossyScale;
        var localSize = new Vector3(
            worldBounds.size.x / Mathf.Max(Mathf.Abs(scale.x), 0.0001f),
            worldBounds.size.y / Mathf.Max(Mathf.Abs(scale.y), 0.0001f),
            worldBounds.size.z / Mathf.Max(Mathf.Abs(scale.z), 0.0001f));

        // Grow sideways by the padding, and upward so a player standing on the
        // top face is inside the volume.
        var padX = triggerSidePadding / Mathf.Max(Mathf.Abs(scale.x), 0.0001f);
        var padZ = triggerSidePadding / Mathf.Max(Mathf.Abs(scale.z), 0.0001f);
        var up = Mathf.Max(0f, triggerHeightAbovePad) / Mathf.Max(Mathf.Abs(scale.y), 0.0001f);

        localSize.x += padX * 2f;
        localSize.z += padZ * 2f;
        localSize.y += up;
        localCenter.y += up * 0.5f;

        var holder = new GameObject("TeleportTrigger");
        holder.transform.SetParent(transform, false);
        holder.transform.localPosition = Vector3.zero;
        holder.transform.localRotation = Quaternion.identity;
        holder.transform.localScale = Vector3.one;
        holder.layer = gameObject.layer;

        var box = holder.AddComponent<BoxCollider>();
        box.isTrigger = true;              // only THIS collider is a trigger
        box.center = localCenter;
        box.size = localSize;

        holder.AddComponent<TeleporterTriggerRelay>().owner = this;
    }

    private Collider FindReferenceCollider()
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

        // 3. Any collider anywhere below (ignoring a trigger we made earlier).
        foreach (var candidate in GetComponentsInChildren<Collider>(true))
        {
            if (candidate.GetComponent<TeleporterTriggerRelay>() == null)
                return candidate;
        }

        return null;
    }

    // --- trigger handling ----------------------------------------------------

    internal void HandleEnter(Collider other)
    {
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

        var kind = Resolve(other, out var target, out var origin, out var body);

        if (kind == TargetKind.None)
            return;

        // Already here because we just put it here, or still cooling down.
        if (_restingHere.Contains(target))
            return;

        if (_ignoreUntil.TryGetValue(target, out var readyAt) && Time.time < readyAt)
            return;

        switch (kind)
        {
            case TargetKind.Rig:
                TeleportRig(origin);
                break;

            case TargetKind.TaggedPlayer:
                TeleportPlayerTransform(target);
                break;

            case TargetKind.Object:
                TeleportObject(target, body);
                break;
        }

        FinishTeleport(target);
    }

    internal void HandleExit(Collider other)
    {
        var kind = Resolve(other, out var target, out _, out _);

        if (kind != TargetKind.None)
            _restingHere.Remove(target);
    }

    // --- deciding what entered -----------------------------------------------

    /// <summary>
    /// Works out what just entered the trigger: the XR rig, a stand-in player
    /// object, a teleportable object, or nothing we care about. <paramref name="target"/>
    /// is the root transform used for cooldown bookkeeping.
    /// </summary>
    private TargetKind Resolve(Collider other, out Transform target, out XROrigin origin, out Rigidbody body)
    {
        target = null;
        origin = null;
        body = other.attachedRigidbody;

        if (other == null)
            return TargetKind.None;

        // The player's rig.
        origin = other.GetComponentInParent<XROrigin>();

        if (origin == null && body != null)
            origin = body.GetComponentInParent<XROrigin>();

        if (origin != null)
        {
            target = origin.transform;
            return TargetKind.Rig;
        }

        // A plain player object, e.g. a capsule used for testing outside VR.
        if (!string.IsNullOrEmpty(playerTag))
        {
            if (other.CompareTag(playerTag))
            {
                target = other.transform;
                return TargetKind.TaggedPlayer;
            }

            if (body != null && body.CompareTag(playerTag))
            {
                target = body.transform;
                return TargetKind.TaggedPlayer;
            }
        }

        if (!teleportObjects)
            return TargetKind.None;

        // Everything else: a loose object.
        var root = body != null ? body.transform : other.transform;

        if (!PassesObjectFilters(other, root, body))
            return TargetKind.None;

        target = root;
        return TargetKind.Object;
    }

    private bool PassesObjectFilters(Collider other, Transform root, Rigidbody body)
    {
        // Never teleport a teleporter, or any part of one.
        if (root.GetComponentInParent<TeleporterPad>() != null)
            return false;

        if (root == transform || root.IsChildOf(transform) || root.IsChildOf(destination.transform))
            return false;

        if (requireRigidbody && body == null)
            return false;

        if ((objectLayers.value & (1 << other.gameObject.layer)) == 0)
            return false;

        if (!string.IsNullOrEmpty(objectTag) && !root.CompareTag(objectTag) && !other.CompareTag(objectTag))
            return false;

        if (ignoreHeldObjects && IsHeld(root))
            return false;

        return true;
    }

    private bool IsHeld(Transform root)
    {
        var grab = root.GetComponentInParent<XRGrabInteractable>();

        if (grab == null)
            grab = root.GetComponentInChildren<XRGrabInteractable>();

        return grab != null && grab.isSelected;
    }

    // --- teleporting ---------------------------------------------------------

    /// <summary>World position the player should end up standing on.</summary>
    public Vector3 ArrivalPoint => transform.TransformPoint(arrivalOffset);

    /// <summary>Rotation that carries something from this pad's frame into the
    /// destination pad's frame.</summary>
    private Quaternion PadToPadRotation =>
        destination.transform.rotation * Quaternion.Inverse(transform.rotation);

    private void TeleportRig(XROrigin origin)
    {
        var rig = origin.transform;
        var cam = origin.Camera != null ? origin.Camera.transform : Camera.main.transform;

        // Where the player is standing right now: the camera, projected down to
        // the floor of the rig. Moving the rig by the difference keeps the
        // play-area alignment and the headset height intact.
        var feet = new Vector3(cam.position.x, rig.position.y, cam.position.z);
        var arrival = destination.ArrivalPoint;

        var controller = origin.GetComponentInChildren<CharacterController>();
        var hadController = controller != null && controller.enabled;

        // A CharacterController caches its own position, so it has to be off
        // while the transform jumps, then told about the new spot afterwards.
        if (hadController)
            controller.enabled = false;

        if (matchDestinationRotation)
        {
            var currentYaw = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
            var wantedYaw = Vector3.ProjectOnPlane(destination.transform.forward, Vector3.up);

            if (currentYaw.sqrMagnitude > 0.0001f && wantedYaw.sqrMagnitude > 0.0001f)
            {
                var angle = Vector3.SignedAngle(currentYaw, wantedYaw, Vector3.up);
                rig.RotateAround(feet, Vector3.up, angle);

                // Rotating around the feet moved the camera, so recompute it.
                feet = new Vector3(cam.position.x, rig.position.y, cam.position.z);
            }
        }

        rig.position += arrival - feet;

        // Push the new transform into the physics engine before anything else
        // runs, so the player cannot fall through the floor for a frame.
        Physics.SyncTransforms();

        if (hadController)
            controller.enabled = true;
    }

    private void TeleportPlayerTransform(Transform player)
    {
        var controller = player.GetComponent<CharacterController>();
        var hadController = controller != null && controller.enabled;

        if (hadController)
            controller.enabled = false;

        var rotation = player.rotation;

        if (matchDestinationRotation)
        {
            var wantedYaw = Vector3.ProjectOnPlane(destination.transform.forward, Vector3.up);

            if (wantedYaw.sqrMagnitude > 0.0001f)
                rotation = Quaternion.LookRotation(wantedYaw, Vector3.up);
        }

        Place(player, player.GetComponent<Rigidbody>(), destination.ArrivalPoint, rotation, Vector3.zero, Vector3.zero);

        if (hadController)
            controller.enabled = true;
    }

    private void TeleportObject(Transform root, Rigidbody body)
    {
        var swing = PadToPadRotation;

        Vector3 position;
        Quaternion rotation;

        if (keepRelativeObjectPlacement)
        {
            // Same spot over the destination pad as it had over this one, so a
            // handful of objects arriving together keeps its shape.
            var local = transform.InverseTransformPoint(root.position);
            position = destination.transform.TransformPoint(local);
            rotation = swing * root.rotation;
        }
        else
        {
            position = destination.ArrivalPoint;
            rotation = root.rotation;
        }

        var linear = Vector3.zero;
        var angular = Vector3.zero;

        if (body != null && !body.isKinematic && preserveObjectVelocity)
        {
            linear = swing * body.linearVelocity;
            angular = swing * body.angularVelocity;
        }

        Place(root, body, position, rotation, linear, angular);
    }

    /// <summary>
    /// Moves a transform (and its Rigidbody, if it has one) in a way the physics
    /// engine notices immediately, so nothing falls through the floor or snaps back.
    /// </summary>
    private static void Place(Transform root, Rigidbody body, Vector3 position, Quaternion rotation,
                              Vector3 linearVelocity, Vector3 angularVelocity)
    {
        if (body != null)
        {
            body.position = position;
            body.rotation = rotation;

            if (!body.isKinematic)
            {
                body.linearVelocity = linearVelocity;
                body.angularVelocity = angularVelocity;
            }
        }

        root.SetPositionAndRotation(position, rotation);

        Physics.SyncTransforms();
    }

    private void FinishTeleport(Transform target)
    {
        PlaySound();

        _ignoreUntil[target] = Time.time + cooldown;

        // The target is now inside the other pad's trigger: tell it not to send
        // it straight back.
        destination._restingHere.Add(target);
        destination._ignoreUntil[target] = Time.time + cooldown;

        PruneDestroyed();
        destination.PruneDestroyed();
    }

    /// <summary>Drops bookkeeping entries for objects that no longer exist.</summary>
    private void PruneDestroyed()
    {
        _restingHere.RemoveWhere(t => t == null);

        List<Transform> dead = null;

        foreach (var pair in _ignoreUntil)
        {
            if (pair.Key == null)
                (dead ??= new List<Transform>()).Add(pair.Key);
        }

        if (dead == null)
            return;

        foreach (var t in dead)
            _ignoreUntil.Remove(t);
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
/// Lives on the generated "TeleportTrigger" child and forwards its trigger
/// events to the TeleporterPad. Added automatically at runtime — you do not
/// need to attach this yourself.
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
