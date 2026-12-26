using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class KingBoss
{
    [SerializeField] ParticleSystem ashParticles;
    Mesh ashSurface;
    Texture2D ashTexture;
    Material ashMaterial;

    IEnumerator Finale()
    {
        // Suppress the generic fall only for the king. Ease out of locomotion first.
        var driver = GetComponent<EnemyAnimationDriver>();
        driver.enabled = false;
        motion.enabled = false;
        motion.Pivot.localRotation = Quaternion.identity;
        var animator = driver.Animator;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.SetFloat("Speed", 0);
        animator.speed = 1;
        animator.CrossFadeInFixedTime("Base Layer.Idle", .2f);

        DialogueUI.Show(new[] { new DialogueLine { Text = "This... this is impossible...", Duration = 2.6f } },
            "Rashel", null, true);

        yield return new WaitForSeconds(.35f);
        animator.speed = 0;
        var renderer = ResolveAshRenderer();
        if (renderer)
        {
            yield return CoverAndScatter(renderer, animator);
        }
        else
        {
            yield return new WaitForSeconds(3);
            motion.gameObject.SetActive(false);
        }

        var style = new DialogueStyle();
        const float hold = 2.8f;
        DialogueUI.Show(new[] { new DialogueLine { Text = "At last... it's all over.", Duration = hold } },
            "Din", style, true);
        yield return new WaitForSeconds(hold + 2 * style.FadeTime);
        if (throneExit) throneExit.SetActive(true);
        Destroy(gameObject);
    }

    ParticleSystemRenderer ResolveAshRenderer()
    {
        if (!ashParticles)
        {
            var child = transform.Find("Rashel - Death Ash");
            if (!child)
            {
                child = new GameObject("Rashel - Death Ash").transform;
                child.SetParent(transform, false);
            }
            if (!child.TryGetComponent(out ashParticles))
                ashParticles = child.gameObject.AddComponent<ParticleSystem>();
            Debug.LogWarning("KingBoss.ashParticles was unassigned. Rebound the death effect.", ashParticles);
        }

        ashParticles.gameObject.SetActive(true);
        ashParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (!ashParticles.TryGetComponent<ParticleSystemRenderer>(out var renderer))
            renderer = ashParticles.gameObject.AddComponent<ParticleSystemRenderer>();
        if (!renderer)
        {
            Debug.LogError("Rashel - Death Ash has no ParticleSystemRenderer.", ashParticles);
            return null;
        }
        if (!renderer.sharedMaterial || renderer.sharedMaterial.name != "KingAshParticles")
        {
            renderer.sharedMaterial = Resources.Load<Material>("KingAshParticles");
            if (!renderer.sharedMaterial)
            {
                Debug.LogError("Cannot load Resources/KingAshParticles.mat.", renderer);
                return null;
            }
        }
        return renderer;
    }

    // Reconstruct the frozen pose directly in the emitter's coordinate system.
    // A bind pose transforms a mesh vertex into its bone's local space.
    static bool SkinVertices(SkinnedMeshRenderer skin, Matrix4x4 toEmitter, out Vector3[] vertices)
    {
        vertices = null;
        var mesh = skin.sharedMesh;
        if (!mesh.isReadable) return false;
        var bones = skin.bones;
        var matrices = mesh.bindposes;
        var weights = mesh.boneWeights;
        if (matrices.Length == 0 || bones.Length != matrices.Length || weights.Length != mesh.vertexCount)
            return false;

        for (int i = 0; i < bones.Length; i++)
        {
            if (!bones[i]) return false;
            matrices[i] = toEmitter * bones[i].localToWorldMatrix * matrices[i];
        }
        vertices = mesh.vertices;
        for (int i = 0; i < vertices.Length; i++)
        {
            BoneWeight w = weights[i];
            Vector3 p = vertices[i];
            Vector3 result = matrices[w.boneIndex0].MultiplyPoint3x4(p) * w.weight0;
            if (w.weight1 > 0) result += matrices[w.boneIndex1].MultiplyPoint3x4(p) * w.weight1;
            if (w.weight2 > 0) result += matrices[w.boneIndex2].MultiplyPoint3x4(p) * w.weight2;
            if (w.weight3 > 0) result += matrices[w.boneIndex3].MultiplyPoint3x4(p) * w.weight3;
            vertices[i] = result;
        }
        return true;
    }

    Mesh MakeAshSurface(Animator animator)
    {
        var skin = animator.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (!skin) skin = motion.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (!skin || !skin.sharedMesh) return null;

        var toEmitter = ashParticles.transform.worldToLocalMatrix;
        var surface = new Mesh { name = "Rashel - Standing Pose", indexFormat = IndexFormat.UInt32 };
        if (SkinVertices(skin, toEmitter, out var points))
        {
            surface.vertices = points;
            surface.triangles = skin.sharedMesh.triangles;
        }
        else
        {
            // BakeMesh includes scale here. Only apply translation and rotation once.
            skin.BakeMesh(surface, true);
            var matrix = toEmitter * Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
            points = surface.vertices;
            for (int i = 0; i < points.Length; i++)
                points[i] = matrix.MultiplyPoint3x4(points[i]);
            surface.vertices = points;
            if (surface.subMeshCount > 1)
            {
                var allTriangles = surface.triangles;
                surface.triangles = allTriangles;
            }
        }
        surface.RecalculateBounds();
        surface.RecalculateNormals();
        return surface;
    }

    IEnumerator CoverAndScatter(ParticleSystemRenderer renderer, Animator animator)
    {
        var ps = ashParticles;
        var main = ps.main;
        main.maxParticles = 36000;
        main.loop = false;
        main.duration = 8f;
        main.simulationSpeed = 1f;
        main.startSpeed = 0;
        main.startLifetime = 10;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.startSize = new ParticleSystem.MinMaxCurve(.0455f, .0715f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(.075f, .075f, .075f), new Color(.28f, .28f, .28f));
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        var emission = ps.emission;
        emission.enabled = false;
        ashSurface = MakeAshSurface(animator);
        if (!ashSurface || ashSurface.vertexCount == 0)
        {
            Debug.LogError("Rashel: Sovereign has no skinned surface.", animator);
            yield return new WaitForSeconds(3);
            motion.gameObject.SetActive(false);
            yield break;
        }

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Mesh;
        shape.mesh = ashSurface;
        shape.meshShapeType = ParticleSystemMeshShapeType.Triangle;
        shape.useMeshMaterialIndex = false;
        shape.useMeshColors = false;
        shape.position = Vector3.zero;
        shape.rotation = Vector3.zero;
        shape.scale = Vector3.one;
        shape.normalOffset = 0;
        shape.randomPositionAmount = 0;

        // A dense centre and feathered rim hide the skin without square billboards.
        const int size = 32;
        ashTexture = new Texture2D(size, size, TextureFormat.RGBA32, true);
        ashTexture.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x + .5f) / size * 2 - 1, dy = (y + .5f) / size * 2 - 1;
            float alpha = Mathf.SmoothStep(1, 0, (dx * dx + dy * dy - .42f) / .56f);
            ashTexture.SetPixel(x, y, new Color(1, 1, 1, alpha));
        }
        ashTexture.Apply(true, true);
        ashMaterial = new Material(renderer.sharedMaterial);
        ashMaterial.SetTexture("_BaseMap", ashTexture);
        renderer.sharedMaterial = ashMaterial;
        renderer.enabled = true;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        ps.Play();

        // Emit live particles directly from the triangle surface. Keep them still
        // until the whole pose is covered, then give those same grains velocity.
        const float coatTime = 1.45f;
        int emitted = 0;
        for (float t = 0; emitted < main.maxParticles; t += Time.deltaTime)
        {
            int target = Mathf.RoundToInt(main.maxParticles * Mathf.SmoothStep(0, 1, t / coatTime));
            if (target > emitted) ps.Emit(target - emitted);
            emitted = target;
            yield return null;
        }

        yield return new WaitForSeconds(.35f);
        var grains = new ParticleSystem.Particle[ps.particleCount];
        int alive = ps.GetParticles(grains);
        var bounds = ashSurface.bounds;
        if (alive == 0 || bounds.size.y < .5f || bounds.size.y > 4f)
            Debug.LogError($"[KingBoss] Invalid ash surface {bounds}, live particles: {alive}", ps);
        else
            Debug.Log($"[KingBoss] Ash surface {bounds}, live particles: {alive}", ps);
        shape.enabled = false;
        shape.mesh = null;
        Destroy(ashSurface);
        ashSurface = null;
        motion.gameObject.SetActive(false);
        yield return new WaitForSeconds(.2f);
        if (alive > 0) Scatter(ps, grains);
        while (ps.particleCount > 0) yield return null;
    }

    static void Scatter(ParticleSystem ps, ParticleSystem.Particle[] grains)
    {
        var random = new System.Random(821);
        float Next() => (float)random.NextDouble();
        for (int i = 0; i < grains.Length; i++)
        {
            grains[i].velocity = new Vector3(.15f + .95f * Next(), .28f + 1.05f * Next(), Next() - .5f);
            grains[i].startLifetime = grains[i].remainingLifetime = 1.25f + 1.5f * Next();
        }
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = .34f;
        noise.frequency = 1.25f;
        noise.scrollSpeed = .45f;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(
            new Keyframe(0, 1), new Keyframe(.24f, .36f), new Keyframe(1, 0)));
        var color = ps.colorOverLifetime;
        color.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, .35f), new GradientAlphaKey(0, 1) });
        color.color = fade;
        ps.SetParticles(grains, grains.Length);
    }
}
