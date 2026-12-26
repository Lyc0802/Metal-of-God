using UnityEngine;

// Persistent arena prop. Only the current owner can steer a sword in flight.
[RequireComponent(typeof(Rigidbody), typeof(MetalDisplayer))]
public sealed class RoyalMetal : MonoBehaviour
{
    public bool sword;
    [SerializeField] Vector3 swordHitSize = new(.48f, .44f, 1.65f);
    public float Weight => metal.weight;
    public bool Available => !Held && Time.time >= protectedUntil && !hostile;
    public bool Held => player && player.IsLocked && player.Target.Metal == metal;
    public Vector3 Position => body.position;
    public bool Primed { get; private set; }

    Rigidbody body;
    MetalDisplayer metal;
    PlayerMetalManipulator player;
    Vector3 home, liftStart;
    Quaternion homeRotation;
    bool hostile, playerShot, returning;
    float protectedUntil, expires;
    Collider shape, kingShape;
    Vector3 previousCenter;
    readonly RaycastHit[] sweepHits = new RaycastHit[32];
    readonly Collider[] overlaps = new Collider[32];
    Light cue;
    Transform king;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        metal = GetComponent<MetalDisplayer>();
        shape = GetComponent<Collider>();
        home = Position;
        homeRotation = body.rotation;
        if (sword)
        {
            cue = gameObject.AddComponent<Light>();
            cue.type = LightType.Point;
            cue.range = 2.8f;
            cue.intensity = 3;
            cue.enabled = false;
        }
    }

    void Start()
    {
        player = GameObject.FindGameObjectWithTag("Player").GetComponent<PlayerMetalManipulator>();
        player.Fired += OnManipulated;
        player.Launched += OnLaunch;
    }

    void OnDestroy()
    {
        if (!player) return;
        player.Fired -= OnManipulated;
        player.Launched -= OnLaunch;
    }

    void OnManipulated(MetalSurface target, bool pull, float pulse)
    {
        if (target.Metal != metal || Weight >= player.Weight) return;
        Unprime();
        EndFlight();
        Dynamic();
        playerShot = true;
        previousCenter = body.worldCenterOfMass;
        protectedUntil = Time.time + 1.1f;
    }

    void OnLaunch(Rigidbody thrown)
    {
        if (thrown != body || hostile) return;
        playerShot = true;
        previousCenter = body.worldCenterOfMass;
        protectedUntil = Time.time + 1.2f;
    }

    void Dynamic()
    {
        body.isKinematic = false;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.useGravity = true;
    }

    void ClearSurface(Quaternion rotation)
    {
        if (!(shape is BoxCollider box)) return;
        Vector3 scale = box.transform.lossyScale;
        Vector3 half = Vector3.Scale(box.size, scale) * .5f;
        Vector3 offset = rotation * Vector3.Scale(box.center, scale);
        Vector3 pos = body.position;
        // Resolve the actual launch pose against both faces at a floor/wall corner.
        for (int pass = 0; pass < 3; pass++)
        {
            bool moved = false;
            foreach (var surface in Physics.OverlapBox(pos + offset, half, rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                if (surface == shape || surface.attachedRigidbody) continue;
                if (!Physics.ComputePenetration(shape, pos, rotation, surface,
                    surface.transform.position, surface.transform.rotation, out var normal, out var depth)) continue;
                pos += normal * (depth + .05f);
                moved = true;
            }
            if (!moved) break;
        }
        body.position = pos;
    }

    public void Prime(bool recall)
    {
        playerShot = false;
        body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        body.isKinematic = true;
        body.useGravity = false;
        liftStart = Position;
        Primed = true;
        cue.color = recall ? new Color(1,.38f,.06f) : new Color(.28f,.65f,1);
        cue.enabled = true;
    }

    public void Telegraph(Vector3 aim, float progress, bool recall)
    {
        if (!Primed) return;
        var offset = Vector3.up * ((recall ? .65f : 1.65f) * Mathf.SmoothStep(0,1,progress));
        if (recall) offset += Vector3.right * (.04f * Mathf.Sin(progress * 35));
        Vector3 delta = liftStart + offset - Position;
        if (delta.sqrMagnitude > .000001f &&
            !body.SweepTest(delta.normalized, out _, delta.magnitude, QueryTriggerInteraction.Ignore))
            body.position += delta;
        if ((aim - Position).sqrMagnitude > .01f)
            body.rotation = Quaternion.LookRotation(aim - Position);
    }

    public void Unprime()
    {
        if (!Primed) return;
        Primed = false;
        cue.enabled = false;
        Dynamic();
    }

    public void Fire(Transform owner, Vector3 velocity, bool recall = false)
    {
        if (sword)
        {
            var rotation = Quaternion.LookRotation(velocity);
            ClearSurface(rotation);
            body.rotation = rotation;
        }
        Unprime();
        Dynamic();
        king = owner;
        kingShape = owner.GetComponent<Collider>();
        Physics.IgnoreCollision(shape, kingShape, true);
        hostile = true;
        returning = recall;
        playerShot = false;
        expires = Time.time + 2.5f;
        body.useGravity = !sword;
        body.angularVelocity = Vector3.zero;
        body.WakeUp();
        body.linearVelocity = velocity;
        previousCenter = body.worldCenterOfMass;
    }

    void EndFlight()
    {
        if (kingShape) Physics.IgnoreCollision(shape, kingShape, false);
        kingShape = null;
        returning = hostile = playerShot = false;
        if (!body.isKinematic) body.useGravity = true;
    }

    void FixedUpdate()
    {
        if (Position.y < home.y - 6 || Mathf.Abs(Position.x) > 40 || Position.z < 21 || Position.z > 80)
        {
            if (Held) player.Release();
            Unprime();
            EndFlight();
            Dynamic();
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.position = home;
            body.rotation = homeRotation;
            return;
        }
        CheckSwordPath();
        if (hostile && (Time.time > expires || !king ||
            (returning && (Position - king.position - Vector3.up).sqrMagnitude < 3.24f)))
        {
            body.linearVelocity *= .05f;
            EndFlight();
        }
        if (Held && sword && !body.isKinematic && body.linearVelocity.sqrMagnitude > 36)
            body.MoveRotation(Quaternion.LookRotation(body.linearVelocity));
        if (!Held && playerShot && body.linearVelocity.sqrMagnitude < .1f) playerShot = false;
    }

    bool SwordTarget(Collider other, Vector3 origin)
    {
        if (other.attachedRigidbody == body || other == kingShape) return false;
        Component target = hostile ? (Component)other.GetComponentInParent<PlayerHealth>()
                                   : other.GetComponentInParent<Enemy>();
        // A wider damage box may graze the floor. Only check cover toward the victim.
        return target && !Physics.GetIgnoreLayerCollision(gameObject.layer, other.gameObject.layer)
            && !Physics.GetIgnoreCollision(shape, other)
            && CombatSight.Clear(origin, other.ClosestPoint(origin), transform, target.transform);
    }

    void HitSwordTarget(Collider other)
    {
        if (hostile) HitPlayer(other.GetComponentInParent<PlayerHealth>());
        else HitEnemy(other.GetComponentInParent<Enemy>());
    }

    // Sweep only the distance already travelled, so a last-moment parry still works.
    void CheckSwordPath()
    {
        if (!sword || (!hostile && !playerShot)) return;
        Vector3 center = body.worldCenterOfMass;
        Vector3 travel = center - previousCenter;
        if (playerShot && (Held || body.linearVelocity.sqrMagnitude < 16f))
        {
            previousCenter = center;
            return;
        }
        float distance = travel.magnitude;
        Vector3 half = Vector3.Scale(swordHitSize, shape.transform.lossyScale) * .5f;
        if (distance > .0001f)
        {
            int count = Physics.BoxCastNonAlloc(previousCenter, half, travel / distance,
                sweepHits, body.rotation, distance, ~0, QueryTriggerInteraction.Ignore);
            Collider first = null;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = sweepHits[i];
                if (hit.distance >= nearest || !SwordTarget(hit.collider, previousCenter)) continue;
                nearest = hit.distance;
                first = hit.collider;
            }
            previousCenter = center;
            if (first)
            {
                HitSwordTarget(first);
                return;
            }
        }

        // A blade may already overlap the player when released from its telegraph.
        int contacts = Physics.OverlapBoxNonAlloc(center, half, overlaps, body.rotation,
            ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < contacts; i++)
        {
            var other = overlaps[i];
            if (!SwordTarget(other, center)) continue;
            HitSwordTarget(other);
            return;
        }
    }

    void HitPlayer(PlayerHealth victim)
    {
        if (!hostile || !victim) return;
        body.linearVelocity *= .12f;
        EndFlight();
        victim.TakeDamage(sword ? 9 : 14);
        BossAudio.Play(BossAudio.Kind.ProjectileHit, Position);
    }

    void HitEnemy(Enemy enemy)
    {
        if (!playerShot || !enemy) return;
        body.linearVelocity *= .12f;
        EndFlight();
        enemy.TakeDamage(sword ? 32 : 45);
        BossAudio.Play(BossAudio.Kind.ProjectileHit, Position);
    }

    void OnCollisionEnter(Collision hit)
    {
        if (Primed || body.isKinematic) return;
        var victim = hit.collider.GetComponentInParent<PlayerHealth>();
        var enemy = hit.collider.GetComponentInParent<Enemy>();
        float speed = hit.relativeVelocity.magnitude;
        if (victim || enemy)
        {
            if (hostile && victim && (sword || speed >= 4))
            {
                HitPlayer(victim);
                return;
            }
            if (!playerShot || !enemy || speed < 4) return;
            HitEnemy(enemy);
            return;
        }
        if (hit.collider.attachedRigidbody || Held || hit.contactCount == 0) return;
        if (!hostile && !playerShot) return;
        CheckSwordPath();
        EndFlight();
    }
}
