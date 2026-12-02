using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Obstáculo nos trilhos (GDD: eventos ferroviários). O trem freia sozinho antes dele e só segue
/// depois que o Cândido desce e resolve: árvore caída (machado corta rápido; sem machado, arrastar
/// gasta fôlego e ela vai girando para fora da linha a cada puxão), deslizamento de pedras (cada pedra
/// é jogada para fora da linha e fica lá), cervos parados na linha (espantar) ou lobos (atacam: matar
/// ou levar eles para longe da linha).
/// </summary>
public class EventoFerrovia : Interagivel, IAtingivel
{
    public enum Tipo { ArvoreCaida, Pedras, Animais, Lobos }

    public Tipo tipo = Tipo.ArvoreCaida;
    [Tooltip("Posição no trilho (0 = começo, 1 = fim).")]
    [Range(0f, 1f)] public float t;
    [Tooltip("Marca do save: já resolvido.")]
    public string flag = "";
    public int vezesSemFerramenta = 8;
    public int golpesDeMachado = 3;
    public float folegoPorVez = 14f;
    [Tooltip("Pedras que o Cândido joga para fora da linha, uma por vez.")]
    public Transform[] partes;
    [Tooltip("Quantos bichos aparecem (cervos ou lobos).")]
    public int animais = 3;
    [Tooltip("Quanto a árvore gira em volta da base até sair da linha (graus).")]
    public float giroDaArvore = 80f;
    [Tooltip("Quanto a árvore escorrega para fora da linha enquanto gira (m), para a copa não ficar nos trilhos.")]
    public float arrasteDaArvore = 3.2f;

    public static readonly List<EventoFerrovia> Todos = new List<EventoFerrovia>();

    public bool Resolvido => resolvido || (!string.IsNullOrEmpty(flag) && GameFlags.Has(flag));
    public bool Vivo => !Resolvido && tipo == Tipo.ArvoreCaida;

    private bool resolvido, avisou, mexendo;
    private int feitos;
    private float girado, sentido = 1f;
    private readonly List<Animal> bichos = new List<Animal>();

    private bool TemMachado => PlayerInventory.Instance != null && PlayerInventory.Instance.GetQuantity("machado") > 0;
    private bool SaoBichos => tipo == Tipo.Animais || tipo == Tipo.Lobos;

    public override string Texto
    {
        get
        {
            switch (tipo)
            {
                case Tipo.ArvoreCaida:
                    return TemMachado ? $"CORTAR A ÁRVORE ({feitos}/{golpesDeMachado})" : $"ARRASTAR A ÁRVORE ({feitos}/{vezesSemFerramenta})";
                case Tipo.Pedras:
                    return $"TIRAR AS PEDRAS ({feitos}/{Mathf.Max(1, partes != null ? partes.Length : vezesSemFerramenta)})";
                case Tipo.Lobos:
                    return "LOBOS NA LINHA";
                default:
                    return "ESPANTAR OS BICHOS";
            }
        }
    }

    // lobo não se espanta no grito: não tem o que apertar
    public override bool Disponivel => base.Disponivel && !Resolvido && !mexendo && tipo != Tipo.Lobos;
    public override float Prioridade => 0.5f;

    private void OnEnable() => Todos.Add(this);
    private void OnDisable() => Todos.Remove(this);

    private void Start()
    {
        sentido = (Mathf.Abs(transform.position.x * 13.1f + transform.position.z * 7.7f) % 2f) < 1f ? 1f : -1f;
        if (Resolvido) { Limpar(true); return; }
        if (SaoBichos) StartCoroutine(PorBichos());
    }

    private TrainInteraction trem;

    private void Update()
    {
        if (avisou || Resolvido) return;
        if (trem == null) trem = FindFirstObjectByType<TrainInteraction>();
        // o trem parou perto (pelo freio automático): avisa o que tem na frente
        if (trem != null && trem.VelocidadeAtual < 0.01f && trem.PosicaoNoTrilho < t && (trem.transform.position - transform.position).sqrMagnitude < 45f * 45f && trem.IsInsideTrain)
            TremParou();
    }

