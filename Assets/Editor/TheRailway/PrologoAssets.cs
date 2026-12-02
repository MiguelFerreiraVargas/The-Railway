using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = System.Random;

/// <summary>
/// Assets melhores do prólogo, feitos aqui mesmo (malhas geradas, estilo PSX): balde de zinco, volante da
/// válvula com raios, regulador com quadrante e alavanca de verdade, porta da fornalha com moldura e
/// dobradiças, chave inglesa, a alavanca solta, carvão menor e fosco num monte, jato de água com respingo
/// e névoa, e braços de primeira pessoa segurando o carvão. Comando "prologoassets" (mexe na cena salva).
/// </summary>
public static partial class PrologoBuilder
{
    private const string PastaMalhas = Folder + "/Malhas";

    public static void MelhorarAssets(StringBuilder output)
    {
        log = output;
        rng = new Random(77);
        mats.Clear();
        if (!AssetDatabase.IsValidFolder(PastaMalhas)) AssetDatabase.CreateFolder(Folder, "Malhas");
        var cena = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var ferrovia = GameObject.Find("Ferrovia Abandonada");
        if (ferrovia == null) { log.AppendLine("não achou a raiz"); return; }
        root = ferrovia.transform;

        Tentar("balde", MelhorarBalde);
        Tentar("volante", MelhorarVolante);
        Tentar("regulador", MelhorarRegulador);
        Tentar("fornalha", MelhorarFornalha);
        Tentar("chave inglesa", MelhorarChave);
        Tentar("alavanca solta", MelhorarAlavancaSolta);
        Tentar("carvão", MelhorarCarvao);
        Tentar("água", MelhorarAgua);
        Tentar("braços", BracosNoPrologo);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        log.AppendLine("cena salva");
    }

    private static void Tentar(string oque, System.Action acao)
    {
        try { acao(); log.AppendLine($"ok: {oque}"); }
        catch (System.Exception e) { log.AppendLine($"ERRO em {oque}: {e.Message}\n{e.StackTrace}"); }
    }

    // ============================================================ peças

    private static GameObject Peca(string nome, Transform pai, Mesh malha, Material m, Vector3 pos, Quaternion rot)
    {
        var go = new GameObject(nome);
        go.transform.SetParent(pai, false);
        go.transform.position = pos;
        go.transform.rotation = rot;
        go.AddComponent<MeshFilter>().sharedMesh = malha;
        go.AddComponent<MeshRenderer>().sharedMaterial = m;
        return go;
    }

    private static void LimparFilhos(Transform t, params string[] manter)
    {
        foreach (Transform c in t.Cast<Transform>().ToList())
            if (!manter.Contains(c.name)) Object.DestroyImmediate(c.gameObject);
    }

    private static Mesh Salvar(Mesh m, string nome)
    {
        m.name = nome;
        string caminho = $"{PastaMalhas}/{nome}.asset";
        var velha = AssetDatabase.LoadAssetAtPath<Mesh>(caminho);
        if (velha != null) { EditorUtility.CopySerialized(m, velha); return velha; }
        AssetDatabase.CreateAsset(m, caminho);
        return m;
    }

    /// <summary>Sólido de revolução em volta do Y: perfil (raio, altura); cada trecho do perfil tem quina viva.</summary>
    private static Mesh Torno(string nome, Vector2[] perfil, int lados)
    {
        var v = new List<Vector3>(); var tri = new List<int>(); var uv = new List<Vector2>();
        for (int s = 0; s < perfil.Length - 1; s++)
        {
            int baseI = v.Count;
            for (int i = 0; i <= lados; i++)
            {
                float a = i / (float)lados * Mathf.PI * 2f;
                float c = Mathf.Cos(a), sn = Mathf.Sin(a);
                v.Add(new Vector3(perfil[s].x * c, perfil[s].y, perfil[s].x * sn));
                v.Add(new Vector3(perfil[s + 1].x * c, perfil[s + 1].y, perfil[s + 1].x * sn));
                uv.Add(new Vector2(i / (float)lados, s / (float)perfil.Length));
                uv.Add(new Vector2(i / (float)lados, (s + 1) / (float)perfil.Length));
            }
            for (int i = 0; i < lados; i++)
            {
                int a0 = baseI + i * 2, a1 = a0 + 1, b0 = a0 + 2, b1 = a0 + 3;
                tri.AddRange(new[] { a0, a1, b0, b0, a1, b1 });
            }
        }
        var m = new Mesh();
        m.SetVertices(v); m.SetTriangles(tri, 0); m.SetUVs(0, uv);
        m.RecalculateNormals(); m.RecalculateBounds();
        return Salvar(m, nome);
    }

