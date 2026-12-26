using System.Collections;
using UnityEngine;

[RequireComponent(typeof(MetalDisplayer), typeof(Rigidbody), typeof(MeshCollider))]
[RequireComponent(typeof(AudioSource))]
public sealed class RoyalChandelier : MonoBehaviour
{
    [SerializeField] GameObject chains, flame;
    [SerializeField] Light firelight;
    [SerializeField] AudioClip releaseClip;
    AudioSource lampAudio;
    public bool Hanging => chains.activeSelf;
    public bool Landed { get; private set; }
    public float Weight => GetComponent<MetalDisplayer>().weight;

    Rigidbody body;
    Collider hull;
    PlayerHealth player;
    Collider playerBody;
    Transform guards;
    double landedAt = double.NegativeInfinity;
    bool armed, dragging;
    Vector3 pull;
    Color originalColor;
    float originalIntensity;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        lampAudio = GetComponent<AudioSource>();
        hull = GetComponent<Collider>();
        originalColor = firelight.color;
        originalIntensity = firelight.intensity;
    }

    public void Warn(float progress)
    {
        firelight.gameObject.SetActive(true);
        firelight.transform.localPosition = Vector3.down * (Hanging ? 8 : -1.2f);
        firelight.color = Hanging ? new Color(1,.08f,.01f) : new Color(.65f,.15f,1);
        firelight.intensity = 24 + 20 * Mathf.Sin(progress * 24);
    }

    public void CancelWarning()
    {
        firelight.color = originalColor;
        firelight.intensity = originalIntensity;
        firelight.transform.localPosition = Vector3.down * 4.4f;
        firelight.gameObject.SetActive(Hanging);
    }

    public bool IsAbove(Collider actor)
    {
        Bounds rim = hull.bounds;
        Bounds target = actor.bounds;
        Vector3 delta = target.center - rim.center;
        float radius = Mathf.Max(rim.extents.x, rim.extents.z)
            + Mathf.Max(target.extents.x, target.extents.z);
        return delta.y < 0 && delta.x * delta.x + delta.z * delta.z <= radius * radius;
    }

    public void Release(PlayerHealth victim, Vector3 destination, Transform garrison)
    {
        guards = garrison;
        dragging = Landed;
        chains.SetActive(false);
        CancelWarning();
        player = victim;
        playerBody = victim.GetComponent<Collider>();
        armed = true;
        pull = Vector3.ProjectOnPlane(destination - body.position, Vector3.up).normalized;
        body.constraints = RigidbodyConstraints.None;
        body.isKinematic = false;
        body.useGravity = true;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        body.linearVelocity = dragging ? pull * 12 : Vector3.down * 5;
        if (!dragging)
        {
            // Uneven chain release lets one rim strike first, even on a level floor.
            Vector3 axis = Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up) * Vector3.right;
            body.angularVelocity = axis * Random.Range(.35f, .65f);
        }
        PlaySound(releaseClip, .9f);
    }

    void PlaySound(AudioClip clip, float volume)
    {
        if (!clip) return;
        lampAudio.pitch = Random.Range(.965f, 1.035f);
        lampAudio.PlayOneShot(clip, volume * MasterVolume.Other);
    }

    void FixedUpdate()
    {
        if (dragging)
            body.linearVelocity = pull * 12 + Vector3.up * body.linearVelocity.y;
        if (!armed || !playerBody || !hull.bounds.Intersects(playerBody.bounds)) return;
        if (Physics.ComputePenetration(hull, body.position, body.rotation, playerBody,
            playerBody.transform.position, playerBody.transform.rotation, out _, out _))
            Damage();
    }

    void Damage()
    {
        if (!armed || !player) return;
        armed = false;
        var pewter = player.GetComponent<PlayerPewterAbility>();
        player.TakeDamage(pewter && pewter.IsActive ? 25 : 50);
    }

    void OnCollisionEnter(Collision hit)
    {
        if (Hanging || body.isKinematic) return;
        // Physics may report the floor before a guard in the same simulation step.
        if (Landed && !dragging && landedAt != Time.fixedTimeAsDouble) return;
        var victim = hit.collider.GetComponentInParent<PlayerHealth>();
        var enemy = hit.collider.GetComponentInParent<Enemy>();
        if (victim || enemy)
        {
            if (victim) Damage();
            // A character underneath must not support a 220 kg lamp or get trapped.
            StartCoroutine(PassCharacter(hit.collider));
            if (!dragging && enemy && !enemy.IsDead && guards && enemy.transform.IsChildOf(guards)
                && !enemy.TryGetComponent<KingBoss>(out _))
                enemy.Die();
            return;
        }
        if (Landed || hit.rigidbody) return;
        for (int i = 0; i < hit.contactCount; i++)
        {
            if (hit.GetContact(i).normal.y < .65f) continue;
            Landed = true;
            landedAt = Time.fixedTimeAsDouble;
            armed = false;
            flame.SetActive(false);
            PlaySound(lampAudio.clip, 1f);
            break;
        }
    }

    IEnumerator PassCharacter(Collider actor)
    {
        Physics.IgnoreCollision(hull, actor, true);
        do { yield return new WaitForFixedUpdate(); }
        while (actor && hull.bounds.Intersects(actor.bounds));
        if (actor) Physics.IgnoreCollision(hull, actor, false);
    }

    public void StopMotion()
    {
        if (!dragging) return;
        dragging = armed = false;
        // Stop driving the lamp. Friction and impacts dissipate its remaining momentum.
    }
}
