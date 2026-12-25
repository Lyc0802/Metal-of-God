using UnityEngine;
using System.Collections;

public class MetalLock : MonoBehaviour
{
    public PlayerMetalManipulator manipulator;
    public MetalDisplayer lockMetal;
    public Transform platformPivot;

    [Header("Lock")]
    public Vector3 localHinge = new Vector3(0f, 0.36f, -0.42f);
    public float unlockAngle = 108f;
    public float unlockDuration = 0.42f;
    [SerializeField] private AudioClip breakClip;
    [SerializeField, Range(0f, 1f)] private float breakVolume = 0.9f;

    [Header("Platform")]
    public Vector3 rotationAxis = Vector3.right;
    public float openAngle = 90f;
    public float openDuration = 0.6f;
    public float bounceAngle = 20f;
    public float bounceDuration = 0.4f;

    private bool unlocked;

    private void OnEnable()
    {
        if (manipulator) manipulator.Fired += OnMetalFired;
    }

    private void OnDisable()
    {
        if (manipulator) manipulator.Fired -= OnMetalFired;
    }

    private void OnMetalFired(MetalSurface target, bool isPull, float pulseTime)
    {
        if (unlocked || !lockMetal || !platformPivot || target.Metal != lockMetal) return;

        unlocked = true;
        lockMetal.enabled = false;
        manipulator.Release();
        StartCoroutine(Unlock(isPull));
    }

    private void PlayBreakSound()
    {
        if (!breakClip || breakVolume <= 0f) return;

        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0.8f;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 5f;
        source.maxDistance = 40f;
        source.PlayOneShot(breakClip, breakVolume * MasterVolume.Other);
    }

    private IEnumerator Unlock(bool isPull)
    {
        Transform hook = lockMetal.transform;
        Quaternion closed = hook.localRotation;
        Vector3 arm = Vector3.Scale(localHinge, hook.localScale);
        Vector3 hinge = hook.localPosition + closed * arm;

        void SetHookAngle(float angle)
        {
            Quaternion rotation = closed * Quaternion.AngleAxis(-angle, Vector3.right);
            hook.SetLocalPositionAndRotation(hinge - rotation * arm, rotation);
        }

        // Pull takes up the slack. A push loads the catch before it snaps free.
        const float releasePoint = 0.2f;
        bool soundPlayed = false;
        float elapsed = 0f;
        while (elapsed < unlockDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / unlockDuration);
            float preload = isPull ? 8f : -2f;
            float peak = unlockAngle + (isPull ? 9f : 15f);
            float angle;
            if (!soundPlayed && t >= releasePoint)
            {
                PlayBreakSound();
                soundPlayed = true;
            }

            if (t < releasePoint)
                angle = Mathf.SmoothStep(0f, preload, t / releasePoint);
            else if (t < 0.72f)
                angle = Mathf.SmoothStep(preload, peak, (t - releasePoint) / (0.72f - releasePoint));
            else
                angle = Mathf.SmoothStep(peak, unlockAngle, (t - 0.72f) / 0.28f);

            SetHookAngle(angle);
            yield return null;
        }
        if (!soundPlayed) PlayBreakSound();
        SetHookAngle(unlockAngle);

        Quaternion startRotation = platformPivot.localRotation;
        Vector3 axis = rotationAxis.normalized;
        elapsed = 0f;

        // 重力加速下落
        while (elapsed < openDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / openDuration);
            platformPivot.localRotation = startRotation * Quaternion.AngleAxis(openAngle * t * t, axis);
            yield return null;
        }

        // 撞擊後回彈，第二次回彈的幅度較小
        elapsed = 0f;
        while (elapsed < bounceDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / bounceDuration);
            float phase = t < 0.7f ? t / 0.7f : (t - 0.7f) / 0.3f;
            float amplitude = t < 0.7f ? bounceAngle : bounceAngle * 0.25f;
            float bounce = amplitude * 4f * phase * (1f - phase);
            float angle = openAngle - Mathf.Sign(openAngle) * bounce;

            platformPivot.localRotation = startRotation * Quaternion.AngleAxis(angle, axis);
            yield return null;
        }

        platformPivot.localRotation = startRotation * Quaternion.AngleAxis(openAngle, axis);
        enabled = false;
    }
}
