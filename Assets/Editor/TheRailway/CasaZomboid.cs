using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Monta casas no estilo do Project Zomboid (comando "casazomboid:Nome da Casa"): cômodos de verdade com função
/// (sala, cozinha, quarto, banheiro), cada um com o seu papel de parede e piso, paredes com as duas faces (dentro a
/// cor do cômodo, fora o revestimento da casa), vãos e portas entre os cômodos, janelas, telhado de duas águas,
/// e os móveis arrumados encostados nas paredes como numa casa de verdade (sofá com mesinha e TV, bancada contínua
/// com pia e fogão, cama com criados-mudos...). Os móveis do VNB têm a frente para +Z.
/// A casa nova fica no lugar da antiga (mesmo nome, mesmo centro e mesmo giro), que é só desligada (não apagada).
/// Os itens de pegar e as páginas da casa antiga passam para a nova. Paredes e telhado são peças separadas
/// (FatiaDeParede): a transparência corta só a parte da frente, como no Zomboid.
/// Tudo fica salvo na cena como objetos de verdade (dá para mexer no editor); as malhas ficam em Assets/Models/Casas.
/// </summary>
public static class CasaZomboid
{
    private const float AlturaParede = 2.6f, Esp = 0.075f; // cada face da parede tem metade da espessura (0,15 m)
    private const string V = "Assets/CalebeAssets3D/VNB - Home Set/";
    private const string PastaMalhas = "Assets/Models/Casas", PastaMats = "Assets/Materials/Casas";

    private enum Tipo { Sala, Cozinha, Quarto, Banheiro }

    private class Comodo
    {
        public string nome; public Tipo tipo; public Rect r; // r em metros, no espaço da casa (x para a direita, y = z para o fundo)
        public Material parede, piso;
    }

    // vão numa parede: lado (0 frente z=min, 1 fundo z=max, 2 esquerda x=min, 3 direita x=max), de/até ao longo da parede
    private struct Vao { public float de, ate, baixo, alto; public bool porta, trancada, janela; }

    private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    // tampos onde os itens da casa ficam (bancada, mesa, criado-mudo...): o topo de cada móvel
    private static readonly List<Transform> superficies = new List<Transform>();
    private static int paleta;
    // cada casa com as suas cores (sala, cozinha, quarto, quarto 2, fachada)
    private static readonly Color[][] Paletas =
    {
        new[] { new Color(0.93f, 0.82f, 0.66f), new Color(0.98f, 0.9f, 0.62f), new Color(0.72f, 0.8f, 0.9f), new Color(0.85f, 0.74f, 0.82f), new Color(0.66f, 0.74f, 0.62f) },
        new[] { new Color(0.86f, 0.9f, 0.78f), new Color(0.95f, 0.86f, 0.74f), new Color(0.92f, 0.8f, 0.72f), new Color(0.78f, 0.86f, 0.8f), new Color(0.82f, 0.78f, 0.66f) },
        new[] { new Color(0.95f, 0.88f, 0.78f), new Color(0.84f, 0.9f, 0.86f), new Color(0.88f, 0.8f, 0.9f), new Color(0.95f, 0.9f, 0.7f), new Color(0.7f, 0.72f, 0.8f) },
        new[] { new Color(0.82f, 0.78f, 0.88f), new Color(0.96f, 0.92f, 0.7f), new Color(0.78f, 0.88f, 0.84f), new Color(0.9f, 0.82f, 0.74f), new Color(0.84f, 0.66f, 0.58f) },
        new[] { new Color(0.9f, 0.84f, 0.72f), new Color(0.88f, 0.94f, 0.82f), new Color(0.74f, 0.82f, 0.94f), new Color(0.92f, 0.78f, 0.78f), new Color(0.74f, 0.78f, 0.7f) },
    };
    private static Object assetMalhas;
    private static string caminhoMalhas;

