using System.Collections;
using UnityEngine;

// The bottle can finish falling even when the king dies during his stagger.
public sealed class RoyalBottleDrop : MonoBehaviour
{
    public void Release(Transform model, MetalVial vial, Collider trigger)
    {
        vial.enabled = false;
        trigger.enabled = false;
        StartCoroutine(Fall(model, vial, trigger));
    }

    IEnumerator Fall(Transform model, MetalVial vial, Collider trigger)
    {
        Vector3 start = model.localPosition;
        Quaternion rotation = model.localRotation;
        for (float t = 0; t < 1;)
        {
            t = Mathf.Min(1, t + Time.deltaTime / .32f);
            model.localPosition = Vector3.Lerp(start, Vector3.zero, t * t);
            model.localRotation = Quaternion.Slerp(rotation, Quaternion.identity, t);
            yield return null;
        }
        vial.enabled = true;
        trigger.enabled = true;
        Destroy(this);
    }
}
