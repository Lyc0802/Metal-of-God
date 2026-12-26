using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using static MetalType;

[RequireComponent(typeof(Enemy), typeof(NavMeshAgent))]
public sealed partial class KingBoss : MonoBehaviour
{
    [Header("Throne hall")]
    public Transform arsenal, garrison;
    public Transform stairWalkway;
    [SerializeField] GameObject throneExit;
    [Header("Reinforcement Prefabs / 援軍預製物")]
    [Tooltip("Castle/Prefabs 下的 Guard、Thrower、Ambusher")]
    public Enemy[] reinforcementPrefabs;
    public GameObject healingBottle;
    public float weight = 150;
    [Header("Spacing and reinforcements")]
    [Min(5)] public float retreatRange = 9f;
    [Range(0f, 1f)] public float anchorEscapeChance = .75f;
    [Min(1)] public float guardSpeedMultiplier = 2.5f;
    [Min(1)] public float rallyCooldown = 9f;
    [Min(0)] public float teleportAfter = 10f;
    [Min(0)] public float checkHallAfter = 30f;
    public Vector2 reinforcementDelay = new Vector2(6f, 10f);
    float summonRemaining;
    float nextHallCheck;
    bool callingGuards;
    int lastGuardCount = -1;
    [Min(.1f)] public float burstSpeedMultiplier = 1.5f;
    public float drinkTime = 2, healCooldown = 18;
    public float phaseThreshold = .5f;

    [Header("Pewter chandeliers")]
    [SerializeField, Min(0)] float chandelierCooldown = 25;
    [SerializeField, Range(0,1)] float dragChance = .05f;
    [SerializeField] RoyalChandelier[] chandeliers;
    RoyalChandelier castingLamp;
    int drops;
    enum Move { None, Volley, Recall, Push, Pull, Rise, Grapple, Rally, Drop, Drag, Drink, Summon }
    static readonly MetalType[] Metals = { Steel, Iron, Zinc, Pewter };
    int drinkBlockedRounds;
    readonly Dictionary<Move,float> ready = new();
    Enemy self;
    Collider kingBody;
    PlayerHealth player;
    EnemyProceduralMotion motion;
    NavMeshAgent agent;
    RoyalMetal[] props;
    MetalDisplayer[] anchors;
    Light signal;
    Vector3 home;
    bool active, busy, phaseTwo, drank;
    bool countsAsAttack;
    float nextDecision, nextHeal, nextPath;
    Move lastMove;
    float Ratio => self.CurrentHealth / self.MaxHealth;
    Vector3 Chest => self.TargetPoint;
    Vector3 Target => player.transform.position;
    float Distance => Vector3.Distance(Chest, Target);
    bool Visible => CombatSight.Clear(Chest, Target, transform, player.transform);
    static Vector3 Flat(Vector3 v) => Vector3.ProjectOnPlane(v, Vector3.up);

    void Start()
    {
        self = GetComponent<Enemy>();
        kingBody = GetComponent<Collider>();
        if (!garrison)
        {
            var existing = GameObject.Find("Garrison");
            garrison = existing ? existing.transform : new GameObject("Garrison").transform;
        }
        PrepareReinforcements();
        home = transform.position;
        agent = GetComponent<NavMeshAgent>();
        agent.enabled = true;
        agent.updateRotation = false;
        motion = GetComponentInChildren<EnemyProceduralMotion>();
        props = arsenal.GetComponentsInChildren<RoyalMetal>();
        anchors = arsenal.GetComponentsInChildren<MetalDisplayer>();
        player = GameObject.FindGameObjectWithTag("Player").GetComponent<PlayerHealth>();
        self.MetalAbilities = new MetalReserve[Metals.Length];
        for (int i = 0; i < Metals.Length; i++)
        {
            // Keep metal activity visible to detection without depleting reserves.
            self.MetalAbilities[i] = new MetalReserve { Type = Metals[i], IsEnabled = false };
        }
        self.Died += Die;
        Equip();
    }

    void OnDestroy()
    {
        if (self) self.Died -= Die;
        if (ashSurface) Destroy(ashSurface);
        if (ashTexture) Destroy(ashTexture);
        if (ashMaterial) Destroy(ashMaterial);
    }

    void Die(Enemy dead)
    {
        RestorePose();
        active = false;
        BossMusic.Stop();
        // The finale owns the lifetime, including the last subtitle.
        dead.DestroyDelay = -1;
        foreach (var order in garrison.GetComponentsInChildren<KingOrders>()) order.enabled = false;
        StopAllCoroutines();
        if (castingLamp)
        {
            castingLamp.CancelWarning();
            castingLamp.StopMotion();
        }
        foreach (var p in props) if (p) p.Unprime();
        if (heldBottle) Destroy(heldBottle);
        signal.enabled = false;
        agent.enabled = false;
        kingBody.enabled = false;
        BossAudio.Play(BossAudio.Kind.Death, transform.position);
        StartCoroutine(Finale());
    }