    /// <summary>Anel (ou arco) em volta do Z, no plano XY: raio grande R, tubo r, de ang0 a ang1 graus.</summary>
    private static Mesh Toro(string nome, float R, float r, int segU, int segV, float ang0 = 0f, float ang1 = 360f)
    {
        var v = new List<Vector3>(); var tri = new List<int>();
        for (int i = 0; i <= segU; i++)
        {
            float a = Mathf.Lerp(ang0, ang1, i / (float)segU) * Mathf.Deg2Rad;
            var centro = new Vector3(Mathf.Cos(a) * R, Mathf.Sin(a) * R, 0f);
            var fora = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            for (int j = 0; j <= segV; j++)
            {
                float b = j / (float)segV * Mathf.PI * 2f;
                v.Add(centro + fora * (Mathf.Cos(b) * r) + Vector3.forward * (Mathf.Sin(b) * r));
            }
        }
        for (int i = 0; i < segU; i++)
            for (int j = 0; j < segV; j++)
            {
                int a0 = i * (segV + 1) + j, a1 = a0 + 1, b0 = a0 + segV + 1, b1 = b0 + 1;
                tri.AddRange(new[] { a0, b0, a1, a1, b0, b1 });
            }
        var m = new Mesh();
        m.SetVertices(v); m.SetTriangles(tri, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return Salvar(m, nome);
    }

    private static Mesh Primitivo(PrimitiveType t)
    {
        var go = GameObject.CreatePrimitive(t);
        var m = go.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(go);
        return m;
    }

    private static GameObject Cilindro(string nome, Transform pai, Vector3 a, Vector3 b, float raio, Material m)
    {
        var go = Peca(nome, pai, Primitivo(PrimitiveType.Cylinder), m, (a + b) / 2f, Quaternion.FromToRotation(Vector3.up, (b - a).normalized));
        go.transform.localScale = Vector3.one;
        var s = go.transform.lossyScale; // pai pode ter escala
        go.transform.localScale = new Vector3(raio * 2f / s.x, (b - a).magnitude / 2f / s.y, raio * 2f / s.z);
        return go;
    }

    private static GameObject Caixa(string nome, Transform pai, Vector3 pos, Vector3 tam, Material m, Quaternion? rot = null)
    {
        var go = Peca(nome, pai, Primitivo(PrimitiveType.Cube), m, pos, rot ?? Quaternion.identity);
        var s = pai.lossyScale;
        go.transform.localScale = new Vector3(tam.x / s.x, tam.y / s.y, tam.z / s.z);
        return go;
    }

    private static GameObject Bola(string nome, Transform pai, Vector3 pos, float diam, Material m)
    {
        var go = Peca(nome, pai, Primitivo(PrimitiveType.Sphere), m, pos, Quaternion.identity);
        var s = pai.lossyScale;
        go.transform.localScale = new Vector3(diam / s.x, diam / s.y, diam / s.z);
        return go;
    }

    private static Material Zinco => Mat("Zinco Velho", new Color(0.46f, 0.47f, 0.46f), 0.32f, 0.75f);
    private static Material FerroEscuro => Mat("Ferro Escuro", new Color(0.09f, 0.085f, 0.08f), 0.25f, 0.8f);
    private static Material Latao => Mat("Latão", new Color(0.65f, 0.5f, 0.25f), 0.6f, 0.9f);
    private static Material MadeiraCabo => Mat("Madeira do Cabo", new Color(0.32f, 0.19f, 0.1f), 0.3f);
    private static Material Aco => Mat("Aço Velho", new Color(0.45f, 0.45f, 0.47f), 0.6f, 0.9f);

    // ============================================================ balde de zinco

    private static void MelhorarBalde()
    {
        var balde = root.Find("Caixa d'Agua/Balde");
        if (balde == null) throw new System.Exception("Balde não achado");
        LimparFilhos(balde);
        var pe = balde.position; pe.y = 0f;
        var perfil = new[]
        {
            new Vector2(0f, 0.005f), new Vector2(0.125f, 0.005f), new Vector2(0.13f, 0.02f),          // fundo
            new Vector2(0.15f, 0.16f), new Vector2(0.148f, 0.17f), new Vector2(0.163f, 0.30f),       // costado com um friso
            new Vector2(0.172f, 0.302f), new Vector2(0.174f, 0.315f), new Vector2(0.16f, 0.316f),     // borda enrolada
            new Vector2(0.153f, 0.30f), new Vector2(0.12f, 0.03f), new Vector2(0f, 0.03f),           // por dentro
        };
        var corpo = Peca("Corpo do Balde", balde, Torno("Balde Zinco", perfil, 18), Zinco, pe, Quaternion.Euler(0f, 20f, 0f));
        // alça de arame caída para um lado, presa em duas orelhas
        var alca = Peca("Alca", balde, Toro("Alca do Balde", 0.168f, 0.005f, 14, 5, 0f, 180f), FerroEscuro, pe + new Vector3(0f, 0.29f, 0f), Quaternion.Euler(0f, 20f, 0f) * Quaternion.Euler(-60f, 0f, 0f));
        foreach (float lado in new[] { -1f, 1f })
            Caixa("Orelha", balde, pe + Quaternion.Euler(0f, 20f, 0f) * new Vector3(lado * 0.166f, 0.29f, 0f), new Vector3(0.012f, 0.04f, 0.03f), Zinco, Quaternion.Euler(0f, 20f, 0f));
        // um resto de água suja no fundo
        var agua = Peca("Resto de Agua", balde, Primitivo(PrimitiveType.Cylinder), Mat("Agua Parada", new Color(0.12f, 0.15f, 0.14f, 1f), 0.92f), pe + Vector3.up * 0.05f, Quaternion.identity);
        agua.transform.localScale = new Vector3(0.25f, 0.002f, 0.25f);
        Object.DestroyImmediate(agua.GetComponent<Collider>());
    }

    // ============================================================ volante da válvula

    private static void MelhorarVolante()
    {
        var valvula = root.Find("Caixa d'Agua/Valvula");
        var vol = valvula != null ? valvula.Find("Volante") : null;
        if (vol == null) throw new System.Exception("Volante não achado");
        // o volante gira em volta do Z local: o eixo dele aponta para quem está na frente (lado do trilho)
        var centro = vol.position;
        vol.rotation = Quaternion.identity;
        vol.localScale = Vector3.one;
        foreach (var c in vol.GetComponents<Collider>()) Object.DestroyImmediate(c);
        LimparFilhos(vol);
        var vermelho = Mat("Volante Vermelho", new Color(0.45f, 0.08f, 0.06f), 0.4f, 0.5f);
        vol.GetComponent<MeshFilter>().sharedMesh = Toro("Aro do Volante", 0.28f, 0.028f, 20, 6);
        vol.GetComponent<MeshRenderer>().sharedMaterial = vermelho;
        Cilindro("Cubo", vol, centro + Vector3.back * 0.035f, centro + Vector3.forward * 0.035f, 0.045f, vermelho);
        for (int i = 0; i < 5; i++)
        {
            float a = i * 72f * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            Cilindro("Raio", vol, centro + dir * 0.04f, centro + dir * 0.26f, 0.014f, vermelho);
        }
        foreach (var velho in new[] { "Haste da Valvula", "Corpo da Valvula", "Cano da Valvula" })
            for (var v = valvula.Find(velho); v != null; v = valvula.Find(velho)) Object.DestroyImmediate(v.gameObject);
        // haste e corpo da válvula atrás do volante, até a perna da caixa-d'água
        Cilindro("Haste da Valvula", valvula, centro + Vector3.forward * 0.03f, centro + Vector3.forward * 0.3f, 0.02f, Aco);
        Cilindro("Corpo da Valvula", valvula, centro + Vector3.forward * 0.25f + Vector3.down * 0.0f, centro + Vector3.forward * 0.42f, 0.07f, FerroEscuro);
        Cilindro("Cano da Valvula", valvula, centro + Vector3.forward * 0.33f + Vector3.down * 1.3f, centro + Vector3.forward * 0.33f + Vector3.up * 0.9f, 0.05f, FerroEscuro);
    }

    // ============================================================ regulador na cabine

    private static void MelhorarRegulador()
    {
        var reg = Object.FindFirstObjectByType<Regulador>(FindObjectsInactive.Include);
        if (reg == null) throw new System.Exception("Regulador não achado");
        var t = reg.transform;
        var alavanca = t.Find("Alavanca Encaixada");
        var suporte = t.Find("Suporte do Regulador");
        if (suporte != null) Object.DestroyImmediate(suporte.gameObject);
        var velhoQuadrante = t.Find("Quadrante do Regulador");
        if (velhoQuadrante != null) Object.DestroyImmediate(velhoQuadrante.gameObject);

        // quadrante de latão com dentes, preso numa placa; o pivô fica embaixo
        var q = new GameObject("Quadrante do Regulador").transform;
        q.SetParent(t, false);
        Vector3 pivo = t.position + new Vector3(0f, -0.28f, -0.06f);
        Caixa("Placa", q, pivo + new Vector3(0f, 0.12f, 0.035f), new Vector3(0.42f, 0.36f, 0.02f), FerroEscuro);
        Peca("Arco", q, Toro("Arco do Quadrante", 0.3f, 0.016f, 16, 5, 55f, 125f), Latao, pivo, Quaternion.identity);
        for (int i = 0; i <= 7; i++)
        {
            float a = Mathf.Lerp(58f, 122f, i / 7f) * Mathf.Deg2Rad;
            var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            Caixa("Dente", q, pivo + d * 0.322f, new Vector3(0.012f, 0.03f, 0.024f), Latao, Quaternion.LookRotation(Vector3.forward, d));
        }
        Cilindro("Pivo", q, pivo + Vector3.back * 0.03f, pivo + Vector3.forward * 0.04f, 0.04f, Latao);

        // a alavanca (só aparece depois de encaixada): haste de latão, trava e punho de madeira
        if (alavanca == null) throw new System.Exception("Alavanca Encaixada não achada");
        alavanca.localScale = Vector3.one;
        alavanca.rotation = Quaternion.identity;
        foreach (var c in alavanca.GetComponents<Collider>()) Object.DestroyImmediate(c);
        var mf = alavanca.GetComponent<MeshFilter>(); if (mf != null) Object.DestroyImmediate(mf);
        var mr = alavanca.GetComponent<MeshRenderer>(); if (mr != null) Object.DestroyImmediate(mr);
        LimparFilhos(alavanca);
        alavanca.position = pivo;
        var dir = Quaternion.Euler(0f, 0f, -14f) * Vector3.up; // puxada um pouco para trás (parada)
        var ponta = pivo + dir * 0.46f + Vector3.back * 0.03f;
        Cilindro("Haste", alavanca, pivo + Vector3.back * 0.03f, ponta, 0.016f, Latao);
        Cilindro("Punho", alavanca, ponta - dir * 0.02f, ponta + dir * 0.13f, 0.024f, MadeiraCabo);
        Bola("Pomo", alavanca, ponta + dir * 0.14f, 0.05f, Latao);
        Caixa("Trava", alavanca, pivo + dir * 0.3f + Vector3.back * 0.03f, new Vector3(0.03f, 0.05f, 0.03f), Aco, Quaternion.LookRotation(Vector3.forward, dir));
    }

    // ============================================================ porta da fornalha

    private static void MelhorarFornalha()
    {
        var f = Object.FindFirstObjectByType<Fornalha>(FindObjectsInactive.Include);
        if (f == null) throw new System.Exception("Fornalha não achada");
        var t = f.transform;
        var velha = t.Find("Porta da Fornalha");
        if (velha != null) Object.DestroyImmediate(velha.gameObject);
        var velhaNova = t.Find("Porta Nova da Fornalha");
        if (velhaNova != null) Object.DestroyImmediate(velhaNova.gameObject);

        var p = new GameObject("Porta Nova da Fornalha").transform;
        p.SetParent(t, false);
        Vector3 c = t.position + new Vector3(0f, 0f, -0.06f);
        var ferro = Mat("Ferro Fornalha", new Color(0.12f, 0.11f, 0.1f), 0.4f, 0.7f);
        // moldura grossa
        Caixa("Moldura Cima", p, c + new Vector3(0f, 0.3f, 0f), new Vector3(0.76f, 0.08f, 0.09f), FerroEscuro);
        Caixa("Moldura Baixo", p, c + new Vector3(0f, -0.3f, 0f), new Vector3(0.76f, 0.08f, 0.09f), FerroEscuro);
        Caixa("Moldura Esq", p, c + new Vector3(-0.35f, 0f, 0f), new Vector3(0.08f, 0.6f, 0.09f), FerroEscuro);
        Caixa("Moldura Dir", p, c + new Vector3(0.35f, 0f, 0f), new Vector3(0.08f, 0.6f, 0.09f), FerroEscuro);
        // porta com respiros, trinco e dobradiças
        Caixa("Folha", p, c + new Vector3(0f, 0f, -0.03f), new Vector3(0.6f, 0.5f, 0.035f), ferro);
        for (int i = 0; i < 4; i++)
            Caixa("Respiro", p, c + new Vector3(-0.12f + i * 0.08f, 0.12f, -0.05f), new Vector3(0.035f, 0.12f, 0.01f), Mat("Fuligem", new Color(0.02f, 0.02f, 0.02f), 0f));
        Cilindro("Trinco", p, c + new Vector3(0.12f, -0.08f, -0.07f), c + new Vector3(0.27f, -0.08f, -0.07f), 0.014f, Aco);
        Caixa("Pegador", p, c + new Vector3(0.27f, -0.08f, -0.09f), new Vector3(0.03f, 0.08f, 0.03f), Aco);
        foreach (float y in new[] { 0.16f, -0.16f })
            Cilindro("Dobradica", p, c + new Vector3(-0.3f, y - 0.05f, -0.06f), c + new Vector3(-0.3f, y + 0.05f, -0.06f), 0.022f, FerroEscuro);
        foreach (var off in new[] { new Vector2(-0.33f, 0.28f), new Vector2(0f, 0.3f), new Vector2(0.33f, 0.28f), new Vector2(-0.33f, -0.28f), new Vector2(0f, -0.3f), new Vector2(0.33f, -0.28f) })
            Bola("Rebite", p, c + new Vector3(off.x, off.y, -0.05f), 0.025f, FerroEscuro);
    }

    // ============================================================ ferramentas soltas

    private static void MelhorarChave()
    {
        var chave = root.Find("Galpao de Carvao/Chave Inglesa");
        if (chave == null) throw new System.Exception("Chave Inglesa não achada");
        LimparFilhos(chave);
        var c = chave.position + Vector3.down * 0.03f;
        var g = Quaternion.Euler(0f, 25f, 0f);
        Caixa("Cabo", chave, c + g * new Vector3(-0.06f, 0f, 0f), new Vector3(0.24f, 0.016f, 0.035f), Aco, g);
        Caixa("Cabeca", chave, c + g * new Vector3(0.09f, 0f, 0f), new Vector3(0.07f, 0.022f, 0.06f), Aco, g);
        Caixa("Mandibula Fixa", chave, c + g * new Vector3(0.13f, 0f, 0.035f), new Vector3(0.025f, 0.022f, 0.05f), Aco, g);
        Caixa("Mandibula Movel", chave, c + g * new Vector3(0.13f, 0f, -0.03f), new Vector3(0.025f, 0.022f, 0.035f), Aco, g);
        Cilindro("Rosca", chave, c + g * new Vector3(0.085f, 0f, -0.04f), c + g * new Vector3(0.085f, 0f, -0.005f), 0.009f, FerroEscuro);
        Caixa("Furo", chave, c + g * new Vector3(-0.165f, 0.009f, 0f), new Vector3(0.025f, 0.002f, 0.014f), Mat("Fuligem", new Color(0.02f, 0.02f, 0.02f), 0f), g);
    }

    private static void MelhorarAlavancaSolta()
    {
        var alav = Object.FindObjectsByType<ItemColetavel>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(i => i.name == "Alavanca do Regulador");
        if (alav == null) throw new System.Exception("Alavanca do Regulador não achada");
        var t = alav.transform;
        LimparFilhos(t);
        var c = t.position + Vector3.down * 0.0f;
        var a = c + new Vector3(-0.28f, 0f, 0f); var b = c + new Vector3(0.18f, 0f, 0f);
        Cilindro("Haste", t, a, b, 0.016f, Latao);
        Cilindro("Punho", t, b, b + new Vector3(0.12f, 0f, 0f), 0.024f, MadeiraCabo);
        Bola("Pomo", t, b + new Vector3(0.13f, 0f, 0f), 0.05f, Latao);
        Caixa("Olhal", t, a + new Vector3(-0.02f, 0f, 0f), new Vector3(0.06f, 0.012f, 0.05f), Latao);
        Caixa("Trava", t, c + new Vector3(0.02f, 0.012f, 0f), new Vector3(0.05f, 0.03f, 0.03f), Aco);
    }

    // ============================================================ carvão

    private static void MelhorarCarvao()
    {
        // fosco e mais escuro: antes brilhava como saco plástico
        var mat = AssetsCalebe.MatCarvao;
        if (mat != null)
        {
            mat.SetFloat("_Smoothness", 0.22f);
            mat.SetColor("_BaseColor", new Color(0.5f, 0.5f, 0.53f));
            EditorUtility.SetDirty(mat);
        }
        var malha = AssetsCalebe.MalhaCarvao;
        var mc = Object.FindFirstObjectByType<MonteDeCarvao>(FindObjectsInactive.Include);
        if (mc == null || malha == null || mat == null) throw new System.Exception("monte, malha ou material do carvão não achado");
        var monte = mc.transform;
        foreach (Transform c in monte.Cast<Transform>().ToList()) Object.DestroyImmediate(c.gameObject);
        // um monte de verdade: muitas pedras pequenas, mais alto no meio
        Vector3 centro = monte.position;
        int n = 0;
        for (int i = 0; i < 170; i++)
        {
            // pontos dentro do volume do monte (mais alto no meio), não só na superfície
            float ang = R(0f, Mathf.PI * 2f), d = Mathf.Sqrt(R(0f, 1f));
            float x = Mathf.Cos(ang) * d * 1.0f, z = Mathf.Sin(ang) * d * 0.8f;
            float topo = 0.75f * (1f - d * d);
            float tam = R(0.12f, 0.26f);
            float h = Mathf.Max(tam * 0.3f, R(topo * 0.45f, topo));
            var p = new GameObject("Pedra");
            p.transform.SetParent(monte, false);
            p.transform.position = centro + new Vector3(x, Mathf.Max(tam * 0.35f, h), z);
            p.transform.rotation = Quaternion.Euler(R(0, 360), R(0, 360), R(0, 360));
            var s = monte.lossyScale;
            p.transform.localScale = new Vector3(tam / s.x, tam * R(0.7f, 1f) / s.y, tam / s.z);
            p.AddComponent<MeshFilter>().sharedMesh = malha;
            p.AddComponent<MeshRenderer>().sharedMaterial = mat;
            n++;
        }
        ColisorDoMonte(monte);
        // sem static batching: o contorno do item precisa ler a malha
        foreach (var tr in monte.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(tr.gameObject, 0);
        log.AppendLine($"  monte com {n} pedras");
    }

    // ============================================================ água

    private static Material MatAgua()
    {
        string caminhoTex = $"{PastaMalhas}/Gota.asset";
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(caminhoTex);
        if (tex == null)
        {
            tex = new Texture2D(32, 32, TextureFormat.RGBA32, false) { name = "Gota", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float dx = (x - 15.5f) / 15.5f, dy = (y - 15.5f) / 15.5f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            tex.Apply();
            AssetDatabase.CreateAsset(tex, caminhoTex);
        }
        string caminho = $"{Folder}/Agua Particula.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        if (m == null)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, caminho);
        }
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", new Color(0.78f, 0.86f, 0.92f, 0.55f));
        m.SetFloat("_Surface", 1f); // transparente
        m.SetFloat("_Blend", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    private static void MelhorarAgua()
    {
        var jato = root.Find("Caixa d'Agua/Jato de Agua");
        if (jato == null) throw new System.Exception("Jato de Agua não achado");
        var mat = MatAgua();
        LimparFilhos(jato);

        // jato: fio d'água esticado pela velocidade (não mais bolinhas)
        var ps = jato.GetComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.loop = true; main.playOnAwake = true; main.startLifetime = 1.4f; main.startSpeed = new ParticleSystem.MinMaxCurve(2.6f, 3.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.13f); main.gravityModifier = 1f;
        main.startColor = new Color(0.8f, 0.88f, 0.95f, 0.55f); main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 1500;
        var em = ps.emission; em.rateOverTime = 520f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 2.5f; sh.radius = 0.07f;
        var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.mode = ParticleSystemCollisionMode.Collision3D;
        col.dampen = 0.6f; col.bounce = 0.05f; col.lifetimeLoss = 1f; col.quality = ParticleSystemCollisionQuality.Medium; col.sendCollisionMessages = false;
        var rend = jato.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch; rend.lengthScale = 2.5f; rend.velocityScale = 0.06f;
        rend.sharedMaterial = mat;

        // respingos: nascem onde a água bate
        var resp = new GameObject("Respingo").AddComponent<ParticleSystem>();
        resp.transform.SetParent(jato, false);
        resp.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var rm = resp.main; rm.loop = false; rm.playOnAwake = false; rm.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
        rm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f); rm.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
        rm.gravityModifier = 1.2f; rm.startColor = new Color(0.85f, 0.9f, 0.97f, 0.6f); rm.simulationSpace = ParticleSystemSimulationSpace.World; rm.maxParticles = 800;
        var re = resp.emission; re.rateOverTime = 0f;
        var rs = resp.shape; rs.shapeType = ParticleSystemShapeType.Hemisphere; rs.radius = 0.05f;
        resp.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
        var sub = ps.subEmitters; sub.enabled = true;
        while (sub.subEmittersCount > 0) sub.RemoveSubEmitter(0);
        sub.AddSubEmitter(resp, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing, 0.25f);

        // névoa embaixo, onde a água cai
        var nev = new GameObject("Nevoa").AddComponent<ParticleSystem>();
        nev.transform.SetParent(jato, false);
        var baixo = jato.position; baixo.y = 0.35f;
        nev.transform.position = baixo;
        nev.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        nev.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var nm = nev.main; nm.loop = true; nm.startLifetime = 1.8f; nm.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
        nm.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.1f); nm.startColor = new Color(0.85f, 0.9f, 0.95f, 0.12f);
        nm.simulationSpace = ParticleSystemSimulationSpace.World; nm.maxParticles = 80;
        var ne = nev.emission; ne.rateOverTime = 20f;
        var ns = nev.shape; ns.shapeType = ParticleSystemShapeType.Cone; ns.angle = 50f; ns.radius = 0.25f;
        var nc = nev.colorOverLifetime; nc.enabled = true;
        var gr = new Gradient();
        gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                   new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
        nc.color = gr;
        nev.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
    }

    // ============================================================ braços

    /// <summary>Os mesmos braços de primeira pessoa da CenaPrincipal (lá não são mais usados): o carvão fica na mão.</summary>
    private static void BracosNoPrologo()
    {
        var cam = Camera.main;
        if (cam == null) throw new System.Exception("Camera.main não achada");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/ArmPrincipal.prefab");
        if (prefab == null) throw new System.Exception("ArmPrincipal.prefab não achado");
        var bracos = cam.transform.Find("ArmPrincipal");
        if (bracos == null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, cam.transform);
            go.name = "ArmPrincipal";
            bracos = go.transform;
        }
        bracos.localPosition = BracosPrevia.PosicaoBracos;
        bracos.localRotation = Quaternion.identity;
        bracos.localScale = Vector3.one * BracosPrevia.EscalaBracos;
        foreach (var r in bracos.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (bracos.GetComponent<MaoPrimeiraPessoa>() == null) bracos.gameObject.AddComponent<MaoPrimeiraPessoa>();
        // sem a câmera de overlay dos braços (CameraDosBracos): no prólogo ela escurecia a cena inteira
        // (pós-processamento aplicado de novo por cima); os braços ficam na câmera principal mesmo
        var cdb = cam.GetComponent<CameraDosBracos>(); if (cdb != null) Object.DestroyImmediate(cdb);

        // a malha solta de lanterna presa na câmera (sem luz nem script) ficava por cima da mão direita
        var solta = cam.transform.Find("Lantern");
        if (solta != null && solta.GetComponent<LanternaNaMao>() == null && solta.GetComponentInChildren<Light>(true) == null) { solta.gameObject.SetActive(false); log.AppendLine("  lanterna solta da câmera escondida"); }

        var ln = cam.GetComponentInChildren<LanternaNaMao>(true);
        if (ln != null) { ln.bracos = bracos; ln.ajuste = Vector3.zero; EditorUtility.SetDirty(ln); log.AppendLine("  lanterna na mão direita dos braços"); }
    }
}