    /// <summary>A posição no trilho do primeiro obstáculo à frente (ou 2 se não tem nenhum).</summary>
    public static float ProximoBloqueio(float tAtual, out EventoFerrovia evento)
    {
        evento = null;
        float melhor = 2f;
        foreach (var e in Todos)
            if (e != null && !e.Resolvido && e.t > tAtual - 0.0005f && e.t < melhor) { melhor = e.t; evento = e; }
        return melhor;
    }

    /// <summary>O trem parou diante do obstáculo.</summary>
    public void TremParou()
    {
        if (avisou) return;
        avisou = true;
        switch (tipo)
        {
            case Tipo.ArvoreCaida: Narrador.Falar(TemMachado ? "Uma árvore caída nos trilhos. O machado resolve." : "Uma árvore caída nos trilhos... sem machado vai ser no braço."); break;
            case Tipo.Pedras: Narrador.Falar("Deslizamento. Pedra pra todo lado nos trilhos."); break;
            case Tipo.Lobos: Narrador.Falar("Lobos. Em cima da linha, me olhando... vou ter que dar um jeito neles."); break;
            default: Narrador.Falar("Bichos parados na linha. Preciso espantar eles."); break;
        }
        Objetivos.Adicionar(flag, tipo == Tipo.ArvoreCaida ? "Tirar a árvore dos trilhos" : tipo == Tipo.Pedras ? "Limpar as pedras dos trilhos" : tipo == Tipo.Lobos ? "Livrar a linha dos lobos" : "Espantar os animais da linha");
    }

    // golpe de machado (ou de qualquer arma corpo a corpo) na árvore
    public void Atingir(float dano, Vector3 origem, string arma)
    {
        if (Resolvido || tipo != Tipo.ArvoreCaida) return;
        if (arma == "machado") { Lascar(); Avancar(golpesDeMachado); }
        else if (Time.frameCount % 2 == 0) Narrador.Falar("Assim não vai. Precisa de um machado... ou arrastar.");
    }

    public override void Interagir()
    {
        if (Resolvido) return;
        if (tipo == Tipo.Animais) { Animal.Barulho(transform.position, 30f); return; }
        if (tipo == Tipo.Lobos) return;
        VirarJogador();
        if (tipo == Tipo.ArvoreCaida && TemMachado)
        {
            var corpo = FindFirstObjectByType<CorpoAnimado>();
            if (corpo != null) corpo.Golpe("machado");
            Lascar();
            Avancar(golpesDeMachado);
            return;
        }

        var j = PlayerStats.Instance != null ? PlayerStats.Instance.Jogador : null;
        if (j != null && j.staminaAtual < folegoPorVez) { Narrador.Falar("Sem fôlego... um minuto."); return; }
        if (j != null) j.staminaAtual -= folegoPorVez;
        int total = tipo == Tipo.Pedras && partes != null && partes.Length > 0 ? partes.Length : vezesSemFerramenta;
        if (tipo == Tipo.Pedras && partes != null && feitos < partes.Length && partes[feitos] != null) StartCoroutine(Arremessar(partes[feitos], 0.75f));
        if (tipo == Tipo.ArvoreCaida && feitos + 1 < total) StartCoroutine(GirarArvore(giroDaArvore / total, 0.6f, false)); // cada puxão tira um pouco
        Avancar(total);
    }

    private void Avancar(int total)
    {
        feitos++;
        ArmasDoJogador.MarcarCombate(0f); // esforço não conta para a sanidade, só segura o trem parado
        if (feitos >= total) { Resolver(); return; }
        if (feitos == total - 1) Narrador.Falar("Mais uma...");
    }

    private void Resolver()
    {
        resolvido = true;
        if (!string.IsNullOrEmpty(flag)) GameFlags.Set(flag);
        Narrador.Falar(tipo == Tipo.ArvoreCaida ? "Pronto. Caminho livre." : tipo == Tipo.Pedras ? "Limpo. Dá pra passar." : tipo == Tipo.Lobos ? "Acabou. A linha tá livre... por enquanto." : "Foram embora. Linha livre.");
        Limpar(false);
    }

