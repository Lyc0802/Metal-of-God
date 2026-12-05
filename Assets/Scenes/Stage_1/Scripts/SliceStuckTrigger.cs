using UnityEngine;
using System.Collections;

public class SliceStuckTrigger : MonoBehaviour
{
    public Transform snapPoint;
    public float snapDuration = 0.15f;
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
        GetComponent<Collider>().enabled = false;
        rb.detectCollisions = true;
        enabled = false;
    }
}