using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 城堡的貼圖材質（Poly Haven CC0，放在 Assets/Castle/Textures）：
/// - TexMat：建立 URP Lit 材質（Diffuse + 法線 + AO + 由 Roughness 轉出的 Smoothness 遮罩）。
/// - TiledCube：Unity 內建方塊的 UV 每一面都是 0~1，牆越大貼圖被拉得越糊；
///   這裡替每個方塊產生「以公尺為單位」的 UV（貼圖密度固定），而且軸向對齊的方塊用世界座標當 UV，相鄰的牆 / 地板紋路會連續、沒有接縫。
/// </summary>
public static partial class CastleEntranceBuilder
{
    private const string TextureRoot = "Assets/Castle/Textures";

    /// <summary>材質名稱 → 貼圖每一張涵蓋的公尺數。</summary>
    private static readonly Dictionary<string, float> TileMeters = new Dictionary<string, float>
    {
        { "CastleStone", 4f },
        { "CastleFloor", 2.5f },
        { "CastleTrim", 2.5f },
        { "CastleWood", 1.8f },
        { "CastleDoor", 4f },
        { "CastleDarkSteel", 1.5f },
        { "CastleBarrel", 1.2f },
        { "CastleCarpet", 2f },
    };

    private static float TileOf(Material material)
    {
        return material && TileMeters.TryGetValue(material.name, out float tile) ? tile : 0f;
    }

    // ------------------------------------------------------------------ materials

