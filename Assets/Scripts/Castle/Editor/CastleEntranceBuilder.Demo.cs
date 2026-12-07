#if UNITY_EDITOR
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

/// <summary>
/// 進度展示場景（Assets/Scenes/ShowcaseDemo.unity）。選單 Castle/Build Showcase Demo Scene 只在場景還不存在時建立；
/// 之後的修改請直接在場景裡改（或用程式就地修改），不要重建——重建會蓋掉所有手動調整（Castle/Rebuild … 會先備份）。
/// 沿用城堡入口的材質、道具、敵人 Prefab 與工具函式，所以展示的就是正式遊戲裡的東西。沒有任何文字看板或說明 UI。
///
///   z= 66 音效：揮砍與命中（假人）、金屬碰撞、吊燈、飾刀 / 火盆、藥水
///   z=102 對話：五個對話觸發點（旁白、NPC、警告、打斷、延遲）
///   z=132 懷疑值（長廊，四站各自傳送 F3~F6；只有「目前這一站」的敵人會在玩家走近時啟動，見 ShowcaseDemo）：
///         視覺（巡邏）、光線（亮處 vs 暗處）、聲響（金幣 / Stoic）、Zinc / Brass（含埋伏者）
/// 無限金屬、無敵、傳送鍵（1~3）、敵人頭上的懷疑值標籤都由 ShowcaseDemo 提供。
/// </summary>
public static partial class CastleEntranceBuilder
{
    private const string DemoScenePath = "Assets/Scenes/ShowcaseDemo.unity";
    private const float HallStart = 66f;
    private const float HallEnd = 240f;

    private static Material markerMat;

    /// <summary>第一次建立。場景已經存在時不會動它（裡面可能有手動調整過的東西，例如對話區）。</summary>
    [MenuItem("Castle/Build Showcase Demo Scene")]
    public static void BuildShowcaseDemo()
    {
        if (System.IO.File.Exists(DemoScenePath))
        {
            Debug.LogWarning("展示場景已經存在，沒有重建（避免蓋掉手動調整）。要整個重來請用 Castle/Rebuild Showcase Demo Scene (overwrites manual edits)。");
            return;
        }

        BuildShowcaseDemoInternal();
    }

    /// <summary>整個重建，會蓋掉場景裡所有手動調整；蓋掉之前會把現在的場景備份到專案資料夾外的 ShowcaseDemo_Backups。</summary>
    [MenuItem("Castle/Rebuild Showcase Demo Scene (overwrites manual edits)")]
    public static void RebuildShowcaseDemo()
    {
        BuildShowcaseDemoInternal();
    }

    private static void BackupShowcaseScene()
    {
        if (!System.IO.File.Exists(DemoScenePath))
        {
            return;
        }

        string projectRoot = System.IO.Path.GetDirectoryName(Application.dataPath);
        string folder = System.IO.Path.Combine(projectRoot, "ShowcaseDemo_Backups");
        System.IO.Directory.CreateDirectory(folder);
        string target = System.IO.Path.Combine(folder, "ShowcaseDemo_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity");
        System.IO.File.Copy(System.IO.Path.Combine(projectRoot, DemoScenePath), target, true);
        Debug.Log("展示場景已備份：" + target);
    }

    private static void BuildShowcaseDemoInternal()
    {
        var guard = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Guard.prefab");
        var ambusher = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Ambusher.prefab");
        if (!guard || !ambusher)
        {
            Debug.LogError("找不到 Guard / Ambusher Prefab，請先執行 Castle/Build Entrance Corridor。");
            return;
        }

        EnsureFolder(Root + "/Materials");
        CreateMaterials();
        tintedCache.Clear();
        markerMat = Mat("DemoMarker", new Color(.9f, .7f, .3f), .3f, 0, new Color(1.4f, 1f, .35f));

        EditorSceneManager.SaveOpenScenes();
        BackupShowcaseScene();
        AssetDatabase.DeleteAsset(DemoScenePath);
        AssetDatabase.DeleteAsset("Assets/Scenes/ShowcaseDemo_NavMesh.asset");
        AssetDatabase.CopyAsset("Assets/Scenes/CastleEntrance.unity", DemoScenePath);
        var scene = EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
        ClearCastleContent(scene);

        var corridor = new GameObject("Showcase Structure").transform;
        structure = new GameObject("Structure").transform;
        props = new GameObject("Props").transform;
        lights = new GameObject("Lights").transform;
        structure.SetParent(corridor, false);
        props.SetParent(corridor, false);
        lights.SetParent(corridor, false);
        interactives = new GameObject("Showcase Interactives").transform;
        routes = null;

        DemoStructure();
        DemoSfxHall();
        DemoDialogueHall();
        DemoSuspicionStructure();
        ConfigureAtmosphere(scene);
        RenderSettings.ambientLight = new Color(.07f, .072f, .09f);
        RenderSettings.fogDensity = .007f;
        DemoBakeNavMesh(corridor.gameObject);
        var enemies = new GameObject("Showcase Enemies").transform;
        DemoSuspicionEnemies(enemies, guard, ambusher);
        PlacePlayer(scene);
        DemoController(scene);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AddSceneToBuildSettings(DemoScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("Showcase demo built: " + DemoScenePath);
    }

    private static void ClearCastleContent(UnityEngine.SceneManagement.Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            // 城堡入口的內容全部移除；場景裡留著的舊 Player（沒啟用、不是 Prefab）也是殘留物。
            bool staleOldPlayer = root.name == "Player" && !root.activeSelf;
            if (root.name == "Castle Corridor" || root.name == "Castle Interactives" || root.name == "Castle Enemies"
                || root.name == "Patrol Routes" || root.name == "Boss Room Trigger" || root.name == "SaveSetup"
                || root.name == "Potion_Pewter" || root.name == "Potion_Tin" || root.name == "Chain"
                || root.name == "Torch Flame" || root.name == "Showcase Demo" || staleOldPlayer)
            {
                Object.DestroyImmediate(root);
            }
        }
    }

