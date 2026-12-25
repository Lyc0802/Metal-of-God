using UnityEngine;
using UnityEngine.AI;

// The regular enemy AI calls TickMarch before choosing its own patrol or chase path.
public sealed class KingOrders : MonoBehaviour
{
    TestEnemy melee;
    EnemyShooter shooter;
    EnemySuspicion suspicion;
    Enemy enemy;
    NavMeshAgent agent;
    float normalSpeed, normalStop, boostedUntil, nextOrder;
    Vector3 stairs, entrance;
    bool marching, passedStairs, boosted;

    void Awake()
    {
        enemy = GetComponent<Enemy>();
        melee = GetComponent<TestEnemy>();
        shooter = GetComponent<EnemyShooter>();
        suspicion = GetComponent<EnemySuspicion>();
        agent = GetComponent<NavMeshAgent>();
    }

    public static Vector3 HallEntrance(Vector3 throne) => throne - Vector3.forward * 28f;
    public static bool InsideHall(Vector3 pos, Vector3 entrance)
    {
        // FinalStage's interior starts past the door at Z=22. The stairwell
        // cuts through the west side of this floor up to Z=32.
        if (pos.y < entrance.y - .6f || pos.y >= entrance.y + 18f ||
            Mathf.Abs(pos.x) > 39.15f || pos.z < 22.425f || pos.z > 79.15f) return false;
        return pos.x < -32f || pos.x > -24f || pos.z > 32f;
    }

    public void Command(bool march, Vector3 waypoint, Vector3 throne, float multiplier)
    {
        if (!agent || (!shooter && !melee) || enemy.IsDead) return;
        enabled = true;
        if (shooter) shooter.Orders = this;
        if (melee) melee.Orders = this;
        if (!boosted)
        {
            normalSpeed = shooter ? shooter.MoveSpeed : melee.ChaseSpeed;
            if (shooter) shooter.MoveSpeed = normalSpeed * multiplier;
            else melee.ChaseSpeed = normalSpeed * multiplier;
            boosted = true;
        }
        if (march)
        {
            if (!marching) normalStop = agent.stoppingDistance;
            marching = true;
            stairs = waypoint;
            passedStairs = transform.position.y >= stairs.y;
            entrance = HallEntrance(throne);
            nextOrder = 0;
        }
        if (suspicion && !suspicion.RecentlyBrassed) suspicion.Provoke();
        boostedUntil = Time.time + 8f;
        CombatFeedbackEvents.PublishEmotionalInfluence(enemy.TargetPoint, EnemyActionType.Zinc);
    }

    public bool TickMarch()
    {
        if (!marching || !agent.isOnNavMesh || (suspicion && suspicion.RecentlyBrassed))
            return false;

        Vector3 pos = transform.position;
        if (InsideHall(pos, entrance))
        {
            StopMarch();
            if (suspicion) suspicion.Provoke();
            boostedUntil = Time.time + 8f;
            return false;
        }
        // Switch targets before reaching the middle of the ramp to keep the column moving.
        if (!passedStairs && (pos.y >= stairs.y || (pos - stairs).sqrMagnitude < 9f))
        {
            passedStairs = true;
            nextOrder = 0;
        }
        agent.isStopped = false;
        agent.stoppingDistance = .4f;
        agent.speed = shooter ? shooter.MoveSpeed : melee.ChaseSpeed;
        if (Time.time >= nextOrder && !agent.pathPending)
        {
            nextOrder = Time.time + .5f;
            Vector3 goal = passedStairs ? entrance : stairs;
            if (NavMesh.SamplePosition(goal, out var hit, 3f, agent.areaMask))
                agent.SetDestination(hit.position);
            else agent.SetDestination(entrance);
        }
        return true;
    }

    void Update()
    {
        if (enemy.IsDead || (!marching && Time.time >= boostedUntil)) enabled = false;
    }

    void StopMarch()
    {
        if (!marching) return;
        marching = false;
        if (!agent) return;
        agent.stoppingDistance = normalStop;
        if (agent.isOnNavMesh) agent.ResetPath();
    }

    void OnDisable()
    {
        StopMarch();
        if (!boosted) return;
        if (shooter) shooter.MoveSpeed = normalSpeed;
        else if (melee) melee.ChaseSpeed = normalSpeed;
        if (agent) agent.speed = normalSpeed;
        boosted = false;
    }
}
