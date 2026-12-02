using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Pacote de biscoito (bolacha recheada) feito aqui, estilo PSX: corpo estofado, pontas seladas com
/// serrilha e rótulo em pixel art ("BISCOITO", bolachas desenhadas). Antes o biscoito usava uma peça
/// do mercadinho que era uma fileira inteira de salgadinhos (tira comprida com colisor enorme).
/// Comando "biscoito": cria os assets e troca o modelo dos biscoitos da cena ABERTA (não salva:
/// quem estiver mexendo nas casas salva quando quiser).
/// </summary>
public static class PacoteDeBiscoito
{
    public const string Pasta = "Assets/CalebeAssets3D/Biscoito";
    public const string Prefab = "Assets/Resources/Itens/Pacote de Biscoito.prefab";
    private const float Comp = 0.19f, Larg = 0.062f, Alt = 0.036f, Aba = 0.016f;

    public static void Rodar(StringBuilder log)
    {
        var (malha, mat) = CriarAssets(log);
        int n = 0;
        foreach (var item in Object.FindObjectsByType<ItemColetavel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (item.ItemId != "biscoito") continue;
            var mf = item.GetComponent<MeshFilter>();
            var mr = item.GetComponent<MeshRenderer>();
            if (mf == null || mr == null) { log.AppendLine($"  {item.name}: sem malha no próprio objeto, pulado"); continue; }
            var antes = mr.bounds;
            Undo.RecordObjects(new Object[] { item.transform, mf, mr }, "Pacote de biscoito");
            mf.sharedMesh = malha;
            mr.sharedMaterials = new[] { mat };
            // só o giro em volta do Y (deitado na superfície) e o tamanho de verdade do pacote
            item.transform.rotation = Quaternion.Euler(0f, item.transform.eulerAngles.y, 0f);
            var pai = item.transform.parent;
            var s = pai != null ? pai.lossyScale : Vector3.one;
            item.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
            Physics.SyncTransforms();
            var depois = mr.bounds;
            item.transform.position += new Vector3(antes.center.x - depois.center.x, antes.min.y - depois.min.y, antes.center.z - depois.center.z);
            var bc = item.GetComponent<BoxCollider>();
            if (bc != null)
            {
                Undo.RecordObject(bc, "Pacote de biscoito");
                var b = malha.bounds;
                bc.center = b.center;
                bc.size = b.size + new Vector3(0.06f, 0.05f, 0.06f); // um pouco maior que o pacote, para o mouse achar
            }
            EditorUtility.SetDirty(item.gameObject);
            n++;
        }
        if (n > 0) EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        log.AppendLine($"biscoitos trocados na cena aberta: {n} (cena NÃO salva)");
    }