    public static void Rodar(string nomeCasa, StringBuilder log)
    {
        var ativa = EditorSceneManager.GetActiveScene();
        if (ativa.isDirty) { log.AppendLine($"PARADO: a cena {ativa.name} tem mudanças não salvas."); return; }
        string voltar = ativa.path;
        var cena = EditorSceneManager.OpenScene(IsometricoBuilder.ScenePath, OpenSceneMode.Single);
        var antiga = Object.FindObjectsByType<Estrutura>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(e => e.name.ToLowerInvariant() == nomeCasa.ToLowerInvariant() && e.GetComponent<CasaZomboidMarca>() == null);
        if (antiga == null) { log.AppendLine("ERRO: casa não encontrada: " + nomeCasa); return; }
        string nome = antiga.name;
        // se já tem uma casa nova com esse nome, refaz
        foreach (var velha in Object.FindObjectsByType<CasaZomboidMarca>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(m => m.name == nome).ToList())
        {
            // os itens que tinham vindo da antiga voltam para ela antes de apagar a casa nova
            var itensVelhos = velha.transform.Find("Itens");
            if (itensVelhos != null) foreach (var it in itensVelhos.Cast<Transform>().ToList()) it.SetParent(antiga.transform, true);
            Object.DestroyImmediate(velha.gameObject);
        }
        superficies.Clear();
        paleta = Mathf.Abs(nome.GetHashCode()) % Paletas.Length;

        Materiais();
        if (!AssetDatabase.IsValidFolder(PastaMalhas)) AssetDatabase.CreateFolder("Assets/Models", "Casas");
        caminhoMalhas = $"{PastaMalhas}/{nome}.asset";
        if (AssetDatabase.LoadAssetAtPath<Object>(caminhoMalhas) != null) AssetDatabase.DeleteAsset(caminhoMalhas);
        assetMalhas = null;

        // planta (12 x 9 m)
        var com = Planta();
        float W = com.Max(c => c.r.xMax), D = com.Max(c => c.r.yMax);

        // lugar: o centro da antiga, o mesmo giro; o piso um pouco acima do terreno mais alto embaixo
        var rsAnt = antiga.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
        var bAnt = rsAnt[0].bounds; foreach (var r in rsAnt) bAnt.Encapsulate(r.bounds);
        float giro = antiga.transform.eulerAngles.y;
        var raiz = new GameObject(nome);
        raiz.AddComponent<CasaZomboidMarca>();
        raiz.transform.SetParent(antiga.transform.parent, false);
        raiz.transform.rotation = Quaternion.Euler(0f, giro, 0f);
        Vector3 centro = new Vector3(bAnt.center.x, 0f, bAnt.center.z);
        Vector3 origem = centro - raiz.transform.rotation * new Vector3(W * 0.5f, 0f, D * 0.5f);
        var ter = Terrain.activeTerrain;
        float chaoMax = float.MinValue, chaoMin = float.MaxValue;
        for (float u = 0f; u <= 1.001f; u += 0.25f)
            for (float v = 0f; v <= 1.001f; v += 0.25f)
            {
                var p = origem + raiz.transform.rotation * new Vector3(u * W, 0f, v * D);
                float h = ter != null ? ter.SampleHeight(p) + ter.transform.position.y : antiga.transform.position.y;
                chaoMax = Mathf.Max(chaoMax, h); chaoMin = Mathf.Min(chaoMin, h);
            }
        origem.y = chaoMax + 0.3f;
        raiz.transform.position = origem;

        var t = raiz.transform;
        var gParedes = Filho(t, "Paredes"); var gPisos = Filho(t, "Pisos"); var gMoveis = Filho(t, "Moveis");
        var gPortas = Filho(t, "Portas"); var gLuzes = Filho(t, "Luzes"); var gTelhado = Filho(t, "Telhado");

        // vãos de cada cômodo (janelas e portas), definidos na planta
        var vaos = Vaos(com);

        // pisos (colisor de piso da Estrutura) e paredes
        var pisos = new List<Collider>();
        foreach (var c in com)
        {
            var piso = Bloco(gPisos, $"Piso {c.nome}", new Vector3(c.r.center.x, -0.06f, c.r.center.y), new Vector3(c.r.width, 0.12f, c.r.height), c.piso, 2f, true);
            pisos.Add(piso.GetComponent<Collider>());
            for (int lado = 0; lado < 4; lado++) Parede(gParedes, c, lado, vaos[(c, lado)], c.parede);
        }
        // fachada: a face de fora das paredes externas
        var fachada = mats["Fachada"];
        var externa = new Comodo { nome = "Fachada", r = new Rect(-Esp, -Esp, W + 2 * Esp, D + 2 * Esp) };
        for (int lado = 0; lado < 4; lado++)
        {
            var aberturas = new List<Vao>();
            foreach (var c in com)
                for (int l = 0; l < 4; l++)
                    if (l == lado && NaBorda(c, l, W, D))
                        foreach (var vo in vaos[(c, l)]) aberturas.Add(DeslocarPara(vo, c, l, externa));
            Parede(gParedes, externa, lado, aberturas, fachada, fora: true);
        }
        // base de concreto até o chão (o terreno não aparece por baixo da casa)
        float baseAlt = origem.y - chaoMin + 0.2f;
        Bloco(t, "Base", new Vector3(W * 0.5f, -baseAlt * 0.5f - 0.06f, D * 0.5f), new Vector3(W + 0.3f, baseAlt, D + 0.3f), mats["Base"], 1f, true);
        // telhado de duas águas
        Telhado(gTelhado, W, D);
        // portas e janelas
        foreach (var c in com)
            for (int l = 0; l < 4; l++)
                foreach (var vo in vaos[(c, l)])
                {
                    if (vo.janela && NaBorda(c, l, W, D)) Janela(gParedes, c, l, vo);
                    if (vo.porta) Porta(gPortas, c, l, vo, nome, t);
                }
        // móveis, luzes
        foreach (var c in com) Mobiliar(gMoveis, c, nome);
        foreach (var c in com)
        {
            var l = new GameObject("Luz " + c.nome).AddComponent<Light>();
            l.transform.SetParent(gLuzes, false);
            l.transform.localPosition = new Vector3(c.r.center.x, 2.35f, c.r.center.y);
            l.type = LightType.Point; l.shadows = LightShadows.None;
            l.color = new Color(1f, 0.86f, 0.66f); l.intensity = 1.5f; l.range = Mathf.Max(c.r.width, c.r.height) * 0.9f + 1f;
        }

        // a casa é uma Estrutura com os pisos dos cômodos; a vegetação não nasce dentro (camada "semarvore")
        var est = raiz.AddComponent<Estrutura>();
        est.pisos = pisos.ToArray();
        est.raioVerificacao = Mathf.Max(W, D) * 0.75f + 4f;
        var semMato = new GameObject("Sem Mato"); semMato.layer = 9;
        semMato.transform.SetParent(t, false);
        var bc = semMato.AddComponent<BoxCollider>(); bc.isTrigger = true;
        bc.center = new Vector3(W * 0.5f, 1.5f, D * 0.5f); bc.size = new Vector3(W + 3f, 6f, D + 3f);

        // os itens e páginas da casa antiga vêm junto (no chão dos cômodos, perto das paredes)
        int movidos = MoverItens(antiga, raiz, com, log);
        antiga.gameObject.SetActive(false);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
        log.AppendLine($"  {nome}: casa nova {W} x {D} m, {com.Count} cômodos, {movidos} itens da antiga; a antiga ficou desligada");
        if (!string.IsNullOrEmpty(voltar) && voltar != IsometricoBuilder.ScenePath) EditorSceneManager.OpenScene(voltar, OpenSceneMode.Single);
    }