    private static void AddSceneToBuildSettings(string path)
    {
        var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        foreach (var s in scenes)
        {
            if (s.path == path)
            {
                s.enabled = true;
                EditorBuildSettings.scenes = scenes.ToArray();
                return;
            }
        }

        scenes.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    private static void DemoBakeNavMesh(GameObject corridor)
    {
        var surface = corridor.GetComponent<NavMeshSurface>();
        if (!surface)
        {
            surface = corridor.AddComponent<NavMeshSurface>();
        }

        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.BuildNavMesh();
        string path = "Assets/Scenes/ShowcaseDemo_NavMesh.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(surface.navMeshData, path);
        surface.navMeshData = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
    }

    // ------------------------------------------------------------------ helpers

    private static void DemoMarker(Vector3 floorPosition, float radius = 1f)
    {
        var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.name = "Floor Marker";
        Object.DestroyImmediate(disc.GetComponent<Collider>());
        disc.transform.SetParent(props, false);
        disc.transform.position = new Vector3(floorPosition.x, .03f, floorPosition.z);
        disc.transform.localScale = new Vector3(radius * 2, .015f, radius * 2);
        disc.GetComponent<Renderer>().sharedMaterial = markerMat;
    }

    /// <summary>展示用的頂燈（比城堡亮，道具看得清楚）。懷疑值區的光線區不用，那裡的明暗是展示內容。</summary>
    private static void HallLights(float z0, float z1, float spacing = 10f)
    {
        for (float z = z0; z <= z1; z += spacing)
        {
            PointLight("Hall Light", new Vector3(0, 7f, z), new Color(1f, .85f, .65f), 7f, 18f, false);
        }
    }

    private static void HallTorches(float z0, float z1, float spacing = 8f, bool left = true, bool right = true)
    {
        for (float z = z0; z <= z1; z += spacing)
        {
            if (left)
            {
                WallTorch(-1, 14f, z);
            }

            if (right)
            {
                WallTorch(1, 14f, z);
            }
        }
    }

    // ------------------------------------------------------------------ structure

    private static void DemoStructure()
    {
        Slab("Showcase", -14.5f, 14.5f, HallStart, HallEnd);
        Box("Start Wall", structure, new Vector3(0, H * .5f, HallStart - 1), new Vector3(30, H, 2), stone);
        Box("End Wall", structure, new Vector3(0, H * .5f, HallEnd + 1), new Vector3(30, H, 2), stone);
        WallX(-14.5f, HallStart, HallEnd);
        WallX(14.5f, HallStart, HallEnd);
        // 各區之間的隔牆，中間一個 7 公尺寬的門洞。
        foreach (float z in new[] { 102f, 132f })
        {
            WallZ(z, -14f, 14f, 0, 7);
        }
    }

    // ------------------------------------------------------------------ 1. sfx (z 66~102)

    private static void DemoSfxHall()
    {
        HallTorches(70, 100, 6f);
        HallLights(70, 100);

        // A：揮砍與命中（假人，AI 全關、血量極大）。
        var dummy = Spawn(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Guard.prefab"), interactives, "Training Dummy", new Vector3(-9f, 0, 77f), 180);
        foreach (var behaviour in new Behaviour[] { dummy.GetComponent<TestEnemy>(), dummy.GetComponent<EnemySuspicion>(), dummy.GetComponent<EnemySenses>(), dummy.GetComponent<NavMeshAgent>() })
        {
            if (behaviour)
            {
                behaviour.enabled = false;
            }
        }

        var dummyEnemy = dummy.GetComponent<Enemy>();
        dummyEnemy.MaxHealth = 99999;
        dummyEnemy.CurrentHealth = 99999;

        // B：金幣 / 鐵桶（Steel 推出去撞牆、撞地）。
        for (int i = 0; i < 4; i++)
        {
            CoinPurse(new Vector3(7.5f + i * .9f, .3f, 76f));
        }

        Barrel(new Vector3(8f, .5f, 80f));
        Barrel(new Vector3(10f, .5f, 80f));
        Barrel(new Vector3(12f, .5f, 80f));

        // C：吊燈（推 / 拉鎖鏈，整盞砸下來）。
        Chandelier(new Vector3(0, 5.4f, 90f), 3.5f);

        // D：牆上飾刀、火盆。
        BladeDisplay(-1, 14f, 90f, 3f);
        MetalBrazier(new Vector3(-8f, 0, 94f));

        // E：撿取音效（金屬藥水）。
        string prefabPath = AssetDatabase.GUIDToAssetPath("f50fd651b837173498737f9ed34ba927");
        var potion = string.IsNullOrEmpty(prefabPath) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        AddPotion("Demo Potion Pewter", MetalType.Pewter, new Vector3(8f, .002f, 91f), potion);
        AddPotion("Demo Potion Tin", MetalType.Tin, new Vector3(11f, .002f, 91f), potion);
    }

    // ------------------------------------------------------------------ 2. dialogue (z 102~132)

    private static GameObject DemoDialogue(string name, float z, string speaker, DialogueStyle style, bool interrupt, float delay, params string[] lines)
    {
        var go = new GameObject("Dialogue " + name);
        go.transform.position = new Vector3(0, 0, z);
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(8f, 3f, 3f);
        box.center = new Vector3(0, 1.5f, 0);
        var trigger = go.AddComponent<DialogueTrigger>();
        trigger.Speaker = speaker;
        trigger.Style = style;
        trigger.Once = false;
        trigger.Interrupt = interrupt;
        trigger.Delay = delay;
        trigger.Lines = new DialogueLine[lines.Length];
        for (int i = 0; i < lines.Length; i++)
        {
            trigger.Lines[i] = new DialogueLine { Text = lines[i], Duration = 0 };
        }

        DemoMarker(new Vector3(0, 0, z), 1.6f);
        return go;
    }

    private static void DemoDialogueHall()
    {
        HallTorches(106, 130, 6f);
        HallLights(106, 128);

        // 走進發亮的圈圈觸發，由近到遠：旁白 → 角色（自訂樣式）→ 警告（大字）→ 打斷 → 延遲。
        DemoDialogue("1 旁白", 109f, "神", new DialogueStyle(), false, 0,
            "你醒了。我的化身。",
            "你失去了一部分記憶，但金屬會告訴你該怎麼使用祂們。",
            "去皇城吧，擊敗那位被慾望腐蝕的王。");

        var npc = new DialogueStyle
        {
            TextColor = new Color(.7f, .85f, 1f),
            SpeakerColor = new Color(.7f, .85f, 1f, .8f),
            Italic = true,
            FontSize = 32
        };
        DemoDialogue("2 NPC", 115f, "老兵", npc, false, 0,
            "站住。這條路，只有被選中的人才走得過去。",
            "……你身上有鐵與鋼的味道。進去吧，別被守衛看見。");

        var warning = new DialogueStyle
        {
            TextColor = new Color(1f, .3f, .25f),
            SpeakerColor = new Color(1f, .5f, .45f, .9f),
            Bold = true,
            FontSize = 44,
            OutlineWidth = .3f
        };
        DemoDialogue("3 警告", 121f, "典獄長", warning, false, 0,
            "擅闖者，死！",
            "守衛——抓住他！");

        DemoDialogue("4 打斷", 126f, "系統", new DialogueStyle(), true, 0,
            "（這句話打斷了前一段對話）");

        DemoDialogue("5 延遲", 129.5f, "神", new DialogueStyle(), false, 1.5f,
            "……你聽見我的聲音了嗎。");
    }

    // ------------------------------------------------------------------ 3. suspicion (z 132~192)

    private static void DemoSuspicionStructure()
    {
        // F3 視覺（z 134 出生，守衛在 152）：牆上火把只照得到兩側，走道中央會是暗的
        // （暗處敵人的視覺範圍縮小到約 4 成），所以補頂燈，讓這一站是「亮處」。
        HallTorches(136, 154, 6f);
        HallLights(140, 154, 14f);
        // F4 光線（z 162 出生，守衛在 176）：只有左牆有火把與火盆，右半邊刻意不點燈。
        HallTorches(160, 180, 4f, true, false);
        // 火盆放靠牆的位置：放在定位圈與守衛之間會擋住視線（實測擋住了，守衛看不到玩家）。
        MetalBrazier(new Vector3(-12.5f, 0, 172f));
        // 兩個定位圈離守衛 8 公尺。
        DemoMarker(new Vector3(-9f, 0, 168f), 1f);
        DemoMarker(new Vector3(9f, 0, 168f), 1f);
        // F5 聲響（z 186 出生，守衛 / 哨兵在 204）：金幣與鐵桶在 192，離守衛 12 公尺。
        HallTorches(184, 208, 6f);
        PointLight("Sound Area Light", new Vector3(0, 6.5f, 198), new Color(1f, .8f, .55f), 3.5f, 20f, false);
        for (int i = 0; i < 3; i++)
        {
            CoinPurse(new Vector3(8f + i * .8f, .3f, 192f));
        }

        Barrel(new Vector3(4f, .5f, 192f));
        // F6 Zinc / Brass（z 214 出生，守衛在 228、埋伏者在 230）。
        HallTorches(212, 238, 6f);
        PointLight("Zinc Area Light", new Vector3(0, 6.5f, 224), new Color(1f, .8f, .55f), 3.5f, 20f, false);
    }

    /// <summary>展示用：守衛血量調到玩家一刀（攻擊力 25）就會死，方便現場示範擊殺。只影響這個場景，不動 Guard Prefab。</summary>
    private static GameObject OneHit(GameObject guard)
    {
        var enemy = guard.GetComponent<Enemy>();
        enemy.MaxHealth = 20;
        enemy.CurrentHealth = 20;
        return guard;
    }

    private static void DemoSuspicionEnemies(Transform enemies, GameObject guard, GameObject ambusher)
    {
        // F3 視覺：沿 x 巡邏的守衛。
        var patrol = OneHit(Spawn(guard, enemies, "Guard (sight patrol)", new Vector3(-9f, 0, 152f), 90));
        PatrolOf(patrol, Route("Sight Patrol", new Vector3(-9f, 0, 152f), new Vector3(9f, 0, 152f)), 1.2f);

        // F4 光線：亮處、暗處各一個守衛，面向入口站定。
        OneHit(Spawn(guard, enemies, "Guard (lit side)", new Vector3(-9f, 0, 176f), 180, .3f));
        OneHit(Spawn(guard, enemies, "Guard (dark side)", new Vector3(9f, 0, 176f), 180, .3f));

        // F5 聲響：普通守衛會被引開，Stoic 哨兵不會。
        // 展示情境：金幣的聲響只能把他的懷疑值推到 30（低於 35 的調查門檻，所以聽到了也不會動）；
        // 再用 Zinc +45 就會超過門檻，往聲響位置趕過去。IdleDecay 調慢（預設 4/秒），讓展示者有時間瞄準 Zinc。
        var hearing = OneHit(Spawn(guard, enemies, "Guard (hears noise)", new Vector3(8f, 0, 204f), 180, .6f)).GetComponent<EnemySuspicion>();
        hearing.NoiseLevelCap = 30f;
        hearing.IdleDecay = 1.5f;
        OneHit(Spawn(guard, enemies, "Sentinel (stoic)", new Vector3(-9f, 0, 204f), 180, .3f, true));

        // F6 Zinc / Brass 與埋伏者。
        OneHit(Spawn(guard, enemies, "Guard (zinc / brass)", new Vector3(0, 0, 228f), 180, .3f));
        Spawn(ambusher, enemies, "Ambusher (demo)", new Vector3(-9f, 0, 230f), 180);
    }

    // ------------------------------------------------------------------ controller

    private static void DemoController(UnityEngine.SceneManagement.Scene scene)
    {
        var root = new GameObject("Showcase Demo");
        var demo = root.AddComponent<ShowcaseDemo>();
        // F1 音效、F2 對話、F3 視覺、F4 光線、F5 聲響、F6 Zinc/Brass。
        float[] zs = { 70f, 106f, 134f, 162f, 186f, 214f };
        demo.StationPoints = new Transform[zs.Length];
        for (int i = 0; i < zs.Length; i++)
        {
            var point = new GameObject("Station " + (i + 1)).transform;
            point.SetParent(root.transform, false);
            point.position = new Vector3(0, 1.1f, zs[i]);
            demo.StationPoints[i] = point;
        }

        // 玩家從音效區開始（PlacePlayer 預設放在城堡入口的起點）。
        foreach (var go in scene.GetRootGameObjects())
        {
            if (go.name == "Player")
            {
                go.transform.position = new Vector3(0, 1.1f, zs[0]);
                go.transform.rotation = Quaternion.identity;
            }
        }
    }
}
#endif