    /// <summary>Foto do prefab numa cena de prévia (não mexe na cena aberta). Comando "fotopacote".</summary>
    public static void Foto()
    {
        var ps = EditorSceneManager.NewPreviewScene();
        try
        {
            var pacote = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab), ps);
            pacote.transform.rotation = Quaternion.Euler(0f, 25f, 0f);
            var mfp = pacote.GetComponent<MeshFilter>().sharedMesh;
            var n0 = mfp.normals.Length > 0 ? mfp.normals[3] : Vector3.zero;
            var texInfo = pacote.GetComponent<MeshRenderer>().sharedMaterial.GetTexture("_BaseMap") as Texture2D;
            string caminhoTex = texInfo != null ? AssetDatabase.GetAssetPath(texInfo) : "-";
            var copiaPng = new Texture2D(2, 2); copiaPng.LoadImage(File.ReadAllBytes(Pasta + "/Rotulo Biscoito.png"));
            var infoTex = $"textura do material: {caminhoTex} {texInfo?.width}x{texInfo?.height} hash {texInfo?.imageContentsHash}; png no disco: pixel (32,30) = {copiaPng.GetPixel(32, 30)}, material {AssetDatabase.GetAssetPath(pacote.GetComponent<MeshRenderer>().sharedMaterial)}, ST {pacote.GetComponent<MeshRenderer>().sharedMaterial.GetVector("_BaseMap_ST")}";
            File.WriteAllText("Temp/TheRailway/fotopacote_info.txt", $"malha {mfp.name} {mfp.vertexCount} vértices, normal do topo (v3) {n0}, pos v3 {mfp.vertices[3]}, uv v3 {mfp.uv[3]}, textura {pacote.GetComponent<MeshRenderer>().sharedMaterial.GetTexture("_BaseMap")?.name} | " + infoTex);
            var chao = GameObject.CreatePrimitive(PrimitiveType.Plane);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(chao, ps);
            chao.transform.localScale = Vector3.one * 0.1f;
            chao.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scenes/Prologo/Madeira Velha.mat");
            var luz = new GameObject("luz").AddComponent<Light>();
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(luz.gameObject, ps);
            luz.type = LightType.Directional; luz.intensity = 1.3f; luz.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var camGo = new GameObject("cam");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo, ps);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = ps; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.2f, 0.2f, 0.22f);
            cam.fieldOfView = 30f; cam.nearClipPlane = 0.01f;
            foreach (var (nome, de) in new[] { ("pacote_cima", new Vector3(0.12f, 0.32f, -0.22f)), ("pacote_lado", new Vector3(0.3f, 0.08f, -0.06f)), ("pacote_reto", new Vector3(0.001f, 0.4f, -0.02f)) })
            {
                camGo.transform.position = de; camGo.transform.LookAt(new Vector3(0f, 0.018f, 0f));
                var rt = new RenderTexture(800, 500, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(800, 500, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 800, 500), 0, 0); tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes($"Temp/TheRailway/{nome}.png", tex.EncodeToPNG());
                cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(tex);
            }
        }
        finally { EditorSceneManager.ClosePreviewScene(ps); }
    }

    public static (Mesh, Material) CriarAssets(StringBuilder log)
    {
        if (!AssetDatabase.IsValidFolder(Pasta)) AssetDatabase.CreateFolder("Assets/CalebeAssets3D", "Biscoito");
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Itens")) AssetDatabase.CreateFolder("Assets/Resources", "Itens");

        // rótulo
        string png = Pasta + "/Rotulo Biscoito.png";
        File.WriteAllBytes(png, Rotulo().EncodeToPNG());
        AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(png);
        imp.filterMode = FilterMode.Point; imp.mipmapEnabled = false; imp.wrapMode = TextureWrapMode.Clamp;
        imp.SaveAndReimport();
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(png);

        string caminhoMat = Pasta + "/Pacote de Biscoito.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(caminhoMat);
        if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, caminhoMat); }
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Smoothness", 0.45f); // plástico
        EditorUtility.SetDirty(mat);

        string caminhoMalha = Pasta + "/Pacote de Biscoito.asset";
        var nova = Malha();
        var malha = AssetDatabase.LoadAssetAtPath<Mesh>(caminhoMalha);
        if (malha == null) { malha = nova; AssetDatabase.CreateAsset(malha, caminhoMalha); }
        else
        {
            // reescreve no próprio objeto (CopySerialized não manda de novo para a placa de vídeo:
            // a cena continuava desenhando a malha velha); mantém o asset e as referências da cena
            malha.Clear();
            malha.SetVertices(nova.vertices);
            malha.SetUVs(0, nova.uv);
            malha.SetTriangles(nova.triangles, 0);
            malha.SetNormals(nova.normals);
            malha.RecalculateBounds();
            malha.UploadMeshData(false);
            EditorUtility.SetDirty(malha);
            Object.DestroyImmediate(nova);
        }

        // prefab (o biscoito largado no chão usa ele)
        var go = new GameObject("Pacote de Biscoito");
        go.AddComponent<MeshFilter>().sharedMesh = malha;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        PrefabUtility.SaveAsPrefabAsset(go, Prefab);
        Object.DestroyImmediate(go);
        AssetDatabase.SaveAssets();
        log.AppendLine($"pacote: {malha.vertexCount} vértices, {malha.bounds.size.x:0.000} x {malha.bounds.size.y:0.000} x {malha.bounds.size.z:0.000} m");
        return (malha, mat);
    }

    // ------------------------------------------------------------ malha

    // corpo: anel de 12 lados (seção estofada, mais larga que alta) ao longo do X; as pontas afinam até a
    // aba selada (achatada), com a borda serrilhada. UV: u = volta, v = comprimento (o rótulo enrola o pacote)
    private static Mesh Malha()
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        var normalFixa = new Dictionary<int, Vector3>(); // abas: normal para cima (face de cima) ou para baixo
        const int lados = 12;
        // anéis ao longo do comprimento: (x, quanto da seção cheia, v no rótulo)
        var aneis = new (float x, float cheio, float vv)[]
        {
            (-Comp / 2f, 0.05f, 0.04f), (-Comp / 2f + 0.012f, 0.82f, 0.1f), (-Comp / 2f + 0.03f, 1f, 0.2f),
            (Comp / 2f - 0.03f, 1f, 0.8f), (Comp / 2f - 0.012f, 0.82f, 0.9f), (Comp / 2f, 0.05f, 0.96f),
        };
        for (int a = 0; a < aneis.Length; a++)
        {
            var (x, cheio, vv) = aneis[a];
            for (int i = 0; i <= lados; i++)
            {
                float ang = i / (float)lados * Mathf.PI * 2f;
                // seção "almofada": quase retangular com cantos redondos
                float cy = Mathf.Sin(ang), cz = Mathf.Cos(ang);
                float y = Mathf.Sign(cy) * Mathf.Pow(Mathf.Abs(cy), 0.6f) * Alt / 2f;
                float z = Mathf.Sign(cz) * Mathf.Pow(Mathf.Abs(cz), 0.45f) * Larg / 2f;
                // perto da ponta a altura fecha mais rápido que a largura (o plástico achata na solda)
                v.Add(new Vector3(x, y * cheio + Alt / 2f, z * Mathf.Lerp(0.9f, 1f, cheio)));
                uv.Add(new Vector2(i / (float)lados, vv));
            }
        }
        for (int a = 0; a < aneis.Length - 1; a++)
            for (int i = 0; i < lados; i++)
            {
                int p = a * (lados + 1) + i, q = p + lados + 1;
                tri.AddRange(new[] { p, q, p + 1, q, q + 1, p + 1 }); // virado para fora
            }
        // abas seladas com serrilha nas duas pontas (faixa prateada do rótulo: v perto de 0)
        foreach (float lado in new[] { -1f, 1f })
        {
            float x0 = lado * Comp / 2f, x1 = lado * (Comp / 2f + Aba);
            int dentes = 7;
            // duas faces com vértices separados (com os mesmos vértices a normal se anula e a aba fica preta)
            foreach (float face in new[] { 1f, -1f })
            {
                int b = v.Count;
                float y = Alt / 2f + face * 0.0006f;
                for (int i = 0; i <= dentes * 2; i++)
                {
                    float z = Mathf.Lerp(-Larg * 0.47f, Larg * 0.47f, i / (float)(dentes * 2));
                    float xr = i % 2 == 0 ? x1 : x1 - lado * 0.004f;
                    v.Add(new Vector3(x0, y, z)); uv.Add(new Vector2(0.1f + 0.8f * i / (dentes * 2f), 0.005f));
                    v.Add(new Vector3(xr, y, z)); uv.Add(new Vector2(0.1f + 0.8f * i / (dentes * 2f), 0.02f));
                }
                for (int i = 0; i < dentes * 2; i++)
                {
                    int p = b + i * 2, q = p + 2;
                    // as duas ordens (aparece de qualquer lado); a luz vem da normal fixa da face
                    tri.AddRange(new[] { p, q, p + 1, p + 1, q, q + 1 });
                    tri.AddRange(new[] { p, p + 1, q, p + 1, q + 1, q });
                }
                for (int k = b; k < v.Count; k++) normalFixa[k] = face > 0f ? Vector3.up : Vector3.down;
            }
        }
        var m = new Mesh { name = "Pacote de Biscoito" };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        var ns = m.normals;
        foreach (var kv in normalFixa) ns[kv.Key] = kv.Value;
        m.normals = ns;
        return m;
    }

    // ------------------------------------------------------------ rótulo (pixel art, 128 x 64)

    private static readonly Dictionary<char, string[]> Fonte = new Dictionary<char, string[]>
    {
        ['B'] = new[] { "1110", "1001", "1001", "1110", "1001", "1001", "1110" },
        ['I'] = new[] { "111", "010", "010", "010", "010", "010", "111" },
        ['S'] = new[] { "0111", "1000", "1000", "0110", "0001", "0001", "1110" },
        ['C'] = new[] { "0111", "1000", "1000", "1000", "1000", "1000", "0111" },
        ['O'] = new[] { "0110", "1001", "1001", "1001", "1001", "1001", "0110" },
        ['T'] = new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" },
        ['R'] = new[] { "1110", "1001", "1001", "1110", "1010", "1001", "1001" },
        ['E'] = new[] { "1111", "1000", "1000", "1110", "1000", "1000", "1111" },
        ['H'] = new[] { "1001", "1001", "1001", "1111", "1001", "1001", "1001" },
        ['A'] = new[] { "0110", "1001", "1001", "1111", "1001", "1001", "1001" },
        ['D'] = new[] { "1110", "1001", "1001", "1001", "1001", "1001", "1110" },
        ['L'] = new[] { "1000", "1000", "1000", "1000", "1000", "1000", "1111" },
        [' '] = new[] { "00", "00", "00", "00", "00", "00", "00" },
    };

    private static Texture2D Rotulo()
    {
        const int W = 128, H = 64;
        var t = new Texture2D(W, H, TextureFormat.RGBA32, false);
        var vermelho = new Color(0.72f, 0.1f, 0.08f);
        var vermelhoEsc = new Color(0.52f, 0.06f, 0.05f);
        var amarelo = new Color(0.98f, 0.8f, 0.18f);
        var marrom = new Color(0.33f, 0.18f, 0.08f);
        var recheio = new Color(0.95f, 0.92f, 0.85f);
        var prata = new Color(0.72f, 0.72f, 0.75f);
        var rnd = new System.Random(3);
        // u (x da textura) = volta do pacote; v (y) = comprimento. A frente do pacote é o meio do u.
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color c = (x / 4 + y / 4) % 2 == 0 ? vermelho : Color.Lerp(vermelho, vermelhoEsc, 0.35f);
                if (y < 4 || y > H - 5) c = prata * (0.9f + 0.1f * (float)rnd.NextDouble()); // solda prateada
                t.SetPixel(x, y, c);
            }
        // o topo do pacote é u = 0,25 (x = 32): faixa amarela de ponta a ponta em cima
        for (int y = 5; y < H - 5; y++)
            for (int x = 14; x < 51; x++)
                t.SetPixel(x, y, (x == 14 || x == 50) ? vermelhoEsc : amarelo);
        // duas bolachas recheadas desenhadas perto de uma ponta
        Bolacha(t, 27, 54, 5, marrom, recheio);
        Bolacha(t, 37, 52, 6, marrom, recheio);
        // nome, deitado ao longo do comprimento (o pacote é comprido); termina antes das bolachas
        Escrever(t, "BISCOITO", 34, 4, marrom, true);
        Escrever(t, "RECHEADO", 22, 4, vermelhoEsc, true);
        t.Apply();
        return t;
    }

    private static void Bolacha(Texture2D t, int cx, int cy, int r, Color massa, Color recheio)
    {
        for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
            {
                float d = Mathf.Sqrt(x * x + y * y);
                if (d > r) continue;
                Color c = d > r - 1.5f ? massa * 0.7f : Mathf.Abs(y) < 2 ? recheio : massa;
                if (Mathf.Abs(y) >= 2 && (x + y * 3) % 5 == 0 && d < r - 2) c = massa * 0.8f; // furinhos
                t.SetPixel(cx + x, cy + y, c);
            }
    }

    // texto em pixel 5x7; "deitado": as letras seguem o v (comprimento), giradas 90°
    private static void Escrever(Texture2D t, string texto, int u0, int v0, Color cor, bool deitado)
    {
        int pos = v0;
        foreach (char ch in texto)
        {
            if (!Fonte.TryGetValue(ch, out var g)) continue;
            int largura = g[0].Length;
            for (int linha = 0; linha < 7; linha++)
                for (int col = 0; col < largura; col++)
                {
                    if (g[linha][col] != '1') continue;
                    if (deitado) t.SetPixel(u0 + (6 - linha), pos + (largura - 1 - col), cor); // sem espelhar na volta do pacote
                    else t.SetPixel(pos + col, v0 + (6 - linha), cor);
                }
            pos += largura + 1;
        }
    }
}