    // ------------------------------------------------------------------ planta

    private static List<Comodo> Planta()
    {
        return new List<Comodo>
        {
            new Comodo { nome = "Sala",      tipo = Tipo.Sala,     r = new Rect(0, 0, 7, 5), parede = mats["Parede Sala"],     piso = mats["Piso Madeira"] },
            new Comodo { nome = "Cozinha",   tipo = Tipo.Cozinha,  r = new Rect(7, 0, 5, 5), parede = mats["Parede Cozinha"],  piso = mats["Piso Azulejo"] },
            new Comodo { nome = "Quarto",    tipo = Tipo.Quarto,   r = new Rect(0, 5, 5, 4), parede = mats["Parede Quarto"],   piso = mats["Piso Madeira"] },
            new Comodo { nome = "Banheiro",  tipo = Tipo.Banheiro, r = new Rect(5, 5, 3, 4), parede = mats["Parede Banheiro"], piso = mats["Piso Azulejo"] },
            new Comodo { nome = "Quarto 2",  tipo = Tipo.Quarto,   r = new Rect(8, 5, 4, 4), parede = mats["Parede Quarto 2"], piso = mats["Piso Madeira"] },
        };
    }

    // portas, vãos e janelas de cada parede de cada cômodo (ao longo da parede, a partir do canto de menor x / menor z)
    private static Dictionary<(Comodo, int), List<Vao>> Vaos(List<Comodo> com)
    {
        var d = new Dictionary<(Comodo, int), List<Vao>>();
        foreach (var c in com) for (int l = 0; l < 4; l++) d[(c, l)] = new List<Vao>();
        Comodo C(string n) => com.First(c => c.nome == n);
        Vao Porta(float de, bool trancada = false) => new Vao { de = de, ate = de + 1f, baixo = 0f, alto = 2.1f, porta = true, trancada = trancada };
        Vao Arco(float de, float ate) => new Vao { de = de, ate = ate, baixo = 0f, alto = 2.2f };
        Vao Janela(float de) => new Vao { de = de, ate = de + 1.4f, baixo = 0.9f, alto = 2.2f, janela = true };
        // portas e vãos entre cômodos: entram nos dois lados (mesmo intervalo em coordenada da casa)
        void Entre(Comodo a, int la, Comodo b, int lb, Vao v)
        {
            d[(a, la)].Add(v);
            // converte "ao longo da parede" de a para b (as duas paredes são a mesma linha)
            float origemA = la < 2 ? a.r.xMin : a.r.yMin, origemB = lb < 2 ? b.r.xMin : b.r.yMin;
            var vb = v; vb.de = v.de + origemA - origemB; vb.ate = v.ate + origemA - origemB; vb.porta = false; // a folha só vai de um lado
            d[(b, lb)].Add(vb);
        }
        var sala = C("Sala"); var coz = C("Cozinha"); var q = C("Quarto"); var ban = C("Banheiro"); var q2 = C("Quarto 2");
        d[(sala, 0)].Add(Porta(1.6f));                       // porta da frente
        d[(sala, 0)].Add(Janela(4.6f));
        d[(sala, 2)].Add(Janela(1.8f));
        d[(coz, 0)].Add(Janela(1.8f));
        d[(q, 1)].Add(Janela(1.6f));
        d[(q2, 3)].Add(Janela(1.3f));
        d[(q2, 1)].Add(Janela(1.3f));
        d[(ban, 1)].Add(new Vao { de = 1.1f, ate = 1.9f, baixo = 1.5f, alto = 2.2f, janela = true }); // basculante
        Entre(sala, 3, coz, 2, Arco(0.8f, 3.6f));             // sala e cozinha juntas, vão largo
        Entre(sala, 1, q, 0, Porta(2.2f));                    // sala -> quarto
        Entre(sala, 1, ban, 0, Porta(5.5f));                  // sala -> banheiro
        Entre(coz, 1, q2, 0, Porta(1.6f, trancada: true));    // cozinha -> quarto 2 (trancado: dá para forçar)
        return d;
    }

    private static bool NaBorda(Comodo c, int lado, float W, float D) =>
        lado == 0 ? c.r.yMin <= 0.01f : lado == 1 ? c.r.yMax >= D - 0.01f : lado == 2 ? c.r.xMin <= 0.01f : c.r.xMax >= W - 0.01f;

