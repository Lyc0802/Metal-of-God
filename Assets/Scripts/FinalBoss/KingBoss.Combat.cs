using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using static MetalType;

public sealed partial class KingBoss
{
    void StartAnchorFlight(Move move, Vector3 landing)
    {
        lastMove = move;
        ready[Move.Rise] = ready[Move.Grapple] = Time.time + 6;
        Begin(Flight(landing, move == Move.Grapple ? Iron : Steel), false);
    }

    bool PlanFlight(bool pull, out Vector3 landing)
    {
        landing = default;
        float score = float.MaxValue;
        foreach (var a in anchors)
        {
            if (a.weight <= weight || a.TryGetComponent<RoyalMetal>(out _)) continue;
            Vector3 p = a.transform.position;
            if ((p.y > home.y + 4) != pull) continue;
            Vector3 delta = Flat(p-Chest);
            float dist = delta.magnitude;
            if (dist > (pull ? 25 : 10) || dist < .4f) continue;
            if (pull && dist < 10f) continue;
            if (!CombatSight.Clear(Chest,p,transform,a.transform)) continue;
            Vector3 goal = transform.position + (pull ? delta*.76f : -delta.normalized*7);
            if (!CanLand(goal,5,out var candidate)) continue;
            float separation = Flat(candidate - Target).magnitude;
            if (separation < Mathf.Max(8f, Flat(Chest - Target).magnitude + 2f)) continue;
            if (-separation < score) { landing=candidate; score=-separation; }
        }
        return score < float.MaxValue;
    }

    static Vector3 Arc(Vector3 from,Vector3 to,float height,float t) =>
        Vector3.Lerp(from,to,t) + Vector3.up*(4*height*t*(1-t));

    bool CanLand(Vector3 goal,float height,out Vector3 landing)
    {
        landing = transform.position;
        if (goal.z < 23 || !NavMesh.SamplePosition(goal,out var nav,2.5f,agent.areaMask)
            || nav.position.y < home.y-.5f || nav.position.y > home.y+2.5f) return false;
        Vector3 previous = transform.position;
        for (int j=1;j<=12;j++)
        {
            Vector3 next = Arc(transform.position,nav.position,height,j/12f);
            Vector3 delta = next-previous;
            foreach (var hit in Physics.CapsuleCastAll(previous+Vector3.up*.65f,previous+Vector3.up*1.85f,
                .53f,delta.normalized,delta.magnitude,~0,QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(transform) || hit.transform.IsChildOf(player.transform)) continue;
                if (hit.normal.y > .75f && j==12) continue;
                return false;
            }
            previous=next;
        }
        landing=nav.position;
        return true;
    }

    IEnumerator Flight(Vector3 landing,MetalType type,float height=5)
    {
        ActivateMetal(type);
        signal.color = type == Steel ? new Color(.03f,1,.48f) : new Color(.58f,.05f,1);
        signal.enabled = true;
        Vector3 from=transform.position;
        Face(landing-from);
        agent.enabled=false;
        StartGesture(type == Iron ? Move.Grapple : Move.Rise, .26f);
        for (float t=0;t<1;)
        {
            t=Mathf.Min(1,t+Time.deltaTime/.92f);
            if (t >= .28f && !gestureReleased) ReleaseGesture();
            transform.position=Arc(from,landing,height,t);
            yield return null;
        }
        agent.enabled=true;
        agent.Warp(landing);
        agent.isStopped=true;
        EndGesture();
        yield return new WaitForSeconds(.48f);
    }
}
