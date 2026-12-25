using System.Collections;
using UnityEngine;

[RequireComponent(typeof(MetalDisplayer), typeof(Rigidbody), typeof(MeshCollider))]
public sealed class RoyalChandelier : MonoBehaviour
{
    [SerializeField] GameObject chains, flame;
    [SerializeField] Light firelight;
    public bool Hanging => chains.activeSelf;
    public bool Landed { get; private set; }
    public float Weight => GetComponent<MetalDisplayer>().weight;

    Rigidbody body;
    Collider hull;
    PlayerHealth player;
    Collider playerBody;
    bool armed, dragging, settling;
    Vector3 pull;
    Color originalColor;
    float originalIntensity;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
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

    public void Release(PlayerHealth victim, Vector3 destination)
    {
        dragging = Landed;
        settling = false;
        chains.SetActive(false);
        CancelWarning();
        player = victim;
        playerBody = victim.GetComponent<Collider>();
        armed = true;
        pull = Vector3.ProjectOnPlane(destination - body.position, Vector3.up).normalized;
        body.constraints = RigidbodyConstraints.FreezeRotation;
        if (!dragging) body.constraints |= RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ;
        body.isKinematic = false;
        body.useGravity = true;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        body.linearVelocity = dragging ? pull * 12 : Vector3.down * 5;
        BossAudio.Play(BossAudio.Kind.AxeThrow, body.position);
    }

    void FixedUpdate()
    {
        if (dragging)
            body.linearVelocity = pull * 12 + Vector3.up * body.linearVelocity.y;
        if (settling && body.linearVelocity.y <= .01f &&
            body.SweepTest(Vector3.down, out var floor, .08f, QueryTriggerInteraction.Ignore)
            && !floor.rigidbody && floor.normal.y > .65f)
            Pin();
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
        if (hit.collider.GetComponentInParent<PlayerHealth>() ||
            hit.collider.GetComponentInParent<Enemy>())
        {
            if (hit.collider.GetComponentInParent<PlayerHealth>()) Damage();
            // A character underneath must not support a 220 kg lamp or get trapped.
            StartCoroutine(PassCharacter(hit.collider));
            return;
        }
        if (dragging || hit.rigidbody) return;
        for (int i = 0; i < hit.contactCount; i++)
        {
            if (hit.GetContact(i).normal.y < .65f) continue;
            Landed = true;
            armed = false;
            flame.SetActive(false);
            Pin();
            BossAudio.Play(BossAudio.Kind.AxeStick, body.position);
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
        body.linearVelocity = Vector3.up * body.linearVelocity.y;
        // A drag can end mid-air at the edge of the dais. Let gravity finish it.
        settling = true;
    }

    void Pin()
    {
        settling = false;
        body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        body.isKinematic = true;
        body.useGravity = false;
    }
}
