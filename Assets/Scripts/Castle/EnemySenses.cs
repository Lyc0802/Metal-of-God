using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 敵人的感知（只負責「接收」刺激，懷疑值的累積與反應都在 EnemySuspicion）：
/// - 聽覺：金屬撞擊、吊燈砸落等聲響交給 EnemySuspicion（依距離 / 響度增加懷疑值）；埋伏者只有聲響很近才會被吵醒。
/// - 警報：同伴發現玩家大喊時，附近的敵人把喊叫位置當成懷疑目標。
/// - 光線：玩家站在黑暗中時，敵人的視覺偵測範圍縮小；站在火光下則完整。
/// - 自己走路撞到道具也會發出聲響（其他敵人聽得到，自己聽不到）。
/// </summary>
[RequireComponent(typeof(Enemy), typeof(EnemySuspicion))]
public class EnemySenses : MonoBehaviour
{
    [Header("Hearing")]
    [Tooltip("訓練有素的哨兵：不會被聲響引開（金幣、撞擊聲都沒用），只能用 Zinc 提高他的懷疑值，或用 Brass 降低。")]
    public bool Stoic;
    [Tooltip("聽覺範圍倍率（對金屬撞擊聲等的警覺性）。")]
    [Min(0)] public float HearingScale = 1.7f;
    [Tooltip("埋伏者只有聲響在這個距離內才會被吵醒。")]
    [Min(0)] public float AmbushHearRadius = 9;

    [Header("Alert")]
    [Tooltip("自己被打到時，戰鬥聲響傳播的半徑（讓同伴過去查看，不是警報）。")]
    [Min(0)] public float FightNoiseRadius = 12;

    [Header("Light")]
    [Tooltip("玩家完全在黑暗中時，視覺偵測範圍縮小到這個比例。")]
    [Range(.1f, 1)] public float DarkVisionScale = .4f;

    private Enemy enemy;
    private TestEnemy melee;
    private EnemyShooter shooter;
    private EnemyAmbush ambush;
    private EnemySuspicion suspicion;
    private NavMeshAgent agent;
    private PlayerHealth player;
    private float baseMeleeRange, baseShooterRange, baseTriggerRange;
    private float lastHealth;

    private void Awake()
    {
        enemy = GetComponent<Enemy>();
        melee = GetComponent<TestEnemy>();
        shooter = GetComponent<EnemyShooter>();
        ambush = GetComponent<EnemyAmbush>();
        suspicion = GetComponent<EnemySuspicion>();
        agent = GetComponent<NavMeshAgent>();
    }

    private void Start()
    {
        if (melee)
        {
            baseMeleeRange = melee.DetectionRange;
        }

        if (shooter)
        {
            baseShooterRange = shooter.DetectionRange;
        }

        if (ambush)
        {
            baseTriggerRange = ambush.TriggerRange;
        }

        lastHealth = enemy.CurrentHealth;
    }

    private void OnEnable()
    {
        NoiseSystem.Heard += OnNoise;
        AlertNetwork.Raised += OnAlert;
    }

    private void OnDisable()
    {
        NoiseSystem.Heard -= OnNoise;
        AlertNetwork.Raised -= OnAlert;
    }

    private bool FindPlayer()
    {
        if (!player)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p)
            {
                player = p.GetComponent<PlayerHealth>();
            }
        }

        return player && !player.IsDead;
    }

    private void Update()
    {
        if (enemy.IsDead)
        {
            enabled = false;
            return;
        }

        // 被打到：戰鬥聲響會讓附近閒晃的同伴過去查看（只是聲響，不是警報；沉睡的埋伏者只有離得很近才會醒）。
        if (enemy.CurrentHealth < lastHealth - .01f)
        {
            NoiseSystem.Emit(transform.position, FightNoiseRadius, .8f);
        }

        lastHealth = enemy.CurrentHealth;
        DetectBumps();
        if (!FindPlayer())
        {
            return;
        }

        UpdateVision();
    }

    // --- 自己走路撞到道具（鐵桶、火盆、武器…）：會發出撞擊聲，其他敵人聽到會過來查看（自己不理會自己撞出的聲響）。
    private readonly Collider[] bumpBuffer = new Collider[8];
    private float nextBump;
    private bool selfNoise;

    private void DetectBumps()
    {
        if (Time.time < nextBump || !agent || !agent.enabled || !agent.isOnNavMesh || agent.velocity.sqrMagnitude < .09f)
        {
            return;
        }

        Vector3 heading = agent.velocity.normalized;
        Vector3 probe = transform.position + Vector3.up * .8f + heading * (agent.radius * .6f);
        int count = Physics.OverlapSphereNonAlloc(probe, agent.radius + .1f, bumpBuffer, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var prop = bumpBuffer[i].GetComponentInParent<LooseMetalProp>();
            // 鐵桶 / 火盆這種有導航障礙物的重物，敵人尋路本來就會繞開，擦到邊不算撞擊。
            if (!prop || prop.GetComponent<UnityEngine.AI.NavMeshObstacle>())
            {
                continue;
            }

            nextBump = Time.time + 2f;
            selfNoise = true;
            prop.Bump(Mathf.Max(2.5f, agent.velocity.magnitude + 1f));
            selfNoise = false;
            return;
        }
    }

    // --- 光線：黑暗中視覺範圍縮小（已經在追擊的敵人不受影響，免得一進暗處就瞬間丟失目標）。
    private void UpdateVision()
    {
        var collider = player.GetComponent<Collider>();
        Vector3 point = collider ? collider.bounds.center : player.transform.position;
        float scale = Mathf.Lerp(DarkVisionScale, 1f, StealthLighting.Exposure(point));
        bool aggressive = suspicion && suspicion.IsAggressive;
        if (melee && baseMeleeRange > 0)
        {
            bool engaged = aggressive || (melee.isActiveAndEnabled && melee.State != EnemyState.Wander);
            melee.DetectionRange = baseMeleeRange * (engaged ? 1f : scale);
        }

        if (shooter && baseShooterRange > 0)
        {
            shooter.DetectionRange = baseShooterRange * (aggressive || shooter.SeesPlayer ? 1f : scale);
        }

        if (ambush && baseTriggerRange > 0 && !ambush.IsAwake)
        {
            ambush.TriggerRange = baseTriggerRange * scale;
        }
    }

    private void OnNoise(Vector3 position, float radius, float loudness)
    {
        if (!isActiveAndEnabled || enemy.IsDead || selfNoise)
        {
            return;
        }

        if (ambush && !ambush.IsAwake)
        {
            // 埋伏者：只有聲響非常近才會被吵醒，遠處的聲響不影響它。
            if (Vector3.Distance(transform.position, position) <= AmbushHearRadius)
            {
                ambush.Wake();
            }

            return;
        }

        if (Stoic || !suspicion)
        {
            return;
        }

        suspicion.Hear(position, radius * HearingScale, loudness);
    }

    private void OnAlert(Vector3 position, float radius)
    {
        if (!isActiveAndEnabled || enemy.IsDead || Vector3.Distance(transform.position, position) > radius)
        {
            return;
        }

        if (ambush && !ambush.IsAwake)
        {
            ambush.Wake();
            return;
        }

        if (suspicion)
        {
            suspicion.HearShout(position);
        }
    }
}
