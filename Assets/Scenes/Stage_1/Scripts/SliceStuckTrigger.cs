using UnityEngine;
using System.Collections;

public class SliceStuckTrigger : MonoBehaviour
{
    public Transform snapPoint;
    public float snapDuration = 0.15f;
    [SerializeField] private AudioClip snapClip;
    [SerializeField, Range(0f, 1f)] private float snapVolume = 0.9f;
    [Header("Anchor Reveal")]
    [SerializeField] private MetalDisplayer stuckAnchor;
    [SerializeField, Min(0f)] private float dropHeight = 0.55f;
    private bool triggered;

    private void OnTriggerEnter(Collider other)
    {
        if (triggered || snapPoint == null) return;

        Rigidbody rb = other.attachedRigidbody;
        if (rb == null || !rb.TryGetComponent<Slice>(out _)) return;

        triggered = true;
        rb.isKinematic = true;
        rb.detectCollisions = false;

        if (rb.TryGetComponent<MetalDisplayer>(out var metalDisplayer))
            metalDisplayer.enabled = false;

        if (rb.TryGetComponent<MetalImpactFeedback>(out var metalImpactFeedback))
            metalImpactFeedback.enabled = false;

        StartCoroutine(SnapSlice(rb));
    }

    private Quaternion GetClosestRotation(Quaternion rotation)
    {
        Quaternion closest = snapPoint.rotation;
        float minAngle = Quaternion.Angle(rotation, closest);

        for (int i = 1; i < 4; i++)
        {
            Quaternion candidate = snapPoint.rotation * Quaternion.Euler(0f, i * 90f, 0f);
            float angle = Quaternion.Angle(rotation, candidate);
            if (angle >= minAngle) continue;

            minAngle = angle;
            closest = candidate;
        }
        return closest;
    }

    private IEnumerator SnapSlice(Rigidbody rb)
    {
        Vector3 startPosition = rb.position;
        Quaternion startRotation = rb.rotation;
        Quaternion targetRotation = GetClosestRotation(startRotation);
        float elapsed = 0f;

        while (elapsed < snapDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / snapDuration);
            t = 1f - Mathf.Pow(1f - t, 3f);

            rb.position = Vector3.Lerp(startPosition, snapPoint.position, t);
            rb.rotation = Quaternion.Slerp(startRotation, targetRotation, t);
            yield return null;
        }

        rb.position = snapPoint.position;
        rb.rotation = targetRotation;
        if (snapClip && snapVolume > 0f)
        {
            var source = snapPoint.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0.8f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 5f;
            source.maxDistance = 40f;
            source.PlayOneShot(snapClip, snapVolume * MasterVolume.Other);
        }

        GetComponent<Collider>().enabled = false;
        rb.detectCollisions = true;
        if (stuckAnchor)
            yield return RevealAnchor();

        enabled = false;
    }

    private IEnumerator RevealAnchor()
    {
        Transform anchor = stuckAnchor.transform;
        Vector3 rest = anchor.localPosition;
        Quaternion rotation = anchor.localRotation;
        var hitbox = stuckAnchor.GetComponent<Collider>();

        // Show the mesh without registering a target until the anchor is seated.
        stuckAnchor.enabled = false;
        if (hitbox) hitbox.enabled = false;
        Vector3 raised = rest + Vector3.up * dropHeight;
        Vector3 forward = rotation * Vector3.forward;
        anchor.localPosition = raised - forward * 0.5f;
        anchor.gameObject.SetActive(true);

        const float shakeTime = 0.24f;
        const float fallTime = 0.32f;
        const float settleTime = 0.36f;
        for (float elapsed = 0f; elapsed < shakeTime + fallTime + settleTime; elapsed += Time.deltaTime)
        {
            Vector3 position;
            float tilt;
            if (elapsed < shakeTime)
            {
                float t = elapsed / shakeTime;
                float shake = Mathf.Sin(6f * Mathf.PI * t);
                position = raised - forward * Mathf.SmoothStep(0.5f, 0.12f, t)
                    + Vector3.right * (0.026f * shake);
                tilt = 5f * shake - 8f * t;
            }
            else if (elapsed < shakeTime + fallTime)
            {
                float t = (elapsed - shakeTime) / fallTime;
                position = Vector3.Lerp(raised, rest, t * t)
                    - forward * (0.12f * (1f - t) * (1f - t));
                tilt = Mathf.Lerp(-8f, 5f, t);
            }
            else
            {
                float t = (elapsed - shakeTime - fallTime) / settleTime;
                float damping = (1f - t) * (1f - t);
                float phase = 2f * Mathf.PI * t;
                position = rest + Vector3.up * (0.12f * Mathf.Abs(Mathf.Sin(phase)) * damping);
                tilt = 5f * Mathf.Cos(phase * 2f) * damping;
            }
            anchor.SetLocalPositionAndRotation(position, rotation * Quaternion.Euler(0f, 0f, tilt));
            yield return null;
        }

        anchor.SetLocalPositionAndRotation(rest, rotation);
        if (hitbox) hitbox.enabled = true;
        stuckAnchor.enabled = true;
    }
}
