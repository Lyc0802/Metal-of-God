using UnityEngine;

public sealed partial class KingBoss
{
    // Overlay the animated walk cycle. Restore the untouched local rotations
    // before the next Animator pass, including frames where it is culled.
    readonly Transform[] poseBones = new Transform[8];
    readonly Quaternion[] originalPose = new Quaternion[8];
    bool poseBound, poseApplied;
    Move gesture;
    float gestureStart, windupLength, releaseStart, lastShot;
    float recoveryStart = float.PositiveInfinity;
    float summonStarted = float.NegativeInfinity;
    bool gestureReleased;

    void BindGestureBones()
    {
        string[] names = { "spine_04", "head", "upperarm_l", "lowerarm_l",
            "hand_l", "upperarm_r", "lowerarm_r", "hand_r" };
        foreach (var bone in motion.GetComponentsInChildren<Transform>(true))
        {
            int i = System.Array.IndexOf(names, bone.name);
            if (i >= 0) poseBones[i] = bone;
        }
        for (int i = 0; i < names.Length; i++)
        {
            if (poseBones[i]) continue;
            Debug.LogWarning($"King gesture bone missing: {names[i]}", this);
            return;
        }
        poseBound = true;
    }

    void RestorePose()
    {
        if (!poseApplied) return;
        for (int i = 0; i < poseBones.Length; i++)
            if (poseBones[i]) poseBones[i].localRotation = originalPose[i];
        poseApplied = false;
    }

    void OnDisable() => RestorePose();

    void StartGesture(Move move, float windup)
    {
        gesture = move;
        gestureStart = Time.time;
        windupLength = Mathf.Max(.01f, windup);
        recoveryStart = float.PositiveInfinity;
        gestureReleased = false;
    }

    void ReleaseGesture()
    {
        if (!gestureReleased) releaseStart = Time.time;
        lastShot = Time.time;
        gestureReleased = true;
    }

    void EndGesture()
    {
        if (float.IsPositiveInfinity(recoveryStart))
            recoveryStart = Time.time + (gesture == Move.Rally ? .14f : 0);
    }

    void LateUpdate()
    {
        if (!self || self.IsDead || !active) return;
        float now = Time.time;
        if (now >= recoveryStart + .24f) gesture = Move.None;
        float summonTime = now - summonStarted;
        // Reinforcements run independently. Never steal an arm from a live cast.
        bool summon = gesture == Move.None && summonTime < 1;
        Move move = summon ? Move.Summon : gesture;
        if (move == Move.None) return;
        float age = summon ? summonTime : now - gestureStart;
        float readyTime = summon ? .65f : windupLength;
        float charge = Mathf.SmoothStep(0, 1, age / readyTime);
        float weight = Mathf.SmoothStep(0, 1, age / Mathf.Min(.28f, readyTime * .7f));
        weight *= Mathf.SmoothStep(1, 0, summon ? (age - .8f) / .2f : (now - recoveryStart) / .24f);
        float strike = summon ? age - .65f : gestureReleased ? now - releaseStart : -1;
        float pulse = !summon && gestureReleased
            ? Mathf.Sin(Mathf.PI * Mathf.Clamp01((now - lastShot) / .19f)) : 0;

        if (poseBound)
        {
            for (int i = 0; i < poseBones.Length; i++)
                originalPose[i] = poseBones[i].localRotation;
            poseApplied = true;
            Pose(move, charge, strike, pulse, weight);
        }
        if (heldBottle && move == Move.Drink)
        {
            Vector3 grip = poseBound ? transform.InverseTransformPoint(poseBones[4].position)
                : Vector3.Lerp(new Vector3(-.6f,1.1f,.25f),new Vector3(-.13f,2.03f,.43f),charge);
            heldBottle.transform.localPosition = grip;
            heldBottle.transform.localRotation = Quaternion.Euler(-115 * charge, 0, 18);
        }
    }

