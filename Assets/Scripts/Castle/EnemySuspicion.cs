using UnityEngine;
using UnityEngine.AI;

public enum SuspicionState
{
    /// <summary>沒有警覺：照常巡邏 / 閒晃。</summary>
    Calm,
    /// <summary>懷疑值超過第一個標準：前往懷疑目標（聲響位置 / 最後看到玩家的位置）調查。</summary>
    Investigating,
    /// <summary>懷疑值超過第二個標準，而且目標是玩家：發動攻擊。</summary>
    Aggressive
}

/// <summary>
/// 敵人的「懷疑值」與「懷疑目標」。
/// - 聽到聲響：懷疑目標改成聲響位置，懷疑值依聲響大小 / 距離上升；超過 InvestigateThreshold 就前往調查，
///   到了之後沒發現東西，懷疑值隨時間下降，降到 InvestigateExit 以下就回去巡邏。
/// - 親眼看到玩家：目標改成玩家，懷疑值快速上升（越近越快）；超過 InvestigateThreshold 會過來調查，
///   超過 AttackThreshold 就攻擊。看不到玩家一段時間（LoseSightDelay）後懷疑值才開始下降；
///   追著玩家時（懷疑值還高於 RetargetBelow）不會被其他聲響轉移目標。
/// - 玩家的 Zinc 直接增加懷疑值、Brass 直接降低懷疑值（取代原本的「激怒 / 冷靜」計時效果）。
/// 實際的移動 / 戰鬥仍由 TestEnemy / EnemyShooter 執行，它們只看 IsAggressive 與 ChasePoint。
/// </summary>
[RequireComponent(typeof(Enemy))]
public class EnemySuspicion : MonoBehaviour
{
    [Header("Thresholds (0-100)")]
    [Tooltip("超過這個值就前往調查。")]
    [Range(1, 100)] public float InvestigateThreshold = 35;
    [Tooltip("調查中降到這個值以下，就放棄調查回去巡邏。")]
    [Range(0, 100)] public float InvestigateExit = 15;
    [Tooltip("超過這個值（而且目標是玩家）就發動攻擊。")]
    [Range(1, 100)] public float AttackThreshold = 80;
    [Tooltip("攻擊中降到這個值以下，就停止攻擊、改成前往最後看到玩家的位置調查。")]
    [Range(0, 100)] public float AttackExit = 55;
    [Tooltip("目標是玩家時，懷疑值要先降到這個值以下，才會被其他聲響轉移目標。")]
    [Range(0, 100)] public float RetargetBelow = 30;

    [Header("Hearing")]
    [Tooltip("一個很近、很響的聲響能增加的懷疑值上限。")]
    [Min(0)] public float NoiseGain = 70;
    [Tooltip("聲響剛好在聽覺範圍邊緣時，只能增加 NoiseGain 的這個比例。")]
    [Range(0, 1)] public float NoiseFarFactor = .35f;
    [Tooltip("單靠聲響最多能把懷疑值推到多高。預設 100 = 不限制；設在調查門檻以下，就是「聽到了但還沒到會去查」的敵人（要再有 Zinc 之類的刺激才會動）。")]
    [Range(0, 100)] public float NoiseLevelCap = 100;
    [Tooltip("兩個聲響距離小於這個值，視為同一個地方（同一個懷疑目標）。")]
    [Min(0)] public float SameSpotRadius = 6;
    [Tooltip("調查完一個地方沒發現東西後，這段時間內不再被那附近的聲響吸引（避免一群人反覆擠在同一處）。")]
    [Min(0)] public float DoneIgnoreSeconds = 8;

    [Header("Sight")]
    [Tooltip("看到玩家時，剛好在偵測距離邊緣的懷疑值上升速度（每秒）。")]
    [Min(0)] public float SightRateFar = 14;
    [Tooltip("看到玩家時，貼臉距離的懷疑值上升速度（每秒）。")]
    [Min(0)] public float SightRateNear = 90;
    [Tooltip("被金屬感應（Bronze）偵測到、但沒有視線時的上升速度（每秒）。")]
    [Min(0)] public float AbilityDetectRate = 40;
    [Tooltip("最後一次看到玩家之後，過了這麼久懷疑值才開始下降（秒）。")]
    [Min(0)] public float LoseSightDelay = 2.5f;

    [Header("Decay (per second)")]
    [Tooltip("目標是玩家、已經看不到之後的下降速度。")]
    [Min(0)] public float LostPlayerDecay = 10;
    [Tooltip("到達聲響位置、沒發現東西之後的下降速度。")]
    [Min(0)] public float InvestigateDecay = 7;
    [Tooltip("還沒超過調查標準的小懷疑，自然消退的速度。")]
    [Min(0)] public float IdleDecay = 4;
    [Tooltip("到達調查地點後，先停留多久才開始降低懷疑值（秒）。")]
    [Min(0)] public float ArrivalPause = 1.5f;

