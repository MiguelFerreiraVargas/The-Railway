using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

/// <summary>
/// O vírus Violeta no mundo: canteiros de flores violeta soltando esporos perto do trilho. Chegar perto sem
/// a máscara de gás intoxica o Cândido: a tela escurece em violeta, ele tosse, perde vida e sanidade, e
/// precisa sair correndo. Com a máscara vestida dá para passar. A máscara fica numa casa perto do
/// primeiro canteiro. Tudo é montado quando a cena da viagem carrega (não mexe no arquivo da cena):
/// os canteiros ficam em pontos fixos ao longo do trilho, longe de casas e do próprio trilho.
/// </summary>
public class VirusVioleta : MonoBehaviour
{
    public const string FlagMascara = "mundo.item.mascara";
    public const string FlagAviso = "virus.aviso";
    public const string FlagPrimeiraVez = "virus.intoxicou";

    [Tooltip("Pontos do trilho (0 a 1) com canteiro ao lado.")]
    public float[] pontos = { 0.16f, 0.34f, 0.52f, 0.71f, 0.86f };
    public float raioPerigo = 6.5f;
    public float raioAviso = 12f;

    public static VirusVioleta Instance { get; private set; }
    /// <summary>0 a 1: quanto o Cândido está intoxicado agora (a tela usa).</summary>
    public static float Intoxicacao { get; private set; }
    /// <summary>
    /// 0 a 1: quanto ele já respirou dos esporos. Sobe enquanto está bem intoxicado e só baixa devagar
    /// longe das flores; chegando a 1, ele sufoca e morre.
    /// </summary>
    public static float Exposicao { get; private set; }

    [Tooltip("Segundos bem intoxicado (sem máscara, no meio das flores) até morrer sufocado.")]
    public float segundosAteMorrer = 9f;

    private readonly List<Vector3> canteiros = new List<Vector3>();
    private Transform jogador;
    private AudioSource tosse;
    private float proximaTosse, falouSaia;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AoIniciar()
    {
        Instalar();
        SceneManager.sceneLoaded -= AoCarregar;
        SceneManager.sceneLoaded += AoCarregar;
    }

    private static void AoCarregar(Scene s, LoadSceneMode m) => Instalar();