    private void Limpar(bool jaEstava)
    {
        var bc = GetComponent<BoxCollider>();
        if (bc != null) bc.enabled = false;
        switch (tipo)
        {
            case Tipo.ArvoreCaida:
                // a árvore termina de sair (caindo para o lado da linha) e fica ali
                if (jaEstava) GirarAgora(giroDaArvore - girado);
                else StartCoroutine(GirarArvore(giroDaArvore - girado, 1.1f, true));
                break;
            case Tipo.Pedras:
                if (jaEstava && partes != null)
                    for (int i = 0; i < partes.Length; i++) if (partes[i] != null) partes[i].position = LugarDaPedra(partes[i], i);
                break;
            default:
                // os bichos seguem a vida deles (fugindo ou mortos); num save carregado não tem nada
                if (jaEstava) gameObject.SetActive(false);
                break;
        }
    }

    // ------------------------------------------------------------ árvore

    private Transform Arvore()
    {
        foreach (Transform c in transform)
            if (c.name != "Zona sem Arvores" && c.GetComponentInChildren<Renderer>(true) != null) return c;
        return null;
    }

    // a base do tronco fica no chão de um lado dos trilhos (o montador deixa ela 2,2 m para a esquerda);
    // conforme a árvore sai, a base também vai sendo arrastada para fora
    private float Arrastado(float graus) => arrasteDaArvore * Mathf.Clamp01(graus / Mathf.Max(1f, giroDaArvore));

    // gira em volta da base e escorrega para fora, mantendo a proporção entre os dois
    private void Mover(Transform a, float de, float ate)
    {
        var pivo = transform.position - transform.right * (2.2f + Arrastado(de));
        a.RotateAround(pivo, Vector3.up, (ate - de) * sentido);
        a.position -= transform.right * (Arrastado(ate) - Arrastado(de));
    }

    private void GirarAgora(float graus)
    {
        var a = Arvore();
        if (a == null) return;
        Mover(a, girado, girado + graus);
        girado += graus;
    }

    private IEnumerator GirarArvore(float graus, float tempo, bool final)
    {
        var a = Arvore();
        if (a == null) yield break;
        mexendo = true;
        float feito = 0f, g0 = girado;
        for (float k = 0f; k < 1f; k += Time.deltaTime / tempo)
        {
            // puxão: começa devagar e solta; no final cai mais rápido (peso da copa)
            float e = final ? k * k : Mathf.SmoothStep(0f, 1f, k);
            float alvo = graus * e;
            Mover(a, g0 + feito, g0 + alvo);
            feito = alvo;
            if (Random.value < Time.deltaTime * 6f) Poeira.Soltar(PontaDaArvore(a), 4, 0.5f);
            yield return null;
        }
        Mover(a, g0 + feito, g0 + graus);
        girado = g0 + graus;
        Poeira.Soltar(PontaDaArvore(a), final ? 22 : 8, final ? 1f : 0.6f);
        mexendo = false;
    }

    private Vector3 PontaDaArvore(Transform a)
    {
        var rs = a.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return transform.position;
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        var p = b.center; p.y = transform.position.y + 0.2f;
        return p;
    }

    // golpe de machado: lascas voando e o tronco treme um pouco no lugar
    private void Lascar()
    {
        Poeira.Lascas(transform.position + Vector3.up * 0.7f, 14);
        StartCoroutine(Tremer());
    }

    private IEnumerator Tremer()
    {
        var a = Arvore();
        if (a == null) yield break;
        var r0 = a.rotation;
        for (float k = 0f; k < 0.35f; k += Time.deltaTime)
        {
            float amp = 2.5f * (1f - k / 0.35f) * Mathf.Sin(k * 60f);
            a.rotation = Quaternion.AngleAxis(amp, transform.forward) * r0;
            yield return null;
        }
        a.rotation = r0;
    }

    // ------------------------------------------------------------ pedras