    private static void ConfigureImport(string path, bool normal, bool srgb)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            return;
        }

        bool dirty = false;
        var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (importer.textureType != type)
        {
            importer.textureType = type;
            dirty = true;
        }

        if (!normal && importer.sRGBTexture != srgb)
        {
            importer.sRGBTexture = srgb;
            dirty = true;
        }

        if (importer.anisoLevel < 8)
        {
            importer.anisoLevel = 8;
            dirty = true;
        }

        if (dirty)
        {
            importer.SaveAndReimport();
        }
    }

    /// <summary>用 Roughness 轉出 URP Lit 要的遮罩圖：R = 金屬度（整張固定）、A = Smoothness (1 - Roughness)。</summary>
    private static Texture2D BuildMask(string id, float metallic)
    {
        string dir = TextureRoot + "/" + id;
        string maskPath = dir + "/" + id + "_mask.png";
        string roughPath = dir + "/" + id + "_rough.jpg";
        var rough = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
        rough.LoadImage(File.ReadAllBytes(roughPath));
        var pixels = rough.GetPixels32();
        for (int i = 0; i < pixels.Length; i++)
        {
            byte smooth = (byte)(255 - pixels[i].r);
            pixels[i] = new Color32((byte)Mathf.RoundToInt(metallic * 255f), 0, 0, smooth);
        }

        var mask = new Texture2D(rough.width, rough.height, TextureFormat.RGBA32, false, true);
        mask.SetPixels32(pixels);
        File.WriteAllBytes(maskPath, mask.EncodeToPNG());
        Object.DestroyImmediate(rough);
        Object.DestroyImmediate(mask);
        AssetDatabase.ImportAsset(maskPath, ImportAssetOptions.ForceUpdate);
        var importer = AssetImporter.GetAtPath(maskPath) as TextureImporter;
        if (importer != null)
        {
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.anisoLevel = 8;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);
    }

    /// <summary>建立（或更新）一個貼圖材質。smoothness 是遮罩的倍率；tint 用來把整體壓暗 / 調色，配合陰暗的氣氛。</summary>
    private static Material TexMat(string name, string id, Color tint, float smoothness, float metallic)
    {
        string dir = TextureRoot + "/" + id;
        ConfigureImport(dir + "/" + id + "_diff.jpg", false, true);
        ConfigureImport(dir + "/" + id + "_nor.jpg", true, false);
        ConfigureImport(dir + "/" + id + "_ao.jpg", false, false);
        var diffuse = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/" + id + "_diff.jpg");
        var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/" + id + "_nor.jpg");
        var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/" + id + "_ao.jpg");
        var mask = BuildMask(id, metallic);

        var mat = Mat(name, tint, smoothness, metallic);
        mat.SetTexture("_BaseMap", diffuse);
        mat.SetTexture("_BumpMap", normal);
        mat.SetFloat("_BumpScale", 1f);
        mat.SetTexture("_OcclusionMap", ao);
        mat.SetFloat("_OcclusionStrength", 1f);
        mat.SetTexture("_MetallicGlossMap", mask);
        mat.EnableKeyword("_NORMALMAP");
        mat.EnableKeyword("_OCCLUSIONMAP");
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void CreateTexturedMaterials()
    {
        // 牆 / 天花板：中世紀大石塊（偏黃的原色用冷色調壓成灰藍，和其他場景的冷色石材一致）。
        // 地板：灰色鵝卵石。門框 / 柱基 / 飾條：風化的大塊砂岩。
        stone = TexMat("CastleStone", "medieval_blocks_03", new Color(.72f, .78f, .95f), 1f, 0);
        floorMat = TexMat("CastleFloor", "cobblestone_floor_05", new Color(.7f, .74f, .85f), 1f, 0);
        trim = TexMat("CastleTrim", "large_sandstone_blocks_01", new Color(.7f, .74f, .88f), 1f, 0);
        wood = TexMat("CastleWood", "dark_planks", new Color(.85f, .8f, .78f), 1f, 0);
        doorMat = TexMat("CastleDoor", "dark_paneled_wood", new Color(.8f, .74f, .7f), 1f, 0);
        // 生鏽的黑鐵：火盆、鐵桶、鐵欄、雕像、吊燈環（仍是金屬，金屬度由遮罩決定）。
        // 金屬度不要太高：場景沒有環境反射，金屬度高的面在暗處會變成全黑。
        darkSteel = TexMat("CastleDarkSteel", "rusty_metal_02", new Color(.6f, .66f, .8f), 1f, .3f);
        barrelMat = TexMat("CastleBarrel", "rusty_metal_02", new Color(.7f, .74f, .88f), 1f, .3f);
        carpetMat = TexMat("CastleCarpet", "dirty_carpet", new Color(.95f, .45f, .45f), 1f, 0);
    }

    private static Material carpetMat;

    // ------------------------------------------------------------------ tiled cube mesh

    /// <summary>
    /// 單位方塊（-0.5~0.5）的網格，UV 以公尺計（每 tile 公尺一張貼圖）。
    /// worldUV：軸向對齊、沒有旋轉的方塊用世界座標當 UV，紋路跨物件連續；否則用物件本身座標再加一點偏移，避免每個方塊都長一樣。
    /// </summary>
    private static Mesh TiledCube(Vector3 center, Vector3 size, bool worldUV, float tile)
    {
        var vertices = new List<Vector3>(24);
        var normals = new List<Vector3>(24);
        var uvs = new List<Vector2>(24);
        var triangles = new List<int>(36);
        Vector3[] faces = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        Vector3 offset = worldUV ? center : new Vector3(center.x * .37f, center.y * .53f, center.z * .71f);
        foreach (var n in faces)
        {
            Vector3 v = Mathf.Abs(n.y) > .5f ? Vector3.forward : Vector3.up;
            Vector3 u = Vector3.Cross(n, v);
            int start = vertices.Count;
            // 順序：左下、左上、右上、右下（從外面看是順時針）。
            int[,] corners = { { -1, -1 }, { -1, 1 }, { 1, 1 }, { 1, -1 } };
            for (int c = 0; c < 4; c++)
            {
                Vector3 p = n * .5f + u * (corners[c, 0] * .5f) + v * (corners[c, 1] * .5f);
                Vector3 w = Vector3.Scale(p, size) + offset;
                vertices.Add(p);
                normals.Add(n);
                uvs.Add(new Vector2(Vector3.Dot(w, u), Vector3.Dot(w, v)) / tile);
            }

            triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }

        var mesh = new Mesh { name = "Tiled Cube" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }

    /// <summary>如果這個材質有貼圖，就把方塊換成公尺 UV 的網格（center / size 是世界座標與縮放）。</summary>
    private static void ApplyTiledUV(GameObject go, Material material, Vector3 center, Vector3 size, bool axisAligned)
    {
        float tile = TileOf(material);
        var filter = go.GetComponent<MeshFilter>();
        if (tile <= 0 || !filter)
        {
            return;
        }

        filter.sharedMesh = TiledCube(center, size, axisAligned, tile);
    }

    /// <summary>
    /// 圓柱（大圓盤地板 / 天花板）：上下兩個圓面用世界座標的 XZ 當 UV（貼圖密度固定），側面依圓周與高度（公尺）換算。
    /// </summary>
    private static Mesh TiledCylinder(Mesh source, Transform t, float tile)
    {
        var mesh = Object.Instantiate(source);
        mesh.name = "Tiled Cylinder";
        var vertices = mesh.vertices;
        var normals = mesh.normals;
        var uvs = mesh.uv;
        Vector3 scale = t.lossyScale;
        float circumference = Mathf.PI * (Mathf.Abs(scale.x) + Mathf.Abs(scale.z)) * .5f;
        float height = Mathf.Abs(scale.y) * 2f;
        for (int i = 0; i < vertices.Length; i++)
        {
            if (Mathf.Abs(normals[i].y) > .9f)
            {
                Vector3 w = t.TransformPoint(vertices[i]);
                uvs[i] = new Vector2(w.x, w.z) / tile;
            }
            else
            {
                uvs[i] = new Vector2(uvs[i].x * circumference, uvs[i].y * height) / tile;
            }
        }

        mesh.uv = uvs;
        mesh.RecalculateTangents();
        return mesh;
    }

    // ------------------------------------------------------------------ re-tile any open scene (e.g. BossArena)

    [MenuItem("Castle/Retile Cubes In Open Scene")]
    public static void RetileOpenScene()
    {
        int count = 0;
        foreach (var filter in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var renderer = filter.GetComponent<MeshRenderer>();
            if (!renderer || !filter.sharedMesh)
            {
                continue;
            }

            float tile = TileOf(renderer.sharedMaterial);
            if (tile <= 0)
            {
                continue;
            }

            if (filter.sharedMesh.name == "Cylinder")
            {
                filter.sharedMesh = TiledCylinder(filter.sharedMesh, filter.transform, tile);
                count++;
                continue;
            }

            if (filter.sharedMesh.name != "Cube")
            {
                continue;
            }

            var t = filter.transform;
            // 沒有旋轉的方塊用世界座標 UV（跨物件連續）；有旋轉的用物件本身座標。
            bool aligned = Quaternion.Angle(t.rotation, Quaternion.identity) < .01f;
            Vector3 size = t.lossyScale;
            filter.sharedMesh = TiledCube(t.position, new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)),
                aligned, tile);
            count++;
        }

        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Retiled " + count + " cubes in " + scene.name);
    }
}
