using UnityEngine;
using System.Collections;

public class MetalLock : MonoBehaviour
{
    public PlayerMetalManipulator manipulator;
    public MetalDisplayer lockMetal;
    public Transform platformPivot;

    [Header("Lock")]
    public Vector3 unlockOffset = new Vector3(0f, 0.25f, 0f);
    public float unlockDuration = 0.15f;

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
        StartCoroutine(Unlock());
    }

    private IEnumerator Unlock()
    {
        Transform lockTransform = lockMetal.transform;
        Vector3 startPosition = lockTransform.localPosition;
        Vector3 endPosition = startPosition + unlockOffset;
        float elapsed = 0f;

        while (elapsed < unlockDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / unlockDuration));
            lockTransform.localPosition = Vector3.Lerp(startPosition, endPosition, t);
            yield return null;
        }
        lockTransform.localPosition = endPosition;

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