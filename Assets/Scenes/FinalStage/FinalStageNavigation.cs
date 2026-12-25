using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-500)]
public sealed class FinalStageNavigation : MonoBehaviour
{
    [SerializeField] private GameObject garrison;
    private bool clearGuardsHeld;

    private void Update()
    {
        var keyboard = Keyboard.current;
        bool held = keyboard != null && keyboard.iKey.isPressed &&
                    keyboard.oKey.isPressed && keyboard.pKey.isPressed;
        if (held == clearGuardsHeld) return;
        clearGuardsHeld = held;
        if (!held || !garrison) return;

        int killed = 0;
        foreach (var guard in garrison.GetComponentsInChildren<Enemy>(true))
        {
            if (!guard || guard.IsDead || guard.TryGetComponent<KingBoss>(out _)) continue;
            guard.Die();
            killed++;
        }
        Debug.Log($"[FinalStage] I + O + P 已擊殺 {killed} 名小怪。", this);
    }

    private void Awake()
    {
        // Only the castle geometry belongs to this hierarchy. Keep agents inactive
        // until the stair flights and all three landings share a navigation mesh.
        var surface = gameObject.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.BuildNavMesh();
        if (surface.navMeshData)
            garrison.SetActive(true);
        else
            Debug.LogError("FinalStage could not build navigation for the garrison.", this);
    }
}