    [Header("Investigate")]
    [Tooltip("調查時的移動速度 = 追擊速度 × 這個倍率。")]
    [Range(.2f, 1.5f)] public float InvestigateSpeedFactor = .65f;
    [Tooltip("調查最多持續多久（秒），避免路被擋住時卡住。")]
    [Min(1)] public float InvestigateTimeout = 14;

    [Header("Zinc / Brass (player abilities)")]
    [Min(0)] public float ZincGain = 45;
    [Min(0)] public float BrassReduction = 45;
    [Tooltip("被 Brass 安撫之後這段時間內，看到玩家時懷疑值上升得比較慢（秒），讓玩家有時間躲起來。")]
    [Min(0)] public float BrassSightDampSeconds = 3;
    [Range(0, 1)] public float BrassSightDamp = .25f;

    [Header("Alert")]
    [Tooltip("發現玩家（正在攻擊）時，向附近同伴大喊的半徑。")]
    [Min(0)] public float ShoutRadius = 20;
    [Tooltip("同伴大喊時，聽到的敵人增加的懷疑值（目標是喊叫者的位置）。")]
    [Min(0)] public float AlertGain = 60;

    public float Level { get; private set; }
    public float Level01 => Mathf.Clamp01(Level / 100f);
    public SuspicionState State { get; private set; }
    public bool HasTarget { get; private set; }
    public bool TargetIsPlayer { get; private set; }
    public Vector3 TargetPosition { get; private set; }
    public bool IsAggressive => State == SuspicionState.Aggressive;
    public bool IsInvestigating => State == SuspicionState.Investigating;
    /// <summary>此刻親眼看到玩家（或被金屬感應偵測到）。</summary>
    public bool SeesPlayer { get; private set; }
    /// <summary>追擊時要走向的位置：看得到玩家就是玩家，看不到就是最後看到玩家的位置。</summary>
    public Vector3 ChasePoint => HasTarget ? TargetPosition : transform.position;
    /// <summary>剛被 Zinc / Brass 影響（給 UI 顯示用）。</summary>
    public bool RecentlyZinced => Time.time - lastZinc < 1.5f;
    public bool RecentlyBrassed => Time.time - lastBrass < 1.5f;

    private Enemy enemy;
    private TestEnemy melee;
    private EnemyShooter shooter;
    private EnemyAmbush ambush;
    private NavMeshAgent agent;
    private PlayerHealth player;
    private float lastSeen = -999, lastZinc = -999, lastBrass = -999, sightDampUntil;
    private float lastHealth, nextShout;
    private bool destinationSet, arrived;
    private float arrivedAt, investigateUntil, nextRepath;
    private Vector3 destination;
    private Vector3 ignoreCenter;
    private float ignoreUntil;

    private void Awake()
    {
        enemy = GetComponent<Enemy>();
        melee = GetComponent<TestEnemy>();
        shooter = GetComponent<EnemyShooter>();
        ambush = GetComponent<EnemyAmbush>();
        agent = GetComponent<NavMeshAgent>();
    }

    private void Start()
    {
        lastHealth = enemy.CurrentHealth;
    }

    private bool Dormant => ambush && !ambush.IsAwake;
    private bool CanReact => isActiveAndEnabled && enemy && !enemy.IsDead && !Dormant;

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

    private Vector3 PlayerGround => player.transform.position;

    // ── 外部介面 ─────────────────────────────────────────────

    /// <summary>聽到聲響（EnemySenses 傳進來，audibleRange 已含聽覺倍率）。</summary>
    public void Hear(Vector3 position, float audibleRange, float loudness)
    {
        if (!CanReact || audibleRange <= 0)
        {
            return;
        }

        float distance = Vector3.Distance(transform.position, position);
        if (distance > audibleRange)
        {
            return;
        }

        if (Time.time < ignoreUntil && (position - ignoreCenter).sqrMagnitude < SameSpotRadius * SameSpotRadius)
        {
            return;
        }

        float closeness = 1f - distance / audibleRange;
        float gain = NoiseGain * Mathf.Clamp(loudness, .3f, 1.5f) * Mathf.Lerp(NoiseFarFactor, 1f, closeness);
        Stimulate(position, gain);
    }

    /// <summary>同伴大喊：把喊叫者的位置當成懷疑目標。</summary>
    public void HearShout(Vector3 position)
    {
        if (CanReact)
        {
            Stimulate(position, AlertGain);
        }
    }

    /// <summary>被打到 / 被伏擊喚醒：立刻知道玩家在哪，進入攻擊。</summary>
    public void Provoke()
    {
        if (!FindPlayer() || enemy.IsDead)
        {
            return;
        }

        SetTarget(PlayerGround, true);
        Level = 100;
        lastSeen = Time.time;
    }