    private static void Instalar()
    {
        Intoxicacao = 0f;
        Exposicao = 0f;
        MascaraDeGas.Zerar();
        if (FindFirstObjectByType<VirusVioleta>() != null) return;
        if (FindFirstObjectByType<ChegadaBase>(FindObjectsInactive.Include) == null) return; // só na cena da viagem
        new GameObject("Virus Violeta").AddComponent<VirusVioleta>();
    }

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) { Instance = null; Intoxicacao = 0f; Exposicao = 0f; } }

    private void Start()
    {
        var spline = FindFirstObjectByType<SplineContainer>();
        if (spline == null) { enabled = false; return; }
        var estruturas = FindObjectsByType<Estrutura>(FindObjectsSortMode.None);
        var rnd = new System.Random(1717);
        foreach (float t in pontos)
        {
            if (!spline.Evaluate(t, out var pos, out var tan, out _)) continue;
            Vector3 p0 = pos, frente = ((Vector3)tan).normalized;
            Vector3 lado = Vector3.Cross(Vector3.up, frente).normalized;
            float sinal = rnd.NextDouble() < 0.5 ? -1f : 1f;
            // procura um lugar ao lado do trilho, no terreno, sem casa nem nada sólido por perto
            for (int k = 0; k < 10; k++)
            {
                float dist = 16f + k * 3f;
                Vector3 c = p0 + lado * sinal * dist + frente * (float)(rnd.NextDouble() * 8 - 4);
                if (!NoChao(ref c)) { sinal = -sinal; continue; }
                if (estruturas.Any(e => Vector3.Distance(e.transform.position, c) < 22f)) { sinal = -sinal; continue; }
                if (Physics.OverlapSphere(c + Vector3.up * 1.2f, 3.5f, ~0, QueryTriggerInteraction.Ignore).Any(x => !(x is TerrainCollider))) { sinal = -sinal; continue; }
                if (canteiros.Any(o => Vector3.Distance(o, c) < 30f)) continue;
                canteiros.Add(c);
                Canteiro(c, rnd);
                break;
            }
        }
        PorMascara(estruturas);
        tosse = gameObject.AddComponent<AudioSource>();
        tosse.spatialBlend = 0f; tosse.volume = 0.7f; tosse.playOnAwake = false;
    }

    private static bool NoChao(ref Vector3 p)
    {
        var ter = Terrain.activeTerrain;
        if (ter == null) return false;
        Vector3 local = p - ter.transform.position;
        var tam = ter.terrainData.size;
        if (local.x < 5f || local.z < 5f || local.x > tam.x - 5f || local.z > tam.z - 5f) return false;
        p.y = ter.SampleHeight(p) + ter.transform.position.y;
        return true;
    }

    /// <summary>Onde estão os canteiros (o mapa mostra os que o Cândido já viu).</summary>
    public IReadOnlyList<Vector3> Canteiros => canteiros;

    // ------------------------------------------------------------------ jogo

    private void Update()
    {
        if (jogador == null)
        {
            var p = GameObject.FindWithTag("Player");
            if (p == null) return;
            jogador = p.transform;
        }
        var stats = PlayerStats.Instance;
        bool noTrem = TremInteragivel.ComJogador != null;
        float perto = float.MaxValue;
        foreach (var c in canteiros)
        {
            Vector3 d = jogador.position - c; d.y *= 0.5f;
            perto = Mathf.Min(perto, d.magnitude);
        }

        float forca = noTrem || stats == null || stats.Morto ? 0f : Mathf.Clamp01(1f - perto / raioPerigo);
        bool mascara = MascaraDeGas.Vestida;
        if (forca > 0f && !mascara) Intoxicacao = Mathf.MoveTowards(Intoxicacao, 1f, Time.deltaTime * (0.18f + forca * 0.55f));
        else Intoxicacao = Mathf.MoveTowards(Intoxicacao, 0f, Time.deltaTime * (mascara ? 0.5f : 0.22f));
        // longe das flores (ou de máscara) o pulmão limpa, mas devagar
        if (Intoxicacao < 0.6f) Exposicao = Mathf.MoveTowards(Exposicao, 0f, Time.deltaTime / 25f);

        // aviso de longe, uma vez (fica salvo)
        if (!noTrem && perto < raioAviso && !GameFlags.Has(FlagAviso))
        {
            GameFlags.Set(FlagAviso);
            Narrador.Falar(mascara ? "Flores violeta. Com a máscara, eu passo... devagar." : "Essas flores... violeta. O ar aqui tem gosto de ferro. Não chego perto sem proteção.");
        }

        if (Intoxicacao > 0.02f && stats != null && !stats.Morto)
        {
            if (!GameFlags.Has(FlagPrimeiraVez) && Intoxicacao > 0.15f)
            {
                GameFlags.Set(FlagPrimeiraVez);
                Narrador.Falar("Não consigo respirar... os esporos! Preciso sair daqui, AGORA!");
                falouSaia = Time.time;
            }
            else if (forca > 0f && Intoxicacao > 0.5f && Time.time - falouSaia > 9f)
            {
                falouSaia = Time.time;
                Narrador.Falar(Random.value < 0.5f ? "Corre... corre, Cândido!" : "O mindinho... tá ficando roxo...");
            }
            // dano: forte perto do miolo, nada com a máscara
            if (Intoxicacao > 0.3f) stats.Dano((Intoxicacao - 0.25f) * 7f * Time.deltaTime, "INTOXICADO PELAS FLORES VIOLETA");
            // contato demais: os esporos tomam conta e ele sufoca
            if (Intoxicacao > 0.6f) Exposicao = Mathf.Min(1f, Exposicao + Time.deltaTime * (Intoxicacao - 0.4f) / 0.6f / Mathf.Max(1f, segundosAteMorrer));
            if (Exposicao > 0.6f && Time.time - falouSaia > 5f)
            {
                falouSaia = Time.time;
                Narrador.Falar(Exposicao > 0.85f ? "Não... dá... pra respirar..." : "Tá tudo roxo... preciso sair, agora!");
            }
            if (Exposicao >= 1f)
            {
                stats.Dano(stats.vida.atual + 100f, "SUFOCADO PELOS ESPOROS DAS FLORES VIOLETA");
                Exposicao = 0f;
            }
            stats.sanidade.atual = Mathf.Max(0f, stats.sanidade.atual - Intoxicacao * 1.5f * Time.deltaTime);
            if (Intoxicacao > 0.25f && Time.time > proximaTosse && tosse != null)
            {
                tosse.pitch = Random.Range(0.92f, 1.08f);
                tosse.PlayOneShot(Tosse(), 0.5f + Intoxicacao * 0.5f);
                proximaTosse = Time.time + Random.Range(1.6f, 3.2f) / (0.5f + Intoxicacao);
            }
        }
    }

    // ------------------------------------------------------------------ máscara no mundo

    private void PorMascara(Estrutura[] estruturas)
    {
        if (GameFlags.Has(FlagMascara) || canteiros.Count == 0 || estruturas.Length == 0) return;
        // na casa mais perto do primeiro canteiro, ao lado de um item que já está lá (lugar acessível)
        var casa = estruturas.OrderBy(e => Vector3.Distance(e.transform.position, canteiros[0])).First();
        var vizinho = casa.GetComponentsInChildren<ItemColetavel>().Where(i => i.Disponivel).OrderBy(i => i.name).FirstOrDefault();
        Vector3 p = vizinho != null ? vizinho.transform.position + vizinho.transform.right * 0.45f : casa.transform.position;
        if (Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out var h, 2f, ~0, QueryTriggerInteraction.Ignore)) p = h.point;

        var src = Resources.Load<GameObject>("Itens/Mascara de Gas");
        GameObject go;
        if (src != null) { go = Instantiate(src); go.name = "Achado: máscara de gás"; }
        else { go = GameObject.CreatePrimitive(PrimitiveType.Sphere); go.transform.localScale = Vector3.one * 0.22f; go.name = "Achado: máscara de gás"; }
        go.transform.SetParent(casa.transform, true);
        go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * go.transform.rotation;
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length > 0)
        {
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            go.transform.position += new Vector3(p.x - b.center.x, p.y - b.min.y + 0.005f, p.z - b.center.z);
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            var bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            bc.center = go.transform.InverseTransformPoint(b.center);
            var e = go.transform.lossyScale;
            bc.size = new Vector3(Mathf.Max(0.3f, b.size.x) / Mathf.Abs(e.x), Mathf.Max(0.25f, b.size.y) / Mathf.Abs(e.y), Mathf.Max(0.3f, b.size.z) / Mathf.Abs(e.z));
        }
        var item = go.AddComponent<ItemColetavel>();
        item.Configurar("mascara", 1, "PEGAR MÁSCARA DE GÁS", FlagMascara, "Uma máscara de gás. Com isso dá pra chegar perto das flores. [Tab] para vestir.");
    }

    // ------------------------------------------------------------------ canteiro

    private static Mesh malhaFlor;
    private static Material matCaule, matPetala, matMiolo, matEsporo;

    private void Canteiro(Vector3 centro, System.Random rnd)
    {
        var raiz = new GameObject("Canteiro de Flores Violeta");
        raiz.transform.SetParent(transform, false);
        raiz.transform.position = centro;
        Materiais();
        var malha = MalhaFlor();
        int n = 34 + rnd.Next(14);
        for (int i = 0; i < n; i++)
        {
            float ang = (float)rnd.NextDouble() * Mathf.PI * 2f;
            float r = Mathf.Sqrt((float)rnd.NextDouble()) * 3.2f;
            Vector3 p = centro + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
            NoChao(ref p);
            var f = new GameObject("Flor");
            f.transform.SetParent(raiz.transform, false);
            f.transform.position = p;
            f.transform.rotation = Quaternion.Euler((float)rnd.NextDouble() * 14f - 7f, (float)rnd.NextDouble() * 360f, (float)rnd.NextDouble() * 14f - 7f);
            f.transform.localScale = Vector3.one * (0.8f + (float)rnd.NextDouble() * 0.9f);
            f.AddComponent<MeshFilter>().sharedMesh = malha;
            var mr = f.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { matCaule, matPetala, matMiolo };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        // brilho fraco (de noite dá para ver de longe) e esporos subindo
        var luz = new GameObject("Brilho").AddComponent<Light>();
        luz.transform.SetParent(raiz.transform, false);
        luz.transform.localPosition = Vector3.up * 0.8f;
        luz.type = LightType.Point; luz.range = 7f; luz.intensity = 1.1f; luz.color = new Color(0.62f, 0.25f, 0.95f);
        luz.shadows = LightShadows.None;
        Esporos(raiz.transform);
    }

    private static void Materiais()
    {
        if (matPetala != null) return;
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        Material Novo(Color c, Color emissao, bool dupla)
        {
            var m = new Material(lit);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", 0.15f);
            if (emissao.maxColorComponent > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emissao); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            if (dupla) { m.SetFloat("_Cull", 0f); m.doubleSidedGI = true; }
            return m;
        }
        matCaule = Novo(new Color(0.16f, 0.24f, 0.12f), Color.black, true);
        matPetala = Novo(new Color(0.55f, 0.2f, 0.85f), new Color(0.28f, 0.06f, 0.45f), true);
        matMiolo = Novo(new Color(0.95f, 0.85f, 0.4f), new Color(0.25f, 0.2f, 0.05f), true);
    }

    // uma flor: caule em cruz, seis pétalas inclinadas e o miolo (três submalhas)
    private static Mesh MalhaFlor()
    {
        if (malhaFlor != null) return malhaFlor;
        var v = new List<Vector3>(); var nrm = new List<Vector3>(); var uv = new List<Vector2>();
        var caule = new List<int>(); var petala = new List<int>(); var miolo = new List<int>();
        void Quad(List<int> tri, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            var n = Vector3.Cross(b - a, d - a).normalized;
            for (int k = 0; k < 4; k++) nrm.Add(n);
            uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.one); uv.Add(Vector2.up);
            tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        const float alt = 0.42f, w = 0.012f;
        Quad(caule, new Vector3(-w, 0f, 0f), new Vector3(w, 0f, 0f), new Vector3(w, alt, 0f), new Vector3(-w, alt, 0f));
        Quad(caule, new Vector3(0f, 0f, -w), new Vector3(0f, 0f, w), new Vector3(0f, alt, w), new Vector3(0f, alt, -w));
        // uma folha no caule
        Quad(caule, new Vector3(0f, 0.12f, 0f), new Vector3(0.09f, 0.17f, 0.02f), new Vector3(0.11f, 0.2f, 0f), new Vector3(0.02f, 0.15f, 0f));
        Vector3 topo = new Vector3(0f, alt, 0f);
        for (int k = 0; k < 6; k++)
        {
            var rot = Quaternion.Euler(-28f, k * 60f, 0f);
            Vector3 f = rot * Vector3.forward, s = rot * Vector3.right;
            Vector3 a = topo + s * 0.018f, b = topo - s * 0.018f;
            Vector3 c = topo + f * 0.11f - s * 0.032f, d = topo + f * 0.11f + s * 0.032f;
            Quad(petala, a, b, c, d);
        }
        Quad(miolo, topo + new Vector3(-0.02f, 0.006f, -0.02f), topo + new Vector3(0.02f, 0.006f, -0.02f), topo + new Vector3(0.02f, 0.006f, 0.02f), topo + new Vector3(-0.02f, 0.006f, 0.02f));
        malhaFlor = new Mesh { name = "Flor Violeta" };
        malhaFlor.SetVertices(v); malhaFlor.SetNormals(nrm); malhaFlor.SetUVs(0, uv);
        malhaFlor.subMeshCount = 3;
        malhaFlor.SetTriangles(caule, 0); malhaFlor.SetTriangles(petala, 1); malhaFlor.SetTriangles(miolo, 2);
        malhaFlor.RecalculateBounds();
        return malhaFlor;
    }

    private static void Esporos(Transform pai)
    {
        if (matEsporo == null)
        {
            var baseMat = Resources.Load<Material>("Particulas/Poeira");
            if (baseMat != null) matEsporo = new Material(baseMat);
            else { var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit"); if (sh != null) matEsporo = new Material(sh); }
        }
        if (matEsporo == null) return;
        var go = new GameObject("Esporos");
        go.transform.SetParent(pai, false);
        go.transform.localPosition = Vector3.up * 0.3f;
        go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.duration = 5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
        main.gravityModifier = -0.012f;
        main.startColor = new Color(0.72f, 0.4f, 1f, 0.75f);
        main.maxParticles = 90;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission; em.rateOverTime = 14f;
        var sh2 = ps.shape; sh2.shapeType = ParticleSystemShapeType.Circle; sh2.radius = 3.2f;
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var ruido = ps.noise; ruido.enabled = true; ruido.strength = 0.25f; ruido.frequency = 0.4f;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = matEsporo;
        ps.Play();
    }

    // ------------------------------------------------------------------ tosse (feita na hora)

    private static AudioClip clipTosse;

    private static AudioClip Tosse()
    {
        if (clipTosse != null) return clipTosse;
        const int taxa = 44100;
        var r = new System.Random(31);
        var d = new float[(int)(0.75f * taxa)];
        float lp = 0f, lp2 = 0f;
        float[] inicio = { 0f, 0.24f, 0.46f };
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)taxa;
            float env = 0f;
            foreach (var s in inicio)
            {
                float u = t - s;
                if (u < 0f || u > 0.22f) continue;
                env = Mathf.Max(env, Mathf.Min(1f, u / 0.012f) * Mathf.Exp(-u / 0.06f) * (s == 0f ? 1f : 0.75f));
            }
            float ruido = (float)(r.NextDouble() * 2 - 1);
            lp += (ruido - lp) * 0.28f;
            lp2 += (lp - lp2) * 0.35f;
            // voz rouca: um pouco de grave junto com o ar
            float voz = Mathf.Sin(2f * Mathf.PI * (140f + 30f * Mathf.Sin(t * 9f)) * t) * 0.25f;
            d[i] = (lp2 * 2.2f + voz) * env;
        }
        float max = d.Max(x => Mathf.Abs(x));
        if (max > 0f) for (int i = 0; i < d.Length; i++) d[i] = d[i] / max * 0.9f;
        clipTosse = AudioClip.Create("Tosse", d.Length, 1, taxa, false);
        clipTosse.SetData(d, 0);
        return clipTosse;
    }
}

