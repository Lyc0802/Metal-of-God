using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using static MetalType;

public sealed partial class KingBoss
{
    bool Eligible(RoyalMetal p) => p && p.Available && p.Weight < weight;
    Vector3 VolleyTarget => player.TryGetComponent<Collider>(out var collider) ? collider.bounds.center : Target;
    bool ClearShot(RoyalMetal p) => CombatSight.Clear(p.Position+Vector3.up*.5f,VolleyTarget,p.transform,player.transform);

    float RecallScore(RoyalMetal p)
    {
        Vector3 toKing = Chest - p.Position;
        float along = Mathf.Clamp01(Vector3.Dot(Target - p.Position,toKing) / Mathf.Max(.01f,toKing.sqrMagnitude));
        float miss = Vector3.Distance(Target,p.Position + toKing * along);
        return toKing.magnitude + 12f / (1 + miss);
    }

    IEnumerator Volley(bool recall)
    {
        var pool = new List<RoyalMetal>();
        foreach (var p in props)
        {
            if (!Eligible(p) || !p.sword) continue;
            if ((Vector3.Distance(p.Position,Chest) > 12) == recall && (recall || ClearShot(p))) pool.Add(p);
        }
        if (recall) pool.Sort((a,b) => RecallScore(b).CompareTo(RecallScore(a)));
        else pool.Sort((a,b) => Vector3.Distance(a.Position,Target).CompareTo(Vector3.Distance(b.Position,Target)));
        int n = Mathf.Min(pool.Count,Random.Range(3,6));
        if (n == 0) { countsAsAttack=false; yield break; }
        ActivateMetal(recall ? Iron : Steel);
        Cue(recall ? Color.magenta : Color.cyan,
            recall ? BossAudio.Kind.Reclaim : BossAudio.Kind.SpinWindup);
        motion.PlayAttack(1.3f,.62f);
        var offsets = new Vector3[n];
        for (int i=0;i<n;i++)
        {
            pool[i].Prime(recall);
            Vector2 spread = Random.insideUnitCircle * (i==0 ? .42f : 2.5f);
            offsets[i] = transform.right*spread.x + Vector3.up*spread.y;
        }
        for (float time=0;time<.8f;time+=Time.deltaTime)
        {
            Vector3 focus = recall ? Chest : VolleyTarget;
            for (int i=0;i<n;i++)
                pool[i].Telegraph(recall ? focus : focus+offsets[i],time/.8f,recall);
            yield return null;
        }
        Vector3 aim = VolleyTarget;
        for (int i=0;i<n;i++)
        {
            var p=pool[i];
            if (!p.Primed || !Eligible(p)) continue;
            Vector3 direction=(recall ? Chest : aim+offsets[i])-p.Position;
            if (direction.sqrMagnitude < .1f) { p.Unprime(); continue; }
            p.Fire(transform,direction.normalized*(recall ? 23 : 29),recall);
            BossAudio.Play(BossAudio.Kind.AxeThrow,p.Position,.66f);
            yield return new WaitForSeconds(.2f);
        }
    }

    IEnumerator Burst(bool pull)
    {
        Cue(pull ? new Color(.25f,.12f,1) : new Color(.02f,.43f,1),BossAudio.Kind.SpinWindup);
        motion.PlayAttack(1,.6f);
        yield return new WaitForSeconds(.6f);
        bool fired=false;
        foreach (var p in props)
        {
            if (!Eligible(p)) continue;
            Vector3 delta = p.Position-Chest;
            if (delta.sqrMagnitude > 100 || delta.sqrMagnitude < .01f ||
                !CombatSight.Clear(Chest,p.Position,transform,p.transform)) continue;
            if (!fired) ActivateMetal(pull ? Iron : Steel);
            fired=true;
            Vector3 dir=pull ? -delta.normalized : (Flat(delta).normalized + Vector3.up*.13f).normalized;
            float speed = (p.sword ? 24f : 16f) * burstSpeedMultiplier;
            p.Fire(transform, dir * speed, pull);
        }
        BossAudio.Play(BossAudio.Kind.ShoutBlast,Chest);
        countsAsAttack=fired;
        yield return new WaitForSeconds(.45f);
    }

    bool NearbyGuard()
    {
        foreach (var e in Enemy.ActiveEnemies)
            if (e && !e.IsDead && e.transform.IsChildOf(garrison) &&
                e.transform.position.y >= home.y-1 && Vector3.Distance(Chest,e.TargetPoint)<=30) return true;
        return false;
    }

    IEnumerator Command()
    {
        ActivateMetal(Zinc);
        Cue(new Color(.58f,1,.02f),BossAudio.Kind.ShoutBlast);
        motion.PlayAttack(.95f,.5f);
        yield return new WaitForSeconds(.45f);
        Rally(false);
    }