    // onde a pedra vai parar: fora da linha, do lado de que ela está mais perto
    private Vector3 LugarDaPedra(Transform p, int i)
    {
        float lado = Vector3.Dot(p.position - transform.position, transform.right) >= 0f ? 1f : -1f;
        if (Mathf.Abs(Vector3.Dot(p.position - transform.position, transform.right)) < 0.3f) lado = i % 2 == 0 ? 1f : -1f;
        var alvo = transform.position + transform.right * lado * (3f + (i % 3) * 0.6f) + transform.forward * ((i % 5) - 2f) * 0.5f;
        var ter = Terrain.activeTerrain;
        float chao = ter != null ? ter.SampleHeight(alvo) + ter.transform.position.y : transform.position.y;
        var rs = p.GetComponentsInChildren<Renderer>();
        float meia = 0.3f;
        if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); meia = p.position.y - b.min.y; }
        alvo.y = chao + meia * 0.85f;
        return alvo;
    }

    // a pedra sobe um pouco (o Cândido levanta), voa num arco girando e cai fora da linha, com poeira
    private IEnumerator Arremessar(Transform pedra, float tempo)
    {
        mexendo = true;
        int i = System.Array.IndexOf(partes, pedra);
        Vector3 de = pedra.position, para = LugarDaPedra(pedra, Mathf.Max(0, i));
        var r0 = pedra.rotation;
        var eixo = Vector3.Cross(Vector3.up, (para - de).normalized);
        float altura = 0.9f + Vector3.Distance(de, para) * 0.15f;
        for (float k = 0f; k < 1f; k += Time.deltaTime / tempo)
        {
            var p = Vector3.Lerp(de, para, k);
            p.y += Mathf.Sin(k * Mathf.PI) * altura;
            pedra.position = p;
            pedra.rotation = Quaternion.AngleAxis(300f * k, eixo) * r0;
            yield return null;
        }
        pedra.position = para;
        Poeira.Soltar(para, 12, 0.7f);
        mexendo = false;
    }

    private void VirarJogador()
    {
        var j = GameObject.FindWithTag("Player");
        if (j == null) return;
        var d = Vector3.ProjectOnPlane(transform.position - j.transform.position, Vector3.up);
        if (d.sqrMagnitude > 0.01f) j.transform.rotation = Quaternion.LookRotation(d.normalized);
    }

    // ------------------------------------------------------------ bichos

    // cervos parados na linha (somem com barulho) ou lobos (atacam); resolvido quando não tem mais nenhum perto
    private IEnumerator PorBichos()
    {
        var sp = FindFirstObjectByType<SpawnerDeAnimais>();
        string especie = tipo == Tipo.Lobos ? "lobo" : "cervo";
        float raioLivre = tipo == Tipo.Lobos ? 22f : 9f;
        while (!Resolvido)
        {
            yield return new WaitForSeconds(0.5f);
            var jog = GameObject.FindWithTag("Player");
            if (jog == null || sp == null) continue;
            float distJog = Vector3.Distance(jog.transform.position, transform.position);
            bichos.RemoveAll(b => b == null);

            // os bichos só aparecem quando o Cândido (ou o trem) se aproxima
            if (bichos.Count == 0)
            {
                if (distJog > 120f) continue;
                for (int i = 0; i < animais; i++)
                {
                    var pos = transform.position + transform.right * Random.Range(-2.5f, 2.5f) + transform.forward * Random.Range(-2f, 2f);
                    var ter = Terrain.activeTerrain;
                    if (ter != null) pos.y = ter.SampleHeight(pos) + ter.transform.position.y;
                    var go = sp.Criar(especie, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                    var a = go != null ? go.GetComponent<Animal>() : null;
                    if (a == null) continue;
                    if (tipo == Tipo.Animais) a.distVer = 7f;
                    bichos.Add(a);
                }
                if (bichos.Count == 0) { yield return new WaitForSeconds(2f); continue; }
                continue;
            }

            bool algum = false;
            foreach (var b in bichos)
                if (b.Vivo && (b.transform.position - transform.position).sqrMagnitude < raioLivre * raioLivre) { algum = true; break; }
            if (!algum) Resolver();
        }
    }
}