    // um vão de um cômodo passado para a fachada (que começa um pouco antes, por causa da espessura)
    private static Vao DeslocarPara(Vao v, Comodo c, int lado, Comodo externa)
    {
        float o = lado < 2 ? c.r.xMin - externa.r.xMin : c.r.yMin - externa.r.yMin;
        v.de += o; v.ate += o;
        return v;
    }

    // ------------------------------------------------------------------ paredes

    // a face de dentro da parede de um lado do cômodo (ou a de fora, para a fachada), com os vãos
    private static void Parede(Transform pai, Comodo c, int lado, List<Vao> vaos, Material mat, bool fora = false)
    {
        float comp = lado < 2 ? c.r.width : c.r.height;
        // posição de um trecho ao longo da parede -> centro e tamanho do bloco
        void Trecho(float de, float ate, float baixo, float alto)
        {
            if (ate - de < 0.02f || alto - baixo < 0.02f) return;
            float meio = (de + ate) * 0.5f, len = ate - de;
            Vector3 p, tam;
            float desloc = fora ? -Esp * 0.5f : Esp * 0.5f; // para dentro do cômodo (ou para fora da casa)
            switch (lado)
            {
                case 0: p = new Vector3(c.r.xMin + meio, 0f, c.r.yMin + (fora ? Esp * 0.5f : Esp * 0.5f)); tam = new Vector3(len, 0f, Esp); break;
                case 1: p = new Vector3(c.r.xMin + meio, 0f, c.r.yMax - Esp * 0.5f); tam = new Vector3(len, 0f, Esp); break;
                case 2: p = new Vector3(c.r.xMin + Esp * 0.5f, 0f, c.r.yMin + meio); tam = new Vector3(Esp, 0f, len); break;
                default: p = new Vector3(c.r.xMax - Esp * 0.5f, 0f, c.r.yMin + meio); tam = new Vector3(Esp, 0f, len); break;
            }
            p.y = (baixo + alto) * 0.5f; tam.y = alto - baixo;
            Bloco(pai, $"Parede {c.nome} {"FTED"[lado]}", p, tam, mat, 2f, true, fatia: true);
        }
        var ordem = vaos.OrderBy(v => v.de).ToList();
        float x = 0f;
        foreach (var v in ordem)
        {
            float de = Mathf.Clamp(v.de, 0f, comp), ate = Mathf.Clamp(v.ate, 0f, comp);
            Trecho(x, de, 0f, AlturaParede);
            Trecho(de, ate, 0f, v.baixo);
            Trecho(de, ate, v.alto, AlturaParede);
            x = Mathf.Max(x, ate);
        }
        Trecho(x, comp, 0f, AlturaParede);
        // rodapé escuro em baixo das paredes de dentro (fica com cara de casa)
        if (!fora) for (float a = 0f; a < comp; )
            {
                var prox = ordem.FirstOrDefault(v => v.de >= a - 0.001f && v.baixo < 0.05f);
                float fim = prox.ate > prox.de && prox.de >= a ? prox.de : comp;
                if (fim - a > 0.05f) RodapeTrecho(pai, c, lado, a, fim);
                a = prox.ate > prox.de && prox.de >= a ? prox.ate : comp;
            }
    }

    private static void RodapeTrecho(Transform pai, Comodo c, int lado, float de, float ate)
    {
        float meio = (de + ate) * 0.5f, len = ate - de, e = Esp + 0.02f, h = 0.1f;
        Vector3 p, tam;
        switch (lado)
        {
            case 0: p = new Vector3(c.r.xMin + meio, h * 0.5f, c.r.yMin + e * 0.5f); tam = new Vector3(len, h, e); break;
            case 1: p = new Vector3(c.r.xMin + meio, h * 0.5f, c.r.yMax - e * 0.5f); tam = new Vector3(len, h, e); break;
            case 2: p = new Vector3(c.r.xMin + e * 0.5f, h * 0.5f, c.r.yMin + meio); tam = new Vector3(e, h, len); break;
            default: p = new Vector3(c.r.xMax - e * 0.5f, h * 0.5f, c.r.yMin + meio); tam = new Vector3(e, h, len); break;
        }
        Bloco(pai, $"Rodape {c.nome}", p, tam, mats["Rodape"], 1f, false);
    }

    private static void Telhado(Transform pai, float W, float D)
    {
        float beiral = 0.4f, alto = 1.5f;
        float meiaD = D * 0.5f + beiral;
        float inclinado = Mathf.Sqrt(meiaD * meiaD + alto * alto);
        float ang = Mathf.Atan2(alto, meiaD) * Mathf.Rad2Deg;
        for (int s = 0; s < 2; s++)
        {
            float sinal = s == 0 ? 1f : -1f;
            var b = Bloco(pai, "Telhado " + (s == 0 ? "frente" : "fundo"), Vector3.zero, new Vector3(W + beiral * 2f, 0.12f, inclinado), mats["Telhado"], 2f, false, fatia: true);
            b.transform.localPosition = new Vector3(W * 0.5f, AlturaParede + alto * 0.5f, D * 0.5f - sinal * meiaD * 0.5f);
            b.transform.localRotation = Quaternion.Euler(-sinal * ang, 0f, 0f);
        }
        // oitões (triângulos dos lados), em degraus, com a cor da fachada
        for (int s = 0; s < 2; s++)
            for (int k = 0; k < 5; k++)
            {
                float h = alto * (k + 0.5f) / 5f, larg = D * (1f - (k + 0.5f) / 5f);
                Bloco(pai, "Oitao", new Vector3(s == 0 ? 0.02f : W - 0.02f, AlturaParede + alto * k / 5f + alto / 10f, D * 0.5f), new Vector3(0.12f, alto / 5f, larg), mats["Fachada"], 2f, false, fatia: true);
            }
    }