    /// <summary>玩家的 Zinc：增加懷疑值。沒有懷疑目標時，目標會是玩家目前的位置。</summary>
    public bool Zinc()
    {
        if (!CanReact || !FindPlayer())
        {
            return false;
        }

        if (!HasTarget)
        {
            SetTarget(PlayerGround, true);
            lastSeen = Time.time;
        }

        Level = Mathf.Min(100, Level + ZincGain);
        lastZinc = Time.time;
        return true;
    }

    /// <summary>玩家的 Brass：降低懷疑值，並讓敵人短時間內比較難再起疑。</summary>
    public bool Brass()
    {
        if (!CanReact || (!HasTarget && Level <= 0))
        {
            return false;
        }

        Level = Mathf.Max(0, Level - BrassReduction);
        lastBrass = Time.time;
        sightDampUntil = Time.time + BrassSightDampSeconds;
        return true;
    }

    /// <summary>目標是玩家時：看到玩家 → 目標一律改成玩家。一般聲響 / 警報：依規則決定要不要轉移目標。</summary>
    private void Stimulate(Vector3 position, float gain)
    {
        if (!HasTarget)
        {
            SetTarget(position, false);
            Level = NoiseRaise(gain);
            return;
        }

        // 正在追玩家（懷疑值還高）時，不理會其他聲響。
        if (TargetIsPlayer && Level >= RetargetBelow)
        {
            return;
        }

        bool sameSpot = !TargetIsPlayer && (position - TargetPosition).sqrMagnitude <= SameSpotRadius * SameSpotRadius;
        if (sameSpot)
        {
            TargetPosition = position;
            Level = NoiseRaise(gain);
            return;
        }

        // 另一個地方的聲響：目前的懷疑還低就直接轉移；已經很在意某處時，只有更大的刺激才會轉移。
        if (Level < RetargetBelow || gain > Level)
        {
            SetTarget(position, false);
            Level = NoiseRaise(gain);
        }
    }

    /// <summary>聲響造成的懷疑值：加上 gain，但單靠聲響最多推到 NoiseLevelCap（已經比它高的不會被拉低）。</summary>
    private float NoiseRaise(float gain)
    {
        float raised = Mathf.Min(100, Level + gain);
        return Mathf.Min(raised, Mathf.Max(Level, NoiseLevelCap));
    }

    private void SetTarget(Vector3 position, bool isPlayer)
    {
        if (!HasTarget || TargetIsPlayer != isPlayer || (position - TargetPosition).sqrMagnitude > 1f)
        {
            destinationSet = false;
        }

        HasTarget = true;
        TargetIsPlayer = isPlayer;
        TargetPosition = position;
    }

    private void ClearTarget()
    {
        HasTarget = false;
        TargetIsPlayer = false;
        destinationSet = false;
        Level = 0;
    }

    // ── 每幀更新 ─────────────────────────────────────────────

    private void Update()
    {
        if (!enemy || enemy.IsDead)
        {
            SetMoveFlags(false);
            enabled = false;
            return;
        }

        if (Dormant)
        {
            return;
        }

        float dt = Time.deltaTime;
        if (enemy.CurrentHealth < lastHealth - .01f)
        {
            Provoke();
        }

        lastHealth = enemy.CurrentHealth;

        bool hasPlayer = FindPlayer();
        UpdateSight(hasPlayer, dt);
        UpdateDecay(dt);
        UpdateState(hasPlayer);
        UpdateInvestigation();
        UpdateShout();
    }

    private void UpdateSight(bool hasPlayer, float dt)
    {
        SeesPlayer = false;
        if (!hasPlayer)
        {
            return;
        }

        var collider = player.GetComponent<Collider>();
        Vector3 playerPoint = collider ? collider.bounds.center : player.transform.position;
        float range = melee && melee.isActiveAndEnabled ? melee.DetectionRange : shooter ? shooter.DetectionRange : 14f;
        float distance = Vector3.Distance(enemy.TargetPoint, playerPoint);
        bool vision = distance <= range && CombatSight.Clear(enemy.TargetPoint, playerPoint, transform, player.transform);
        bool ability = !vision && enemy.HasAbilityDetection(player.transform);
        if (!vision && !ability)
        {
            return;
        }

        SeesPlayer = true;
        lastSeen = Time.time;
        SetTarget(PlayerGround, true);
        float rate;
        if (vision)
        {
            float closeness = Mathf.Clamp01(1f - distance / Mathf.Max(1f, range));
            rate = Mathf.Lerp(SightRateFar, SightRateNear, closeness);
        }
        else
        {
            rate = AbilityDetectRate;
        }

        if (Time.time < sightDampUntil)
        {
            rate *= BrassSightDamp;
        }

        Level = Mathf.Min(100, Level + rate * dt);
    }