    // Wrist targets in metres from each shoulder, in the king's facing space.
    void Pose(Move move, float charge, float strike, float pulse, float weight)
    {
        float t = Mathf.SmoothStep(0, 1, (strike + .035f) / .16f);
        Vector3 left, right, torso;
        float chin = 0;
        switch (move)
        {
            case Move.Volley: // Right arm snaps forward with each blade.
                left = new(-.48f,-.26f,-.18f);
                right = Vector3.Lerp(new(.37f,.12f+.34f*charge,.12f),
                    new(.06f-.12f*pulse,.07f-.16f*pulse,.56f+.12f*pulse),t);
                torso = new(9*t, 24-47*t, -7);
                break;
            case Move.Recall: // Left hand hooks the distant swords over the shoulder.
                left = Vector3.Lerp(new(-.14f,.14f,.64f),
                    new(-.41f,.24f+.14f*pulse,-.17f-.13f*pulse),t);
                right = new(-.32f,-.3f,.22f);
                torso = new(10-23*t,-20+51*t,10);
                break;
            case Move.Push: // Cross the wrists, then throw both arms wide.
                left = Vector3.Lerp(new(.38f,.08f,.32f),new(-.64f,.09f,.22f),t);
                right = new(-left.x,left.y-.14f,left.z);
                torso = new(16-27*t,0,0);
                break;
            case Move.Pull: // Gather from a low, open stance into the sternum.
                left = Vector3.Lerp(new(-.5f,-.38f,.24f),new(.16f,-.09f,.29f),t);
                right = new(-left.x,left.y,left.z);
                torso = new(-12+32*t,0,0);
                break;
            case Move.Rise: // Press both palms down and behind the hips.
                left = Vector3.Lerp(new(-.38f,.12f,.32f),new(-.21f,-.57f,-.26f),t);
                right = new(-left.x,left.y,left.z);
                torso = new(-14+21*t,0,0);
                chin = -14;
                break;
            case Move.Grapple: // Reach upward along the flight path and reel in.
                left = Vector3.Lerp(new(.05f,.48f,.46f),new(-.25f,-.19f,.4f),t);
                right = new(.34f,-.32f,-.39f);
                torso = new(26*t,-22,15);
                break;
            case Move.Rally: // Salute, then point across the hall.
                left = new(.14f,-.38f,.23f);
                right = Vector3.Lerp(new(-.12f,.21f,.26f),new(.38f,.29f,.45f),t);
                torso = new(-7,-27+45*t,-9);
                break;
            case Move.Summon: // Lift both hands into a high V.
                left = new(-.41f,.08f+.45f*charge-.21f*t,.09f);
                right = new(-left.x,left.y,left.z);
                torso = new(-14+18*t,0,0);
                chin = -16;
                break;
            case Move.Drop: // Overhead two-handed slam.
                left = Vector3.Lerp(new(.12f,.6f,.24f),new(.07f,-.47f,.43f),t);
                right = new(-left.x,left.y,left.z);
                torso = new(-15+43*t,0,0);
                chin = -22+27*t;
                break;
            case Move.Drag: // Brace, twist and haul across the waist.
                float haul = Mathf.SmoothStep(0,1,strike/.51f);
                left = Vector3.Lerp(new(.38f,-.29f,.42f),new(-.34f,-.33f,-.18f),haul);
                right = Vector3.Lerp(new(.15f,-.23f,.56f),new(-.42f,-.31f,.26f),haul);
                torso = new(17-32*haul,32-67*haul,11-22*haul);
                break;
            case Move.Drink:
                left = Vector3.Lerp(new(-.19f,-.54f,.22f),new(.16f,.19f,.38f),charge);
                right = new(.19f,-.55f,-.18f);
                torso = new(-5*charge,6,0);
                chin = -19*charge;
                break;
            default: return;
        }
        RotateInFacingSpace(poseBones[0],torso*weight);
        RotateInFacingSpace(poseBones[1],new Vector3(chin,-torso.y*.65f,-torso.z*.5f)*weight);
        AimArm(2,left,-1,weight);
        AimArm(5,right,1,weight);
    }

    void RotateInFacingSpace(Transform bone, Vector3 degrees)
    {
        Quaternion facing = transform.rotation;
        bone.rotation = facing * Quaternion.Euler(degrees) * Quaternion.Inverse(facing) * bone.rotation;
    }

    // Two-bone IK with outward elbow poles. Clamp reach to the imported skeleton.
    void AimArm(int index, Vector3 target, float side, float weight)
    {
        Transform upper = poseBones[index], elbow = poseBones[index+1], hand = poseBones[index+2];
        Vector3 arm = elbow.position - upper.position;
        float a = arm.magnitude, b = (hand.position - elbow.position).magnitude;
        if (a < .001f || b < .001f) return;
        Vector3 axis = transform.TransformDirection(target.normalized);
        Vector3 pole = transform.TransformDirection(new Vector3(side,-.85f,-.52f));
        Vector3 bend = Vector3.ProjectOnPlane(pole,axis).normalized;
        float reach = Mathf.Clamp(target.magnitude, Mathf.Abs(a-b)+.001f, a+b-.001f);
        float along = (a*a - b*b + reach*reach) / (2*reach);
        Vector3 toElbow = axis*along + bend*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
        Vector3 toHand = axis*reach - toElbow;
        Quaternion upperBase = upper.localRotation;
        Quaternion elbowBase = elbow.localRotation;
        upper.rotation = Quaternion.FromToRotation(arm,toElbow) * upper.rotation;
        elbow.rotation = Quaternion.FromToRotation(hand.position-elbow.position,toHand) * elbow.rotation;
        upper.localRotation = Quaternion.Slerp(upperBase,upper.localRotation,weight);
        elbow.localRotation = Quaternion.Slerp(elbowBase,elbow.localRotation,weight);
    }
}