    private static void Janela(Transform pai, Comodo c, int lado, Vao v)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(V + "Prefabs/Building/Windows/Window 1.prefab");
        if (pf == null) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, pai);
        float meio = (v.de + v.ate) * 0.5f;
        go.transform.localRotation = Quaternion.Euler(0f, lado < 2 ? 0f : 90f, 0f);
        var b = ArrumarCasas.Limites(go);
        float sx = (v.ate - v.de) / Mathf.Max(0.01f, lado < 2 ? b.size.x : b.size.z), sy = (v.alto - v.baixo) / Mathf.Max(0.01f, b.size.y);
        go.transform.localScale = new Vector3(sx, sy, 0.6f);
        Vector3 p = lado == 0 ? new Vector3(c.r.xMin + meio, 0f, c.r.yMin) : lado == 1 ? new Vector3(c.r.xMin + meio, 0f, c.r.yMax)
            : lado == 2 ? new Vector3(c.r.xMin, 0f, c.r.yMin + meio) : new Vector3(c.r.xMax, 0f, c.r.yMin + meio);
        p.y = (v.baixo + v.alto) * 0.5f;
        Physics.SyncTransforms();
        b = ArrumarCasas.Limites(go);
        go.transform.position += pai.TransformPoint(p) - b.center;
        // vidro (fino, azulado, transparente)
        var vidro = Bloco(pai, "Vidro", p, lado < 2 ? new Vector3(v.ate - v.de - 0.1f, v.alto - v.baixo - 0.1f, 0.02f) : new Vector3(0.02f, v.alto - v.baixo - 0.1f, v.ate - v.de - 0.1f), mats["Vidro"], 1f, true);
    }

    private static void Porta(Transform pai, Comodo c, int lado, Vao v, string casa, Transform raiz)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(V + "Prefabs/Building/Door 1.prefab");
        if (pf == null) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, pai);
        go.name = v.trancada ? "Porta Trancada" : "Porta";
        // a dobradiça no começo do vão; a folha fecha o vão inteiro
        Vector3 dob = lado == 0 ? new Vector3(c.r.xMin + v.de, 0f, c.r.yMin) : lado == 1 ? new Vector3(c.r.xMin + v.de, 0f, c.r.yMax)
            : lado == 2 ? new Vector3(c.r.xMin, 0f, c.r.yMin + v.de) : new Vector3(c.r.xMax, 0f, c.r.yMin + v.de);
        go.transform.localRotation = Quaternion.Euler(0f, lado < 2 ? 0f : -90f, 0f);
        go.transform.localScale = new Vector3((v.ate - v.de) / 1.01f, v.alto / 2.02f, 1f);
        go.transform.localPosition = dob;
        // uma malha só com colisor (a PortaAutomatica gira a folha em volta da dobradiça)
        var mr = go.GetComponentInChildren<MeshRenderer>();
        foreach (var col in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
        var bc = go.AddComponent<BoxCollider>();
        var lb = mr != null ? mr.GetComponent<MeshFilter>().sharedMesh.bounds : new Bounds(new Vector3(0.5f, 1f, 0f), new Vector3(1f, 2f, 0.05f));
        bc.center = go.transform.InverseTransformPoint(mr != null ? mr.bounds.center : go.transform.TransformPoint(lb.center));
        bc.size = new Vector3(1.0f, 2.0f, 0.06f);
        var pa = go.AddComponent<PortaAutomatica>();
        pa.dobradicaLocal = pai.InverseTransformPoint(go.transform.position);
        pa.angulo = 95f;
        if (v.trancada)
        {
            pa.trancada = true;
            var pt = go.AddComponent<PortaTrancada>();
            pt.porta = pa; pt.flag = $"casa.{casa}.porta".ToLowerInvariant().Replace(' ', '_'); pt.forcarVezes = 3;
            // o cômodo escuro até forçar a porta (como as outras casas)
            var outro = lado == 1 ? new Rect(c.r.xMin, c.r.yMax, 0, 0) : c.r;
            var breu = GameObject.CreatePrimitive(PrimitiveType.Cube);
            breu.name = "Breu do Comodo Trancado";
            Object.DestroyImmediate(breu.GetComponent<Collider>());
            breu.transform.SetParent(raiz, false);
            var q2 = new Rect(8, 5, 4, 4);
            breu.transform.localPosition = new Vector3(q2.center.x, AlturaParede + 0.02f, q2.center.y);
            breu.transform.localScale = new Vector3(q2.width, 0.02f, q2.height);
            breu.GetComponent<Renderer>().sharedMaterial = mats["Breu"];
            pt.cobertura = breu;
        }
    }

    // ------------------------------------------------------------------ móveis

    // põe um móvel do VNB (frente +Z) com as costas na parede "lado", a "ao" metros ao longo dela
    private static GameObject Encostar(Transform pai, Comodo c, string prefab, int lado, float ao, float folga = 0.02f, string nome = null)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(V + "Prefabs/" + prefab + ".prefab");
        if (pf == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, pai);
        if (nome != null) go.name = nome;
        // frente para dentro do cômodo
        float y = lado == 0 ? 0f : lado == 1 ? 180f : lado == 2 ? 90f : -90f;
        go.transform.localRotation = Quaternion.Euler(0f, y, 0f) * pf.transform.localRotation;
        Physics.SyncTransforms();
        var b = ArrumarCasas.Limites(go);
        var lb = new Bounds(pai.InverseTransformPoint(b.center), Quaternion.Inverse(pai.rotation) * b.size);
        float prof = lado < 2 ? Mathf.Abs(lb.size.z) : Mathf.Abs(lb.size.x);
        float parede = Esp + folga + prof * 0.5f;
        Vector3 alvo = lado == 0 ? new Vector3(c.r.xMin + ao, 0f, c.r.yMin + parede) : lado == 1 ? new Vector3(c.r.xMin + ao, 0f, c.r.yMax - parede)
            : lado == 2 ? new Vector3(c.r.xMin + parede, 0f, c.r.yMin + ao) : new Vector3(c.r.xMax - parede, 0f, c.r.yMin + ao);
        Vector3 desl = alvo - new Vector3(lb.center.x, lb.min.y, lb.center.z);
        go.transform.localPosition += desl;
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>()) if (mf.GetComponent<Collider>() == null) ColisoresDosMoveis.Ajustar(mf.transform);
        Physics.SyncTransforms();
        return go;
    }

    // no meio do cômodo (posição e giro dados)
    private static GameObject Solto(Transform pai, Comodo c, string prefab, Vector2 onde, float giro, Vector3? escala = null, bool colisao = true)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(V + "Prefabs/" + prefab + ".prefab");
        if (pf == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, pai);
        go.transform.localRotation = Quaternion.Euler(0f, giro, 0f) * pf.transform.localRotation;
        if (escala.HasValue) go.transform.localScale = Vector3.Scale(go.transform.localScale, escala.Value);
        Physics.SyncTransforms();
        var b = ArrumarCasas.Limites(go);
        var cen = pai.InverseTransformPoint(b.center);
        float baixo = pai.InverseTransformPoint(b.center - Vector3.up * b.extents.y).y;
        go.transform.localPosition += new Vector3(c.r.xMin + onde.x - cen.x, -baixo + 0.005f, c.r.yMin + onde.y - cen.z);
        if (colisao) foreach (var mf in go.GetComponentsInChildren<MeshFilter>()) if (mf.GetComponent<Collider>() == null) ColisoresDosMoveis.Ajustar(mf.transform);
        Physics.SyncTransforms();
        return go;
    }

    private static void Tampo(GameObject go) { if (go != null) superficies.Add(go.transform); }

    private static void Vasculhavel(GameObject go, string casa, string nome, Recipiente.Tipo tipo)
    {
        if (go == null) return;
        var r = go.AddComponent<Recipiente>();
        r.tipo = tipo; r.flag = $"casa.{casa}.{nome}".ToLowerInvariant().Replace(' ', '_');
        r.semente = Mathf.Abs((casa + nome).GetHashCode()) % 100000; r.minimo = 0; r.maximo = 2;
        var b = ArrumarCasas.Limites(go);
        var bc = go.AddComponent<BoxCollider>(); bc.isTrigger = true;
        bc.center = go.transform.InverseTransformPoint(b.center);
        var e = go.transform.lossyScale; var ls = Quaternion.Inverse(go.transform.rotation) * b.size;
        bc.size = new Vector3(Mathf.Abs(ls.x / e.x), Mathf.Abs(ls.y / e.y), Mathf.Abs(ls.z / e.z));
    }

    private static void Mobiliar(Transform pai, Comodo c, string casa)
    {
        var g = Filho(pai, c.nome);
        switch (c.nome)
        {
            case "Sala": // 7 x 5: porta da frente em x 1,6-2,6; janela x 4,6-6; vão para a cozinha à direita; portas no fundo em x 2,2 e 5,5
                Encostar(g, c, "Livingroom/Sofa", 1, 3.85f, 0.05f);                        // sofá no fundo, entre as portas, olhando para a frente
                Solto(g, c, "Decoration/Rug Tile", new Vector2(3.85f, 2.9f), 0f, new Vector3(2.6f, 1f, 2.2f), colisao: false);
                Tampo(Solto(g, c, "Livingroom/Coffee Table", new Vector2(3.85f, 3.0f), 0f));
                Encostar(g, c, "Bedroom/Bed Table", 0, 3.85f, 0.05f, "Rack da TV");         // rack baixo na frente, TV em cima
                Solto(g, c, "Gaming Room/TV 1", new Vector2(3.85f, 0.45f), 0f).transform.localPosition += Vector3.up * 0.97f;
                Encostar(g, c, "Livingroom/Chair 2", 2, 3.4f, 0.1f);                       // poltrona na parede da esquerda
                Encostar(g, c, "Decoration/Lamp 1", 2, 4.4f, 0.1f);
                Tampo(Encostar(g, c, "Livingroom/Modern Shelves", 2, 0.9f, 0.05f));
                Encostar(g, c, "Decoration/Plant Deco 1", 3, 4.4f, 0.1f);
                Encostar(g, c, "Decoration/Painting 1", 1, 3.85f, 0.0f).transform.localPosition += Vector3.up * 1.55f;
                break;
            case "Cozinha": // 5 x 5 (x 7-12): bancada contínua na parede da direita, geladeira no fundo
                {
                    var b1 = Encostar(g, c, "Kitchen/Counter (Connected)", 3, 0.75f);
                    var pia = Encostar(g, c, "Kitchen/Counter (Connected - Sink)", 3, 1.75f);
                    Encostar(g, c, "Kitchen/Oven", 3, 2.72f);
                    var b2 = Encostar(g, c, "Kitchen/Counter (Connected)", 3, 3.7f);
                    var gel = Encostar(g, c, "Kitchen/Fridge", 1, 4.35f, 0.05f);
                    Tampo(b1); Tampo(b2);
                    Vasculhavel(b1, casa, "bancada 1", Recipiente.Tipo.Armario);
                    Vasculhavel(b2, casa, "bancada 2", Recipiente.Tipo.Armario);
                    Vasculhavel(gel, casa, "geladeira", Recipiente.Tipo.Geladeira);
                    Tampo(Solto(g, c, "Livingroom/Round Table", new Vector2(1.9f, 2.4f), 0f));
                    Solto(g, c, "Livingroom/Chair", new Vector2(1.9f, 3.35f), 180f);
                    Solto(g, c, "Livingroom/Chair", new Vector2(1.9f, 1.45f), 0f);
                    Solto(g, c, "Livingroom/Chair", new Vector2(0.95f, 2.4f), 90f);
                    Encostar(g, c, "Kitchen/Trash Bin", 0, 0.4f, 0.1f);
                    break;
                }
            case "Quarto": // 5 x 4 (y 5-9): porta em x 2,2-3,2 na frente; janela no fundo
                {
                    Encostar(g, c, "Bedroom/2P Bed", 3, 2.3f, 0.05f);                       // cabeceira na parede da direita
                    Tampo(Encostar(g, c, "Bedroom/Bed Table", 3, 0.6f, 0.05f));
                    Tampo(Encostar(g, c, "Bedroom/Bed Table", 3, 3.4f, 0.05f));
                    var gr = Encostar(g, c, "Bedroom/Wardrobe", 2, 2.0f, 0.05f);
                    var gv = Encostar(g, c, "Bedroom/Drawer 1", 0, 0.8f, 0.05f);
                    Vasculhavel(gr, casa, "guarda-roupa", Recipiente.Tipo.Armario);
                    Vasculhavel(gv, casa, "comoda", Recipiente.Tipo.Armario);
                    Solto(g, c, "Decoration/Rug Tile", new Vector2(2.6f, 2.2f), 90f, new Vector3(1.8f, 1f, 1.3f), colisao: false);
                    break;
                }
            case "Banheiro": // 3 x 4 (x 5-8): porta em x 0,5-1,5 na frente
                Encostar(g, c, "Bathroom/Bathtub", 3, 2.6f, 0.03f);
                Encostar(g, c, "Bathroom/Toilet", 1, 0.6f, 0.05f);
                Encostar(g, c, "Bathroom/Sink", 2, 1.6f, 0.03f);
                Encostar(g, c, "Bathroom/Mirror", 2, 1.6f, 0.0f).transform.localPosition += Vector3.up * 1.4f;
                break;
            case "Quarto 2": // 4 x 4 (x 8-12): porta trancada em x 1,6-2,6 na frente
                {
                    Encostar(g, c, "Bedroom/1P Bed", 1, 2.9f, 0.05f);                       // cabeceira no fundo
                    Tampo(Encostar(g, c, "Bedroom/Bed Table", 1, 1.5f, 0.05f));
                    var gr = Encostar(g, c, "Bedroom/Wardrobe", 2, 1.7f, 0.05f);
                    Vasculhavel(gr, casa, "guarda-roupa 2", Recipiente.Tipo.Armario);
                    Encostar(g, c, "Livingroom/Stool", 3, 0.7f, 0.15f);
                    break;
                }
        }
    }

    // ------------------------------------------------------------------ itens da casa antiga

    private static int MoverItens(Estrutura antiga, GameObject nova, List<Comodo> com, StringBuilder log)
    {
        var itens = antiga.GetComponentsInChildren<Interagivel>(true)
            .Where(i => (i is ItemColetavel || i is Jornal) && i.GetComponentInParent<PortaAutomatica>() == null).ToList();
        var destino = Filho(nova.transform, "Itens");
        int n = 0, k = 0;
        // em cima dos tampos (bancada, mesa, criado-mudo, estante), um ao lado do outro; sem tampo livre, no chão encostado
        var ocupados = new Dictionary<Transform, int>();
        foreach (var it in itens)
        {
            var t = it.transform;
            t.SetParent(destino, true);
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) continue;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            Transform tampo = superficies.Where(sup => sup != null).OrderBy(sup => ocupados.TryGetValue(sup, out var q) ? q : 0).ThenBy(sup => sup.name).FirstOrDefault();
            if (tampo != null)
            {
                int q = ocupados.TryGetValue(tampo, out var qq) ? qq : 0;
                ocupados[tampo] = q + 1;
                var tb = ArrumarCasas.Limites(tampo.gameObject);
                // os itens enfileirados ao longo do comprimento do tampo
                Vector3 ao = tb.size.x >= tb.size.z ? Vector3.right : Vector3.forward;
                float comp = Mathf.Max(tb.size.x, tb.size.z);
                float off = (q % 3 - 1) * Mathf.Min(0.32f, comp * 0.28f);
                var p = new Vector3(tb.center.x, tb.max.y, tb.center.z) + ao * off;
                t.position += new Vector3(p.x - b.center.x, p.y - b.min.y + 0.005f, p.z - b.center.z);
            }
            n++;
        }
        return n;
    }

    // ------------------------------------------------------------------ peças e materiais

    private static Transform Filho(Transform pai, string nome)
    {
        var f = pai.Find(nome);
        if (f != null) return f;
        var go = new GameObject(nome); go.transform.SetParent(pai, false);
        return go.transform;
    }

    // bloco com UV no tamanho do mundo (a textura se repete a cada "uvPorMetro" metros, sem esticar)
    private static GameObject Bloco(Transform pai, string nome, Vector3 centro, Vector3 tam, Material mat, float metrosPorTextura, bool colisor, bool fatia = false)
    {
        var go = new GameObject(nome, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(pai, false);
        go.transform.localPosition = centro;
        var m = Caixa(tam, metrosPorTextura);
        m.name = nome;
        if (assetMalhas == null) { AssetDatabase.CreateAsset(m, caminhoMalhas); assetMalhas = m; }
        else AssetDatabase.AddObjectToAsset(m, assetMalhas);
        go.GetComponent<MeshFilter>().sharedMesh = m;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (colisor) { var bc = go.AddComponent<BoxCollider>(); bc.size = tam; }
        if (fatia) go.AddComponent<FatiaDeParede>();
        return go;
    }

    private static Mesh Caixa(Vector3 s, float rep)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        Vector3 h = s * 0.5f;
        void Face(Vector3 normal, Vector3 eu, Vector3 ev, float lu, float lv)
        {
            int i = v.Count;
            Vector3 c = Vector3.Scale(normal, h);
            Vector3 a = eu * lu * 0.5f, b = ev * lv * 0.5f;
            v.Add(c - a - b); v.Add(c + a - b); v.Add(c + a + b); v.Add(c - a + b);
            for (int k = 0; k < 4; k++) n.Add(normal);
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(lu / rep, 0)); uv.Add(new Vector2(lu / rep, lv / rep)); uv.Add(new Vector2(0, lv / rep));
            tri.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        }
        Face(Vector3.forward, Vector3.left, Vector3.up, s.x, s.y);
        Face(Vector3.back, Vector3.right, Vector3.up, s.x, s.y);
        Face(Vector3.right, Vector3.forward, Vector3.up, s.z, s.y);
        Face(Vector3.left, Vector3.back, Vector3.up, s.z, s.y);
        Face(Vector3.up, Vector3.right, Vector3.forward, s.x, s.z);
        Face(Vector3.down, Vector3.right, Vector3.back, s.x, s.z);
        var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateBounds(); m.RecalculateTangents();
        return m;
    }

    private static void Materiais()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(PastaMats)) AssetDatabase.CreateFolder("Assets/Materials", "Casas");
        Material Base(string vnb) => AssetDatabase.LoadAssetAtPath<Material>(V + "Materials/" + vnb + ".mat");
        void Mat(string nome, string vnb, Color cor, bool transparente = false)
        {
            string caminho = $"{PastaMats}/{nome}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (m == null)
            {
                var src = vnb != null ? Base(vnb) : null;
                m = src != null ? new Material(src) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, caminho);
            }
            m.SetColor("_BaseColor", cor);
            m.SetFloat("_Smoothness", 0.05f);
            if (transparente)
            {
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0); m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000;
            }
            EditorUtility.SetDirty(m);
            mats[nome] = m;
        }
        var cores = Paletas[paleta];
        Mat($"Parede Sala {paleta}", "Simple Wall", cores[0]); mats["Parede Sala"] = mats[$"Parede Sala {paleta}"];
        Mat($"Parede Cozinha {paleta}", "Simple Wall", cores[1]); mats["Parede Cozinha"] = mats[$"Parede Cozinha {paleta}"];
        Mat($"Parede Quarto {paleta}", "Simple Wall", cores[2]); mats["Parede Quarto"] = mats[$"Parede Quarto {paleta}"];
        Mat($"Parede Quarto 2 {paleta}", "Simple Wall", cores[3]); mats["Parede Quarto 2"] = mats[$"Parede Quarto 2 {paleta}"];
        Mat("Parede Banheiro", "Tile Floor", new Color(0.86f, 0.92f, 0.96f));
        Mat($"Fachada {paleta}", "Wooden Wall", cores[4]); mats["Fachada"] = mats[$"Fachada {paleta}"];
        Mat("Piso Madeira", "Wooden Floor", new Color(0.95f, 0.85f, 0.72f));
        Mat("Piso Azulejo", "Tile Floor", new Color(0.92f, 0.82f, 0.78f));
        Mat("Telhado", "Roof Tile", new Color(0.55f, 0.36f, 0.3f));
        Mat("Base", "Simple Wall", new Color(0.5f, 0.5f, 0.48f));
        Mat("Rodape", null, new Color(0.35f, 0.25f, 0.18f));
        Mat("Vidro", null, new Color(0.55f, 0.7f, 0.8f, 0.25f), transparente: true);
        Mat("Breu", null, new Color(0.02f, 0.02f, 0.02f));
        AssetDatabase.SaveAssets();
    }
}