    private void UpdateDecay(float dt)
    {
        if (SeesPlayer)
        {
            return;
        }

        float decay = 0;
        if (TargetIsPlayer)
        {
            // 看不到玩家一段時間之後才開始下降；到了最後看到的位置也一樣沒發現就更快放下。
            if (Time.time - lastSeen >= LoseSightDelay)
            {
                decay = (State == SuspicionState.Investigating && arrived) ? Mathf.Max(LostPlayerDecay, InvestigateDecay) : LostPlayerDecay;
            }
        }
        else if (State == SuspicionState.Investigating)
        {
            // 到了聲響位置、停留一下沒發現東西：隨時間降低。（路被擋住太久也一樣放棄。）
            if ((arrived && Time.time >= arrivedAt + ArrivalPause) || Time.time >= investigateUntil)
            {
                decay = InvestigateDecay;
            }
        }
        else
        {
            decay = IdleDecay;
        }

        if (decay > 0 && Level > 0)
        {
            Level = Mathf.Max(0, Level - decay * dt);
        }
    }

    private void UpdateState(bool hasPlayer)
    {
        var previous = State;
        bool aggressive = TargetIsPlayer && hasPlayer
            && (previous == SuspicionState.Aggressive ? Level >= AttackExit : Level >= AttackThreshold);
        bool investigate = HasTarget
            && (previous == SuspicionState.Calm ? Level >= InvestigateThreshold : Level >= InvestigateExit);
        if (aggressive)
        {
            State = SuspicionState.Aggressive;
        }
        else if (investigate)
        {
            State = SuspicionState.Investigating;
        }
        else
        {
            State = SuspicionState.Calm;
            // 正親眼看著玩家時不能清掉目標：ClearTarget 會把懷疑值歸零，
            // 懷疑值每幀只增加一點點（低於 InvestigateExit），每幀都被清零就永遠累積不到調查門檻，
            // 結果敵人站在玩家面前也不會發現（只有聲響、Zinc、同伴喊叫這種一次加很多的來源才有用）。
            if (HasTarget && !SeesPlayer && Level < InvestigateExit)
            {
                ClearTarget();
            }
        }

        if (State == previous)
        {
            return;
        }

        if (State == SuspicionState.Investigating)
        {
            arrived = false;
            arrivedAt = -1;
            destinationSet = false;
            investigateUntil = Time.time + InvestigateTimeout;
        }
        else if (previous == SuspicionState.Investigating && State == SuspicionState.Calm)
        {
            // 調查完沒發現東西：一陣子內不再被同一個地方的聲響吸引。
            ignoreCenter = destinationSet ? destination : transform.position;
            ignoreUntil = Time.time + DoneIgnoreSeconds;
            ResetPath();
        }

        SetMoveFlags(State == SuspicionState.Investigating);
    }

    private void SetMoveFlags(bool investigating)
    {
        if (melee)
        {
            melee.Investigating = investigating;
        }

        if (shooter)
        {
            shooter.Investigating = investigating;
        }
    }

    private void ResetPath()
    {
        if (agent && agent.enabled && agent.isOnNavMesh)
        {
            agent.ResetPath();
        }
    }

    private void UpdateInvestigation()
    {
        if (State != SuspicionState.Investigating || !agent || !agent.enabled || !agent.isOnNavMesh)
        {
            return;
        }

        if (!destinationSet)
        {
            if (!NavMesh.SamplePosition(TargetPosition, out var hit, 4f, agent.areaMask))
            {
                // 去不了的地方：視為已經到了（站在原地看一看）。
                destination = transform.position;
                destinationSet = true;
                arrived = true;
                arrivedAt = Time.time;
                return;
            }

            destination = hit.position;
            destinationSet = true;
            arrived = false;
            arrivedAt = -1;
            nextRepath = 0;
        }

        Vector3 flat = destination - transform.position;
        flat.y = 0;
        if (!arrived && flat.magnitude <= 1.1f)
        {
            arrived = true;
            arrivedAt = Time.time;
            agent.ResetPath();
            return;
        }

        if (arrived)
        {
            return;
        }

        agent.isStopped = false;
        agent.speed = (melee ? melee.ChaseSpeed : shooter ? shooter.MoveSpeed : 3f) * InvestigateSpeedFactor;
        agent.stoppingDistance = .3f;
        if (!agent.pathPending && !agent.hasPath && Time.time >= nextRepath)
        {
            nextRepath = Time.time + .5f;
            agent.SetDestination(destination);
        }
    }

    private void UpdateShout()
    {
        if (State != SuspicionState.Aggressive || !SeesPlayer || Time.time < nextShout)
        {
            return;
        }

        nextShout = Time.time + 2f;
        AlertNetwork.Raise(transform.position, ShoutRadius);
    }
}