    void ActivateMetal(MetalType type) => self.GetMetal(type).IsEnabled = true;

    void Update()
    {
        RestorePose();
        if (!player || self.IsDead || player.IsDead || Time.timeScale == 0) return;
        if (!active)
        {
            if (Ratio >= 1 && (Target.y < home.y - 1 || Target.z < 22 || Distance > 34)) return;
            active = true;
            BossMusic.Begin();
            summonRemaining = checkHallAfter;
            Debug.Log($"[KingBoss] 開戰，援軍 Prefab {reinforcementPrefabs.Length} 種，{checkHallAfter} 秒後檢查王座廳。", this);
            StartCoroutine(BringGuardsToStairs());
            gameObject.AddComponent<BossHealthBar>().BossName = "THE KING";
            BossAudio.Play(BossAudio.Kind.PhaseRoar, Chest);
            Rally(true);
            ready[Move.Rally] = Time.time + rallyCooldown;
            StartCoroutine(SummonFlash());
            nextDecision = Time.time + 1;
        }
        TickReinforcements();
        if (!phaseTwo && Ratio <= phaseThreshold)
        {
            phaseTwo = true;
            BossMusic.EnterPhase2();
            ready.Remove(Move.Drop);
            nextDecision = Mathf.Max(nextDecision, Time.time + .9f);
            BossAudio.Play(BossAudio.Kind.PhaseRoar, Chest);
        }
        if (busy)
        {
            // Retreat during a volley or burst, but stay still while drinking.
            if (countsAsAttack && agent.isOnNavMesh && Time.time >= nextPath)
            {
                nextPath = Time.time + .2f;
                if (Flat(Target - Chest).magnitude < retreatRange) KeepDistance();
                else agent.ResetPath();
            }
            return;
        }
        if (!agent.isOnNavMesh) return;
        if (Time.time >= nextDecision)
        {
            nextDecision = Time.time + .45f;
            if (Choose()) return;
        }
        if (Time.time >= nextPath)
        {
            nextPath = Time.time + .2f;
            KeepDistance();
        }
        Face(Target - Chest);
    }

    void KeepDistance()
    {
        agent.isStopped = false;
        if (Target.y < home.y - 1 || Target.z < 21)
        {
            agent.SetDestination(home);
            return;
        }

        Vector3 away = Flat(transform.position - Target);
        float distance = away.magnitude;
        if (distance < retreatRange)
        {
            // Sample several directions so a wall behind the king still allows a sidestep.
            Vector3 direction = distance > .01f ? away.normalized : -transform.forward;
            Vector3 best = transform.position;
            float separation = distance;
            for (int i = -3; i <= 3; i++)
            {
                Vector3 goal = transform.position + Quaternion.Euler(0, i * 30, 0) * direction * 9f;
                if (agent.Raycast(goal, out var hit)) goal = hit.position;
                float gap = Flat(goal - Target).magnitude;
                if (goal.z < 23 || goal.y < home.y - 1 || gap <= separation) continue;
                best = goal;
                separation = gap;
            }
            agent.SetDestination(best);
        }
        else if (distance > 19f)
        {
            Vector3 goal = Target + away.normalized * 14f;
            goal.y = home.y;
            if (NavMesh.SamplePosition(goal, out var hit, 3f, agent.areaMask) && hit.position.z >= 23)
                agent.SetDestination(hit.position);
            else agent.ResetPath();
        }
        else agent.ResetPath();
    }