/// <summary>
/// A máscara de gás do Cândido: vestir pela mochila (precisa ter uma). Vestida, o ar das flores violeta não
/// faz mal; a tela ganha a borda escura do visor e a máscara aparece no rosto dele.
/// </summary>
public static class MascaraDeGas
{
    public static bool Vestida { get; private set; }
    public static event System.Action<bool> Mudou;
    private static GameObject noRosto;

    public static void Vestir(bool vestir)
    {
        if (vestir && (PlayerInventory.Instance == null || PlayerInventory.Instance.GetQuantity("mascara") <= 0)) return;
        if (vestir == Vestida) return;
        Vestida = vestir;
        SonsDoMundo.Tocar2D(SonsDoMundo.Mascara, 0.75f);
        Narrador.Falar(vestir ? "Máscara no rosto. O ar fica pesado... mas limpo." : "Tirei a máscara.");
        Rosto(vestir);
        Mudou?.Invoke(vestir);
    }

    /// <summary>Volta ao normal (morreu, recomeçou, carregou outra cena).</summary>
    public static void Zerar()
    {
        Vestida = false;
        if (noRosto != null) Object.Destroy(noRosto);
        noRosto = null;
    }

    // a máscara presa no osso da cabeça do corpo do Cândido
    private static void Rosto(bool por)
    {
        if (noRosto != null) Object.Destroy(noRosto);
        noRosto = null;
        if (!por) return;
        var jogador = GameObject.FindWithTag("Player");
        var src = Resources.Load<GameObject>("Itens/Mascara de Gas");
        if (jogador == null || src == null) return;
        var cabeca = jogador.GetComponentsInChildren<Transform>(true)
            .FirstOrDefault(t => { string n = t.name.ToLowerInvariant(); return n == "head" || n.EndsWith(":head") || n == "spine.006"; });
        if (cabeca == null) return;
        noRosto = Object.Instantiate(src);
        noRosto.name = "Mascara no rosto";
        foreach (var c in noRosto.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        foreach (var mb in noRosto.GetComponentsInChildren<MonoBehaviour>()) Object.Destroy(mb);
        // tamanho de uma máscara (uns 24 cm) e de frente para onde o Cândido olha
        var rs = noRosto.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        float maior = Mathf.Max(b.size.x, b.size.y, b.size.z);
        if (maior > 0f) noRosto.transform.localScale *= 0.24f / maior;
        noRosto.transform.rotation = Quaternion.LookRotation(jogador.transform.forward, Vector3.up) * src.transform.rotation;
        b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        Vector3 alvo = cabeca.position + jogador.transform.forward * 0.065f + Vector3.up * 0.075f;
        noRosto.transform.position += alvo - b.center;
        noRosto.transform.SetParent(cabeca, true);
        foreach (var r in rs) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
