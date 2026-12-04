using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Ícones dos itens para a mochila (estilo Project Zomboid): fotografa o modelo 3D de cada item numa cena
/// de prévia, do tamanho que ele ocupa na grade (largura x altura), e reduz para pixel art com contorno.
/// Salva em Assets/Resources/Icones/{id}.png (o jogo carrega por Resources.Load). Usa a cena aberta só
/// para ler os modelos do kit (não mexe nela). Comando "icones". Relatório: Temp/TheRailway/icones.txt.
/// </summary>
public static class IconesDosItens
{
    public const string Pasta = "Assets/Resources/Icones";
    private const int PorCelula = 40;     // pixels por célula no ícone final
    private const int Super = 6;          // renderiza 6x maior e reduz (bordas limpas)

    public static void Rodar(StringBuilder log)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(Pasta)) AssetDatabase.CreateFolder("Assets/Resources", "Icones");

        var naCena = Object.FindObjectsByType<ItemColetavel>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(i => i.GetComponentInChildren<MeshFilter>(true) != null)
            .GroupBy(i => i.ItemId).ToDictionary(g => g.Key, g => g.First());

        var ids = Itens.Todos.Select(i => i.id).Concat(new[] { "_bolsos" }).ToList();
        foreach (var id in ids)
        {
            var info = Itens.Get(id);
            int l = Mathf.Max(1, info.largura), a = Mathf.Max(1, info.altura);
            if (id == "carvao" || id == "mochila" || id == "_bolsos") { l = 2; a = 2; }
            var ps = EditorSceneManager.NewPreviewScene();
            try
            {
                var modelo = Montar(id, naCena, ps, out string fonte);
                if (modelo == null) { log.AppendLine($"  {id}: SEM MODELO"); continue; }
                var tex = Fotografar(modelo, ps, l, a, id);
                string png = $"{Pasta}/{id}.png";
                File.WriteAllBytes(png, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceUpdate);
                var imp = (TextureImporter)AssetImporter.GetAtPath(png);
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.filterMode = FilterMode.Point;
                imp.mipmapEnabled = false;
                imp.alphaIsTransparency = true;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
                log.AppendLine($"  {id}: {l}x{a} de {fonte}");
            }
            finally { EditorSceneManager.ClosePreviewScene(ps); }
        }
        AssetDatabase.Refresh();
    }

    // ------------------------------------------------------------------ modelos

    private static GameObject Montar(string id, Dictionary<string, ItemColetavel> naCena, UnityEngine.SceneManagement.Scene ps, out string fonte)
    {
        fonte = "";
        GameObject src = null;
        Color? tinta = null;
        switch (id)
        {
            case "faca": src = AssetsCalebe.Prefab("Faca"); break;
            case "machado": src = AssetsCalebe.Prefab("Machado"); break;
            case "rifle": src = AssetsCalebe.Prefab("Rifle"); break;
            case "lanterna": src = AssetsCalebe.Prefab("Lanterna Velha"); break;
            case "mascara": src = AssetDatabase.LoadAssetAtPath<GameObject>(MascaraBuilder.Prefab); break;
            case "_bolsos": src = AssetsCalebe.Prefab("Papelao"); break;
            case "biscoito": src = Resources.Load<GameObject>("Itens/Pacote de Biscoito"); break;
            case "carne_crua": src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/RawMeat.prefab"); break;
            case "carne_passada": src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/GrilledMeat.prefab"); break;
            case "carne_mal": src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/RawMeat.prefab"); tinta = new Color(0.78f, 0.5f, 0.38f); break;
            case "carne_queimada": src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/GrilledMeat.prefab"); tinta = new Color(0.22f, 0.18f, 0.16f); break;
            case "carvao":
            {
                var malha = AssetDatabase.LoadAssetAtPath<Mesh>(AssetsCalebe.MalhaCarvaoCaminho);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetsCalebe.PastaPrefabs + "/Materiais/Carvao Escaneado.mat");
                if (malha == null) return null;
                var raiz = new GameObject("carvao");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(raiz, ps);
                for (int k = 0; k < 3; k++)
                {
                    var p = new GameObject("pedra " + k);
                    p.transform.SetParent(raiz.transform, false);
                    p.transform.localPosition = new Vector3(k * 0.07f - 0.07f, k == 1 ? 0.05f : 0f, k == 1 ? 0.03f : 0f);
                    p.transform.localRotation = Quaternion.Euler(k * 40f, k * 70f, k * 25f);
                    p.transform.localScale = Vector3.one * (k == 1 ? 0.9f : 1f);
                    p.AddComponent<MeshFilter>().sharedMesh = malha;
                    p.AddComponent<MeshRenderer>().sharedMaterial = mat;
                }
                fonte = "pedras de carvão";
                return raiz;
            }
            case "galho": fonte = "galho feito aqui"; return Galho(ps);
            default:
            {
                string kit = id switch
                {
                    "lata_feijao" => "Can", "agua" => "Water", "soda" => "Can_Soda", "fosforos" => "match",
                    "municao" => "Ammunition", "pilha" => "Battery", _ => null,
                };
                var t = kit != null ? ModelosDoKit.Achar(kit) : null;
                if (t != null) { src = t.gameObject; break; }
                if (naCena.TryGetValue(id, out var it)) src = it.gameObject;
                break;
            }
        }
        if (src == null) return null;
        fonte = src.name;
        return SoMalhas(src, ps, tinta);
    }

    // cópia só das malhas, com a rotação e a escala de mundo de cada uma
    private static GameObject SoMalhas(GameObject src, UnityEngine.SceneManagement.Scene ps, Color? tinta)
    {
        var raiz = new GameObject("modelo");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(raiz, ps);
        var inv = Matrix4x4.TRS(src.transform.position, Quaternion.identity, Vector3.one).inverse;
        foreach (var mf in src.GetComponentsInChildren<MeshFilter>(true))
        {
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || mf.sharedMesh == null) continue;
            var p = new GameObject(mf.name);
            p.transform.SetParent(raiz.transform, false);
            p.transform.localPosition = inv.MultiplyPoint3x4(mf.transform.position);
            p.transform.localRotation = mf.transform.rotation;
            p.transform.localScale = mf.transform.lossyScale;
            p.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            var r = p.AddComponent<MeshRenderer>();
            var mats = mr.sharedMaterials.Where(m => m != null && !m.shader.name.Contains("Outline")).ToArray();
            if (tinta != null)
                mats = mats.Select(m => { var c = new Material(m); if (c.HasProperty("_BaseColor")) c.SetColor("_BaseColor", c.GetColor("_BaseColor") * tinta.Value); if (c.HasProperty("_Color")) c.SetColor("_Color", c.GetColor("_Color") * tinta.Value); return c; }).ToArray();
            r.sharedMaterials = mats;
        }
        foreach (var smr in src.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.sharedMesh == null) continue;
            var p = new GameObject(smr.name);
            p.transform.SetParent(raiz.transform, false);
            p.transform.localPosition = inv.MultiplyPoint3x4(smr.transform.position);
            p.transform.localRotation = smr.transform.rotation;
            p.transform.localScale = smr.transform.lossyScale;
            p.AddComponent<MeshFilter>().sharedMesh = smr.sharedMesh;
            p.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
        }
        return raiz;
    }

    private static GameObject Galho(UnityEngine.SceneManagement.Scene ps)
    {
        var raiz = new GameObject("galho");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(raiz, ps);
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", new Color(0.36f, 0.24f, 0.14f));
        mat.SetFloat("_Smoothness", 0.05f);
        void Pau(Vector3 pos, Vector3 rot, Vector3 esc)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(c.GetComponent<Collider>());
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(c, ps);
            c.transform.SetParent(raiz.transform, false);
            c.transform.localPosition = pos; c.transform.localRotation = Quaternion.Euler(rot); c.transform.localScale = esc;
            c.GetComponent<Renderer>().sharedMaterial = mat;
        }
        Pau(Vector3.zero, new Vector3(0f, 0f, 90f), new Vector3(0.045f, 0.3f, 0.045f));
        Pau(new Vector3(0.08f, 0f, 0.05f), new Vector3(0f, 35f, 90f), new Vector3(0.025f, 0.1f, 0.025f));
        Pau(new Vector3(-0.12f, 0f, -0.03f), new Vector3(0f, -30f, 90f), new Vector3(0.02f, 0.07f, 0.02f));
        return raiz;
    }

    // ------------------------------------------------------------------ foto

    private static Color[] Render(Camera cam, int w, int h, Color fundo)
    {
        cam.backgroundColor = fundo;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
        RenderTexture.active = null;
        cam.targetTexture = null; rt.Release();
        var px = t.GetPixels();
        Object.DestroyImmediate(t);
        return px;
    }

    private static Texture2D Fotografar(GameObject modelo, UnityEngine.SceneManagement.Scene ps, int l, int a, string id)
    {
        var rends = modelo.GetComponentsInChildren<Renderer>();
        var pts = new List<Vector3>();
        foreach (var mf in modelo.GetComponentsInChildren<MeshFilter>())
            foreach (var v in mf.sharedMesh.vertices) pts.Add(mf.transform.TransformPoint(v));
        var b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds);
        float horiz = Mathf.Max(b.size.x, b.size.z);
        bool deitado = b.size.y < horiz * 0.55f;
        bool largo = l > a, alto = a > l;

        // deitado (armas, carne, lanterna): visto quase de cima, comprido ao longo do ícone
        // em pé (latas, garrafa, mochila): três quartos
        float pitch = deitado ? 62f : 22f;
        float yawCam = deitado ? 0f : -32f;
        if (deitado && (largo || alto))
        {
            // eixo principal no chão (XZ): gira o modelo para ele ficar na horizontal (largo) ou na vertical (alto)
            Vector3 media = Vector3.zero; foreach (var p in pts) media += p; media /= Mathf.Max(1, pts.Count);
            float xx = 0f, zz = 0f, xz = 0f;
            foreach (var p in pts) { float dx = p.x - media.x, dz = p.z - media.z; xx += dx * dx; zz += dz * dz; xz += dx * dz; }
            float ang = 0.5f * Mathf.Atan2(2f * xz, xx - zz) * Mathf.Rad2Deg; // ângulo do eixo principal a partir de +X
            float giro = ang + (alto ? -90f : 0f);
            modelo.transform.rotation = Quaternion.Euler(0f, giro, 0f) * modelo.transform.rotation;
            if (alto) pitch = 80f; // de cima: o comprido fica em pé na tela
        }
        else if (!deitado && largo)
        {
            // em pé mas o ícone é largo: deita de lado
            modelo.transform.rotation = Quaternion.Euler(0f, 0f, 90f) * modelo.transform.rotation;
        }
        // de novo, com o modelo girado
        pts.Clear();
        foreach (var mf in modelo.GetComponentsInChildren<MeshFilter>())
            foreach (var v in mf.sharedMesh.vertices) pts.Add(mf.transform.TransformPoint(v));

        var camGo = new GameObject("cam");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo, ps);
        var cam = camGo.AddComponent<Camera>();
        cam.scene = ps;
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.allowMSAA = false;
        camGo.transform.rotation = Quaternion.Euler(pitch, yawCam, 0f);

        // enquadra pelos vértices no espaço da câmera
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        var w2c = camGo.transform.worldToLocalMatrix;
        foreach (var p in pts)
        {
            var c = w2c.MultiplyPoint3x4(p);
            minX = Mathf.Min(minX, c.x); maxX = Mathf.Max(maxX, c.x);
            minY = Mathf.Min(minY, c.y); maxY = Mathf.Max(maxY, c.y);
            minZ = Mathf.Min(minZ, c.z); maxZ = Mathf.Max(maxZ, c.z);
        }
        float aspecto = l / (float)a;
        float w = (maxX - minX) * 1.12f, h = (maxY - minY) * 1.12f;
        cam.orthographicSize = Mathf.Max(h * 0.5f, w * 0.5f / aspecto);
        Vector3 centro = camGo.transform.TransformPoint(new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, minZ - 1f));
        camGo.transform.position = centro;
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = (maxZ - minZ) + 2f;

        // luz: principal quente de cima/esquerda e um preenchimento frio
        var luz = new GameObject("luz").AddComponent<Light>();
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(luz.gameObject, ps);
        luz.type = LightType.Directional; luz.intensity = 1.35f; luz.color = new Color(1f, 0.95f, 0.86f);
        luz.transform.rotation = Quaternion.Euler(48f, -40f, 0f);
        var luz2 = new GameObject("luz2").AddComponent<Light>();
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(luz2.gameObject, ps);
        luz2.type = LightType.Directional; luz2.intensity = 0.55f; luz2.color = new Color(0.75f, 0.82f, 1f);
        luz2.transform.rotation = Quaternion.Euler(20f, 150f, 0f);

        int W = l * PorCelula, H = a * PorCelula;
        // duas fotos, fundo preto e fundo branco: a diferença dá a transparência certinha (sem borda de cor)
        var preto = Render(cam, W * Super, H * Super, Color.black);
        var branco = Render(cam, W * Super, H * Super, Color.white);
        var final = new Color[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color soma = Color.clear; float cobre = 0f;
                for (int sy = 0; sy < Super; sy++)
                    for (int sx = 0; sx < Super; sx++)
                    {
                        int i = (y * Super + sy) * W * Super + x * Super + sx;
                        Color cp = preto[i], cb = branco[i];
                        float alfa = Mathf.Clamp01(1f - ((cb.r - cp.r) + (cb.g - cp.g) + (cb.b - cp.b)) / 3f);
                        if (alfa < 0.5f) continue;
                        soma += new Color(cp.r / alfa, cp.g / alfa, cp.b / alfa); cobre += 1f;
                    }
                final[y * W + x] = cobre >= Super * Super * 0.45f ? new Color(soma.r / cobre, soma.g / cobre, soma.b / cobre, 1f) : Color.clear;
            }

        // realce: um pouco mais de contraste e saturação (fica legível pequeno) e contorno escuro de 1 pixel
        for (int i = 0; i < final.Length; i++)
        {
            if (final[i].a <= 0f) continue;
            Color.RGBToHSV(final[i], out float hh, out float ss, out float vv);
            var c = Color.HSVToRGB(hh, Mathf.Clamp01(ss * 1.15f), Mathf.Clamp01(Mathf.Pow(vv, 0.85f) * 1.08f));
            final[i] = new Color(c.r, c.g, c.b, 1f);
        }
        var contorno = (Color[])final.Clone();
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                if (final[y * W + x].a > 0f) continue;
                bool perto = false;
                for (int dy = -1; dy <= 1 && !perto; dy++)
                    for (int dx = -1; dx <= 1 && !perto; dx++)
                    {
                        if (Mathf.Abs(dx) + Mathf.Abs(dy) != 1) continue;
                        int nx = x + dx, ny = y + dy;
                        if (nx >= 0 && ny >= 0 && nx < W && ny < H && final[ny * W + nx].a > 0f) perto = true;
                    }
                if (perto) contorno[y * W + x] = new Color(0.06f, 0.05f, 0.04f, 0.95f);
            }
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.SetPixels(contorno); tex.Apply();
        return tex;
    }
}