    void Face(Vector3 direction)
    {
        direction = Flat(direction);
        if (direction.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(direction);
    }

    bool Ready(Move m) => !ready.TryGetValue(m, out float t) || Time.time >= t;
    bool Choose()
    {
        if (Target.y < home.y - 1 || Target.z < 21) return false;
        float d = Distance;
        float horizontal = Flat(Target - Chest).magnitude;
        // One roll covers both the Iron escape and its Steel fallback.
        if (horizontal < retreatRange && Ready(Move.Grapple) && Random.value < anchorEscapeChance)
        {
            if (PlanFlight(true, out var retreat))
            {
                StartAnchorFlight(Move.Grapple, retreat);
                return true;
            }
            if (PlanFlight(false, out var rise))
            {
                StartAnchorFlight(Move.Rise, rise);
                return true;
            }
        }
        if (horizontal >= 5f && TryDrink()) return true;
        bool sight = Visible;
        Move choice = Move.None;
        float best = 0;
        void Offer(Move m, float score)
        {
            if (!Ready(m)) return;
            score *= Random.Range(.75f,1.25f) * (lastMove == m ? .45f : 1);
            if (score > best) { choice = m; best = score; }
        }
        if (NearbyGuard()) Offer(Move.Rally, 5);
        int near = 0, far = 0, count = 0;
        foreach (var prop in props)
        {
            if (!Eligible(prop)) continue;
            float r = Vector3.Distance(Chest,prop.Position);
            if (r <= 10 && CombatSight.Clear(Chest,prop.Position,transform,prop.transform)) count++;
            if (!prop.sword) continue;
            if (r <= 12)
            {
                if (ClearShot(prop)) near++;
            }
            else far++;
        }
        if (near > 0 && sight) Offer(Move.Volley, 7);
        if (count > 0 && d < 10) Offer(Move.Push, Mathf.Min(9,count * 3));
        if (far > 0) Offer(Move.Recall, 5);
        if (count > 0 && d < 12) Offer(Move.Pull, Mathf.Min(6,count * 2));
        RoyalChandelier lamp = null;
        bool allDown = chandeliers != null && chandeliers.Length > 0;
        float closest = float.PositiveInfinity;
        if (chandeliers != null)
        {
            foreach (var item in chandeliers)
            {
                if (!item || !item.Landed) allDown = false;
                if (!item || !item.Hanging || item.IsAbove(kingBody)) continue;
                float gap = Flat(item.transform.position - Target).magnitude;
                if (gap >= closest) continue;
                closest = gap;
                lamp = item;
            }
        }
        if (lamp && (phaseTwo || drops < 2))
            Offer(Move.Drop, closest <= 3.5f ? 16 : closest <= 6 ? 7 : 3);
        // Roll once per actual offensive decision, never on idle frames.
        if (allDown && choice != Move.None && choice != Move.Rally && Random.value < dragChance)
        {
            foreach (var item in chandeliers)
            {
                Vector3 delta = Flat(item.transform.position - Chest);
                if (delta.magnitude < 5) continue;
                float gap = (Flat(Target - Chest) - Vector3.Project(Flat(Target - Chest), delta)).magnitude;
                if (gap >= closest) continue;
                closest = gap;
                lamp = item;
            }
            if (lamp) choice = Move.Drag;
        }
        if (choice == Move.None) return false;
        lastMove = choice;
        Face(Target - Chest);
        switch (choice)
        {
            case Move.Drop: case Move.Drag:
                castingLamp = lamp;
                if (choice == Move.Drop) ready[choice] = Time.time + chandelierCooldown;
                Begin(ChandelierAttack(lamp, choice == Move.Drag)); break;
            case Move.Volley: case Move.Recall:
                ready[choice] = Time.time + 5;
                Begin(Volley(choice == Move.Recall)); break;
            case Move.Push: case Move.Pull:
                ready[choice] = Time.time + 4;
                Begin(Burst(choice == Move.Pull)); break;
            case Move.Rally:
                ready[choice] = Time.time + rallyCooldown;
                Begin(Command(),false); break;
        }
        return true;
    }

    IEnumerator ChandelierAttack(RoyalChandelier lamp, bool drag)
    {
        ActivateMetal(Pewter);
        ActivateMetal(Iron);
        Cue(drag ? new Color(.7f,.1f,1) : new Color(1,.12f,.02f), BossAudio.Kind.SpinWindup);
        float windup = drag ? .85f : 1.1f;
        StartGesture(drag ? Move.Drag : Move.Drop, windup);
        for (float t = 0; t < windup; t += Time.deltaTime)
        {
            lamp.Warn(t / windup);
            yield return null;
        }
        float strength = self.GetMetal(Pewter).IsEnabled ? weight * 2 : weight;
        // The king can retreat into the drop zone during the warning.
        if (!self.GetMetal(Pewter).IsEnabled || strength <= lamp.Weight ||
            (!drag && lamp.IsAbove(kingBody)))
        {
            if (!drag) ready.Remove(Move.Drop);
            countsAsAttack = false;
            lamp.CancelWarning();
            castingLamp = null;
            yield break;
        }
        ReleaseGesture();
        lamp.Release(player, Chest, garrison);
        if (drag)
        {
            Vector3 direction = Flat(Chest - lamp.transform.position).normalized;
            for (float t = 0; t < 1.6f; t += Time.deltaTime)
            {
                if (Vector3.Dot(Flat(Chest - lamp.transform.position), direction) < 3.6f) break;
                yield return null;
            }
            lamp.StopMotion();
        }
        else
        {
            drops++;
            yield return new WaitForSeconds(1.25f);
        }
        castingLamp = null;
    }

    void Begin(IEnumerator action, bool attack = true)
    {
        busy = true;
        agent.isStopped = true;
        agent.ResetPath();
        countsAsAttack = attack;
        StartCoroutine(Perform(action));
    }

    IEnumerator Perform(IEnumerator action)
    {
        yield return action;
        EndGesture();
        if (countsAsAttack)
        {
            drank = false;
            if (drinkBlockedRounds > 0) drinkBlockedRounds--;
        }
        foreach (var m in self.MetalAbilities) m.IsEnabled = false;
        signal.enabled = false;
        nextDecision = Time.time + Random.Range(.45f,.95f);
        busy = false;
    }
}