    bool IsLivingGuard(Enemy guard) =>
        guard && guard != self && guard.isActiveAndEnabled && !guard.IsDead &&
        guard.transform.IsChildOf(garrison);

    bool InHall(Enemy guard) =>
        KingOrders.InsideHall(guard.transform.position, KingOrders.HallEntrance(home));

    Vector3 StairExit()
    {
        var ramp = stairWalkway.GetComponent<BoxCollider>();
        Vector3 landing = stairWalkway.TransformPoint(ramp.center +
            new Vector3(0, ramp.size.y * .5f, -ramp.size.z * .5f));
        return landing - Flat(stairWalkway.forward).normalized * 1.5f;
    }

    IEnumerator BringGuardsToStairs()
    {
        // Capture original floor membership before guards start chasing the player.
        var reinforcements = new List<Enemy>();
        foreach (Transform floor in garrison)
        {
            if (floor.name != "Floor 1" && floor.name != "Floor 2") continue;
            reinforcements.AddRange(floor.GetComponentsInChildren<Enemy>());
        }
        yield return new WaitForSeconds(teleportAfter);
        if (!active || !player || player.IsDead || !stairWalkway) yield break;

        Vector3 exit = StairExit();
        Vector3 forward = -Flat(stairWalkway.forward).normalized;
        var occupied = new List<Vector3>();
        var guards = garrison.GetComponentsInChildren<Enemy>();
        foreach (var guard in guards)
            if (IsLivingGuard(guard)) occupied.Add(guard.transform.position);

        // Spread the surviving column over the upper landing, even during a boss flight.
        int slot = 0;
        foreach (var guard in reinforcements)
        {
            if (!IsLivingGuard(guard) || InHall(guard) ||
                !guard.TryGetComponent<NavMeshAgent>(out var unit) || !unit.isActiveAndEnabled) continue;
            bool moved = false;
            while (slot < 40 && !moved)
            {
                int row = slot / 5, column = slot % 5 - 2;
                slot++;
                Vector3 goal = exit + (forward * row + stairWalkway.right * column) * 1.5f;
                if (!NavMesh.SamplePosition(goal, out var hit, 1.5f, unit.areaMask) ||
                    Mathf.Abs(hit.position.y - home.y) > 1f) continue;
                Vector3 point = hit.position;
                if (occupied.Exists(p => (p - point).sqrMagnitude < 1.44f)) continue;
                moved = unit.Warp(point);
                if (moved) occupied.Add(point);
            }
            if (!moved)
                Debug.LogWarning($"三樓樓梯口無法安置 {guard.name}，保留原有行軍指令。", guard);
            else
                GiveOrder(guard, true);
        }
    }

#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
    static void BindOpenFinalStage()
    {
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/Scenes/FinalStage/FinalStage.unity");
            if (!scene.isLoaded) return;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var king in root.GetComponentsInChildren<KingBoss>(true))
                    king.BindMissingPrefabs();
        };
    }

    void BindMissingPrefabs()
    {
        var refs = new List<Enemy>();
        if (reinforcementPrefabs != null)
            foreach (var prefab in reinforcementPrefabs)
                if (prefab && UnityEditor.EditorUtility.IsPersistent(prefab)) refs.Add(prefab);
        if (refs.Count > 0 && refs.Count == reinforcementPrefabs.Length) return;
        foreach (var kind in new[] { "Guard", "Thrower", "Ambusher" })
        {
            var model = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                $"Assets/Castle/Prefabs/{kind}.prefab");
            if (model && model.TryGetComponent<Enemy>(out var guard) && !refs.Contains(guard))
                refs.Add(guard);
        }
        if (refs.Count == 0) return;
        if (!Application.isPlaying) UnityEditor.Undo.RecordObject(this, "Bind King Reinforcement Prefabs");
        reinforcementPrefabs = refs.ToArray();
        if (!Application.isPlaying) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }
#endif

    void PrepareReinforcements()
    {
#if UNITY_EDITOR
        BindMissingPrefabs();
#endif
        var valid = new List<Enemy>();
        if (reinforcementPrefabs != null)
            foreach (var prefab in reinforcementPrefabs)
                if (prefab && !prefab.gameObject.scene.IsValid()) valid.Add(prefab);
        reinforcementPrefabs = valid.ToArray();
        if (!stairWalkway)
        {
            foreach (var ramp in FindObjectsByType<BoxCollider>(FindObjectsSortMode.None))
                if (ramp.name == "Stair Walkway" && (!stairWalkway || ramp.transform.position.y > stairWalkway.position.y))
                    stairWalkway = ramp.transform;
        }
        if (stairWalkway && !stairWalkway.GetComponent<BoxCollider>()) stairWalkway = null;
        if (valid.Count == 0 || !stairWalkway)
            Debug.LogError("[KingBoss] 無法召喚，請檢查 Reinforcement Prefabs 和 Stair Walkway 的 BoxCollider。", this);
    }

    const int ReinforcementThreshold = 2;

    int CountHallGuards(bool report = false)
    {
        int count = 0;
        foreach (var guard in Enemy.ActiveEnemies)
        {
            if (!IsLivingGuard(guard) || !InHall(guard)) continue;
            count++;
            if (report) Debug.Log($"存活守軍 {guard.name}，世界座標 {guard.transform.position}", guard);
        }
        return count;
    }

    [ContextMenu("查看召喚狀態")]
    void ReportSummonState()
    {
        if (!Application.isPlaying || !active || !player || player.IsDead)
        {
            Debug.Log("國王戰鬥尚未開始或已結束。", this);
            return;
        }
        if (reinforcementPrefabs == null || reinforcementPrefabs.Length == 0)
        {
            Debug.LogWarning("國王沒有設定援軍 Prefab。", this);
            return;
        }
        if (summonRemaining > 0)
        {
            Debug.Log($"距下次檢查王座廳還有 {summonRemaining:F1} 秒。", this);
            return;
        }
        int alive = CountHallGuards(true);
        if (alive > ReinforcementThreshold)
            Debug.Log($"王座廳內尚有 {alive} 名守軍，暫不召喚。", this);
        else
            Debug.Log($"王座廳內剩下 {alive} 名守軍，可召喚援軍。", this);
    }

    void TickReinforcements()
    {
        summonRemaining -= Time.deltaTime;
        if (summonRemaining > 0 || reinforcementPrefabs.Length == 0 || !stairWalkway) return;
        if (!callingGuards && Time.time < nextHallCheck) return;
        nextHallCheck = Time.time + .5f;
        int alive = CountHallGuards();
        if (alive != lastGuardCount)
        {
            lastGuardCount = alive;
            Debug.Log($"[KingBoss] 王座廳存活守軍 {alive} 名。", this);
        }
        if (alive > ReinforcementThreshold) { callingGuards = false; return; }
        if (!callingGuards)
        {
            callingGuards = true;
            summonRemaining = .65f;
            Debug.Log("嘗試召喚", this);
            StartCoroutine(SummonFlash());
            BossAudio.Play(BossAudio.Kind.ShoutBlast, Chest);
            return;
        }
        callingGuards = false;
        SummonReinforcements();
    }

    void SummonReinforcements()
    {
        Debug.Log("可以召喚", this);
        summonRemaining = 2f;
        Vector3 exit = StairExit();
        Vector3 entrance = KingOrders.HallEntrance(home);
        if (!NavMesh.SamplePosition(entrance, out var door, 3f, agent.areaMask))
        {
            Debug.LogWarning($"召喚失敗，王座廳入口 {entrance} 附近找不到 NavMesh。", this);
            return;
        }

        int count = Random.Range(1, 4);
        int spawned = 0;
        var path = new NavMeshPath();
        // Search adjacent rows on the landing if a slot is off the connected mesh.
        var used = new List<Vector3>();
        for (int i = 0; i < 15 && spawned < count; i++)
        {
            int column = i % 5;
            int offset = (column % 2 == 0 ? 1 : -1) * ((column + 1) / 2);
            Vector3 slot = exit + stairWalkway.right * (offset * 1.5f)
                - Flat(stairWalkway.forward).normalized * ((i / 5) * 1.5f);
            if (!NavMesh.SamplePosition(slot, out var spawn, 2f, agent.areaMask) ||
                Mathf.Abs(spawn.position.y - home.y) > 1f ||
                used.Exists(p => (p - spawn.position).sqrMagnitude < 1.44f) ||
                !NavMesh.CalculatePath(spawn.position, door.position, agent.areaMask, path) ||
                path.status != NavMeshPathStatus.PathComplete) continue;

            var prefab = reinforcementPrefabs[Random.Range(0, reinforcementPrefabs.Length)];
            var guard = Instantiate(prefab, spawn.position,
                Quaternion.LookRotation(Flat(door.position - spawn.position)), garrison);
            GiveOrder(guard, true);
            used.Add(spawn.position);
            spawned++;
        }
        if (spawned == 0)
            Debug.LogWarning($"召喚失敗，三樓樓梯口 {exit} 附近沒有能走到王座廳 {door.position} 的生成點。", stairWalkway);
        else
        {
            summonRemaining = Random.Range(reinforcementDelay.x, reinforcementDelay.y);
            Debug.Log($"國王在三樓樓梯口召喚了 {spawned} 名援軍。", this);
        }
    }

    // Opening rally has its own short flash above the crown.
    IEnumerator SummonFlash()
    {
        var beacon = new GameObject("Summon Flash").AddComponent<Light>();
        beacon.transform.SetParent(transform,false);
        beacon.transform.localPosition = Vector3.up * 3;
        beacon.color = new Color(1,.15f,.75f);
        beacon.range = 6;
        Destroy(beacon.gameObject, 1f);
        for (float t = 0; t < 1 && beacon; t += Time.deltaTime)
        {
            beacon.intensity = 8 * (1 - t);
            yield return null;
        }
    }

    void Rally(bool summon)
    {
        foreach (var e in garrison.GetComponentsInChildren<Enemy>())
        {
            if (e.IsDead || !e.isActiveAndEnabled) continue;
            bool downstairs = e.transform.position.y < home.y-1;
            if (!summon && !downstairs && Vector3.Distance(e.TargetPoint,Chest)>30) continue;
            GiveOrder(e, downstairs);
        }
    }

    void GiveOrder(Enemy guard, bool march)
    {
        if (guard.TryGetComponent<EnemyAmbush>(out var ambush)) ambush.Wake();
        if (!guard.TryGetComponent<KingOrders>(out var orders)) orders = guard.gameObject.AddComponent<KingOrders>();
        orders.Command(march && stairWalkway, stairWalkway ? stairWalkway.position : home, home, guardSpeedMultiplier);
    }

    GameObject heldBottle;
    bool TryDrink()
    {
        if (!phaseTwo || Ratio >= 1f || drank || drinkBlockedRounds > 0 || Time.time < nextHeal)
            return false;
        float chance = Mathf.Lerp(.1f, .45f, Mathf.InverseLerp(.5f, .1f, Ratio));
        if (Random.value >= chance) return false;
        Begin(Drink(), false);
        return true;
    }

    IEnumerator Drink()
    {
        drank = true;
        nextHeal = Time.time + healCooldown;
        Cue(Color.green, BossAudio.Kind.Reclaim);
        heldBottle=Instantiate(healingBottle,transform);
        heldBottle.transform.localScale=Vector3.one*2.6f;
        float hp=self.CurrentHealth;
        Vector3 hand=leftHand ? transform.InverseTransformPoint(leftHand.position) : new Vector3(-.6f,1.1f,.25f);
        for (float t=0;t<drinkTime && self.CurrentHealth>=hp;t+=Time.deltaTime)
        {
            float f=Mathf.SmoothStep(0,1,t/Mathf.Max(.01f,drinkTime*.65f));
            heldBottle.transform.localPosition=Vector3.Lerp(hand,new Vector3(-.13f,2.03f,.43f),f);
            heldBottle.transform.localRotation=Quaternion.Euler(-115*f,0,18);
            yield return null;
        }
        if (self.CurrentHealth < hp)
        {
            drinkBlockedRounds=Random.Range(2,4);
            var pickup = new GameObject("Dropped All");
            Vector3 drop=transform.position+transform.right*.88f;
            if (agent.Raycast(drop,out var edge)) drop=edge.position;
            pickup.transform.position=drop+Vector3.up*.15f;
            var trigger=pickup.AddComponent<SphereCollider>();
            trigger.isTrigger=true;
            trigger.center=Vector3.up*.6f;
            trigger.radius=1.15f;
            var vial=pickup.AddComponent<MetalVial>();
            vial.metals=new[]{MetalType.All};
            vial.mode=MetalVial.RefillMode.FillTo;
            vial.amount=1;
            heldBottle.transform.SetParent(pickup.transform,true);
            var falling=pickup.AddComponent<RoyalBottleDrop>();
            falling.Release(heldBottle.transform,vial,trigger);
            heldBottle=null;
            motion.PlayHurt();
            BossAudio.Play(BossAudio.Kind.AxeStick,Chest);
            yield return new WaitForSeconds(.6f);
        }
        else
        {
            Destroy(heldBottle);
            self.Heal(self.MaxHealth * .1f);
        }
    }

    void Cue(Color color,BossAudio.Kind sound)
    {
        signal.color=color;
        signal.enabled=true;
        BossAudio.Play(sound,Chest);
    }

    void Equip()
    {
        Transform head=null;
        foreach (var bone in motion.GetComponentsInChildren<Transform>())
        {
            if (bone.name=="head") head=bone;
            if (bone.name=="hand_l") leftHand=bone;
        }
        if (head) crown.SetParent(head,true);
        signal=new GameObject("Metal Tell").AddComponent<Light>();
        signal.transform.SetParent(transform,false);
        signal.transform.localPosition=new Vector3(0,1.7f,.8f);
        signal.range=4;
        signal.intensity=5;
        signal.enabled=false;
    }
}
