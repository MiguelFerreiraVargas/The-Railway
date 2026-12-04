using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Splines;
using UnityEngine.UI;

/// <summary>
/// Mapa da região (tecla M), como um mapa de papel anotado a lápis pelo Cândido: a imagem de cima do
/// terreno (feita no editor pelo MapaBuilder) e, por cima, a grade com as coordenadas, o trilho do
/// INÍCIO à BASE DO RÁDIO com os marcos de quilômetro e o trecho já percorrido em vermelho, o nome de
/// cada casa (riscado depois de vasculhada), as flores violeta já vistas, os montes de carvão
/// (laranja = ainda tem, com quantas pedras), as páginas de Stephenson não lidas, o trem e o Cândido.
/// Ao lado, a legenda com as contagens e quanto falta de trilho. O jogo não pausa com o mapa aberto.
/// </summary>
public class MapaDoMundo : MonoBehaviour
{
    [Tooltip("Imagem de cima do terreno (Assets/Textures/Mapa/MapaDoMundo.png).")]
    public Texture2D imagem;
    [Tooltip("Canto do terreno no mundo (x, z) e tamanho coberto pela imagem (m).")]
    public Vector2 mundoMin;
    public Vector2 mundoTamanho = new Vector2(1000f, 1000f);
    public TMP_FontAsset fonte;
    public Key tecla = Key.M;
    [Tooltip("Lado do mapa na tela (em pixels de uma tela 1920x1080).")]
    public float tamanho = 860f;

    /// <summary>Se o mapa está aberto agora.</summary>
    public static bool Aberto { get; private set; }
    public static MapaDoMundo Instance { get; private set; }

    public const string FlagVisitou = "mapa.visitou.";
    public const string FlagFlores = "mapa.flores.";

    private static readonly Color CorCarvao = new Color(1f, 0.55f, 0.12f);
    private static readonly Color CorVazio = new Color(0.45f, 0.42f, 0.38f);
    private static readonly Color CorTinta = new Color(0.18f, 0.12f, 0.07f);
    private static readonly Color CorLapis = new Color(0.62f, 0.1f, 0.07f);
    private static readonly Color CorTrem = new Color(0.62f, 0.12f, 0.08f);
    private static readonly Color CorJogador = new Color(0.1f, 0.45f, 0.95f);
    private static readonly Color CorPagina = new Color(0.97f, 0.94f, 0.82f);
    private static readonly Color CorVioleta = new Color(0.58f, 0.22f, 0.85f);
    private static readonly Color CorTexto = new Color(0.93f, 0.86f, 0.7f);
    private static readonly Color CorTextoFraco = new Color(0.72f, 0.65f, 0.52f);

    private CanvasGroup grupo;
    private RectTransform areaMapa, camadaTrilho;
    private RectTransform marcaJogador, marcaTrem, marcaBase, nomeBase;
    private TMP_Text rodape, contaCarvao, contaPaginas, contaCasas, contaFlores, faltaTrilho;
    private readonly List<(MonteDeCarvao monte, RectTransform rt, Image cor, TMP_Text texto)> marcas = new List<(MonteDeCarvao, RectTransform, Image, TMP_Text)>();
    private readonly List<(Jornal pagina, RectTransform rt)> marcasPaginas = new List<(Jornal, RectTransform)>();
    private readonly List<(Estrutura casa, TMP_Text nome)> nomesCasas = new List<(Estrutura, TMP_Text)>();
    private readonly List<(int i, RectTransform rt)> marcasFlores = new List<(int, RectTransform)>();
    private readonly List<RectTransform> percorrido = new List<RectTransform>();
    private readonly List<Vector3> pontosTrilho = new List<Vector3>();
    private float comprimentoTrilho;
    private Sprite circulo, seta, anel;
    private Transform trem;
    private TrainInteraction tremInfo;
    private float alvo, proximaChecagem;
    private bool montouTrilho;

    private void Awake()
    {
        Instance = this;
        Aberto = false;
        circulo = Circulo();
        anel = Anel();
        seta = Seta();
        Montar();
    }

    private void OnDestroy()
    {
        if (Instance == this) { Instance = null; Aberto = false; }
    }

    private void Update()
    {
        bool bloqueado = Cutscene.Ativa || PauseMenu.IsPaused || Leitura.Aberta;
        if (!bloqueado && Keyboard.current != null && Keyboard.current[tecla].wasPressedThisFrame)
        {
            alvo = alvo > 0.5f ? 0f : 1f;
            SonsDoMundo.Tocar2D(SonsDoMundo.Papel, 0.5f);
        }
        if (bloqueado) alvo = 0f;
        Aberto = alvo > 0.5f;

        // o que o Cândido já viu fica anotado no mapa (casas vasculhadas, flores violeta)
        if (Time.time >= proximaChecagem)
        {
            proximaChecagem = Time.time + 0.5f;
            Anotar();
        }

        grupo.alpha = Mathf.MoveTowards(grupo.alpha, alvo, Time.unscaledDeltaTime * 6f);
        if (grupo.alpha > 0.001f) Atualizar();
    }

    /// <summary>Abre ou fecha (para testes e outros scripts).</summary>
    public void Mostrar(bool abrir)
    {
        alvo = abrir ? 1f : 0f;
        Aberto = abrir;
    }

    private void Anotar()
    {
        var casa = Estrutura.ComJogador;
        if (casa != null && !GameFlags.Has(FlagVisitou + casa.name)) GameFlags.Set(FlagVisitou + casa.name);
        var v = VirusVioleta.Instance;
        var jog = GameObject.FindWithTag("Player");
        if (v != null && jog != null)
            for (int i = 0; i < v.Canteiros.Count; i++)
                if (!GameFlags.Has(FlagFlores + i) && Vector3.Distance(jog.transform.position, v.Canteiros[i]) < 45f) GameFlags.Set(FlagFlores + i);
    }

    // ------------------------------------------------------------ marcas

    private void Atualizar()
    {
        var jogGo = GameObject.FindWithTag("Player");
        Vector3 jogador = jogGo != null ? jogGo.transform.position : Camera.main != null ? Camera.main.transform.position : Vector3.zero;
        var perto = MonteDeCarvao.MaisPerto(jogador, out float dist);

        if (!montouTrilho) MontarTrilho();
        if (marcas.Count != MonteDeCarvao.Todos.Count) RefazerMontes();
        int paginas = 0;
        foreach (var j in Jornal.Todos) if (j != null && j.PaginaStephenson) paginas++;
        if (marcasPaginas.Count != paginas) RefazerPaginas();
        if (nomesCasas.Count == 0) RefazerCasas();
        var v = VirusVioleta.Instance;
        if (v != null && marcasFlores.Count != v.Canteiros.Count) RefazerFlores(v);

        // páginas não lidas
        var maisPerto = Jornal.PaginaMaisPerto(jogador, out _);
        int faltamPaginas = 0;
        foreach (var (pag, rt) in marcasPaginas)
        {
            if (pag == null) continue;
            rt.gameObject.SetActive(!pag.Lido);
            if (!pag.Lido) faltamPaginas++;
            rt.anchoredPosition = NoMapa(pag.transform.position);
            rt.localScale = Vector3.one * (pag == maisPerto ? 1f + 0.3f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) : 1f);
        }

        // montes de carvão
        int comCarvao = 0;
        foreach (var (monte, rt, cor, texto) in marcas)
        {
            if (monte == null) continue;
            rt.anchoredPosition = NoMapa(monte.transform.position);
            bool tem = monte.TemCarvao;
            if (tem) comCarvao++;
            cor.color = tem ? CorCarvao : CorVazio;
            int pedras = monte.Pedras;
            texto.text = pedras < 0 ? "" : pedras.ToString();
            rt.localScale = Vector3.one * (monte == perto ? 1f + 0.25f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) : 1f);
        }

        // casas: riscadas depois de vasculhadas
        int vasculhadas = 0;
        foreach (var (casa, nome) in nomesCasas)
        {
            if (casa == null) continue;
            bool foi = GameFlags.Has(FlagVisitou + casa.name);
            if (foi) vasculhadas++;
            string n = NomeBonito(casa.name);
            nome.text = foi ? $"<s>{n}</s>" : n;
            nome.color = foi ? new Color(CorTinta.r, CorTinta.g, CorTinta.b, 0.55f) : CorTinta;
        }

        // flores violeta já vistas
        int flores = 0;
        foreach (var (i, rt) in marcasFlores)
        {
            bool viu = GameFlags.Has(FlagFlores + i);
            rt.gameObject.SetActive(viu);
            if (viu) flores++;
        }

        // trem, trecho percorrido e quanto falta
        if (trem == null)
        {
            tremInfo = FindFirstObjectByType<TrainInteraction>();
            if (tremInfo != null) trem = tremInfo.transform;
        }
        float tTrem = tremInfo != null ? tremInfo.PosicaoNoTrilho : 0f;
        if (trem != null)
        {
            marcaTrem.anchoredPosition = NoMapa(trem.position);
            marcaTrem.localEulerAngles = new Vector3(0f, 0f, -Rumo(trem.forward));
        }
        int feitos = Mathf.RoundToInt(tTrem * percorrido.Count);
        for (int i = 0; i < percorrido.Count; i++) percorrido[i].gameObject.SetActive(i < feitos);

        var baseFinal = ChegadaBase.Instance;
        marcaBase.gameObject.SetActive(baseFinal != null);
        nomeBase.gameObject.SetActive(baseFinal != null);
        if (baseFinal != null)
        {
            marcaBase.anchoredPosition = NoMapa(baseFinal.transform.position);
            nomeBase.anchoredPosition = marcaBase.anchoredPosition + new Vector2(16f, 18f);
        }
        if (jogGo != null)
        {
            marcaJogador.anchoredPosition = NoMapa(jogador);
            var cam = Camera.main;
            Vector3 frente = jogGo.transform.forward;
            if (frente.sqrMagnitude < 0.01f && cam != null) frente = cam.transform.forward;
            marcaJogador.localEulerAngles = new Vector3(0f, 0f, -Rumo(frente));
        }

        // legenda e rodapé
        contaCarvao.text = $"carvão  <color=#{ColorUtility.ToHtmlStringRGB(CorTextoFraco)}>{comCarvao} montes</color>";
        contaPaginas.text = faltamPaginas > 0 ? $"páginas de Stephenson  <color=#{ColorUtility.ToHtmlStringRGB(CorTextoFraco)}>faltam {faltamPaginas}</color>" : "páginas de Stephenson  <color=#9fd07a>todas lidas</color>";
        contaCasas.text = $"casas  <color=#{ColorUtility.ToHtmlStringRGB(CorTextoFraco)}>{vasculhadas}/{nomesCasas.Count} vasculhadas</color>";
        contaFlores.text = $"flores violeta  <color=#{ColorUtility.ToHtmlStringRGB(CorTextoFraco)}>{(flores == 0 ? "nenhuma vista" : flores == 1 ? "1 vista" : flores + " vistas")}</color>";
        if (comprimentoTrilho > 0f)
        {
            float falta = (1f - tTrem) * comprimentoTrilho;
            faltaTrilho.text = falta < 30f ? "o trem chegou ao fim da linha" : $"faltam <b>{(falta / 1000f).ToString("0.0")} km</b> de trilho até a base";
        }
        else faltaTrilho.text = "";
        rodape.text = perto != null
            ? $"carvão mais perto: {Mathf.RoundToInt(dist / 10f) * 10} m (piscando)"
            : "não sobrou carvão nos montes conhecidos";
        if (maisPerto != null) rodape.text += "     ·     página mais perto piscando";
    }

    private static string NomeBonito(string n)
    {
        n = n.Replace("Vagao", "Vagão").Replace("Estacao", "Estação").Replace("Agua", "Água");
        return n;
    }

    // ------------------------------------------------------------ montagem das marcas

    private void MontarTrilho()
    {
        montouTrilho = true;
        var tremDaLinha = tremInfo != null ? tremInfo : FindFirstObjectByType<TrainInteraction>();
        SplineContainer spline = tremDaLinha != null && tremDaLinha.splineAnimate != null ? tremDaLinha.splineAnimate.Container : null;
        if (spline == null) spline = FindFirstObjectByType<SplineContainer>();
        if (spline == null) return;
        comprimentoTrilho = spline.CalculateLength();
        const int n = 220;
        pontosTrilho.Clear();
        for (int i = 0; i <= n; i++) pontosTrilho.Add(spline.EvaluatePosition(i / (float)n));

        // trecho já percorrido: traço vermelho de lápis por cima do trilho
        for (int i = 0; i < n; i++)
        {
            Vector2 a = NoMapa(pontosTrilho[i]), b = NoMapa(pontosTrilho[i + 1]);
            var seg = NovoRect("Percorrido", camadaTrilho, new Vector2(Vector2.Distance(a, b) + 2f, 5f));
            seg.anchoredPosition = (a + b) * 0.5f;
            seg.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
            seg.gameObject.AddComponent<Image>().color = new Color(CorLapis.r, CorLapis.g, CorLapis.b, 0.85f);
            seg.gameObject.SetActive(false);
            percorrido.Add(seg);
        }

        // marcos de quilômetro ao longo da linha
        float km = 1000f;
        for (float m = km; m < comprimentoTrilho - 150f; m += km)
        {
            var p = spline.EvaluatePosition(m / comprimentoTrilho);
            var tan = (Vector3)spline.EvaluateTangent(m / comprimentoTrilho);
            Vector2 pos = NoMapa(p);
            Vector2 dir = new Vector2(tan.x, tan.z).normalized;
            Vector2 lado = new Vector2(-dir.y, dir.x);
            var traco = NovoRect("Marco", camadaTrilho, new Vector2(16f, 3f));
            traco.anchoredPosition = pos;
            traco.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(lado.y, lado.x) * Mathf.Rad2Deg);
            traco.gameObject.AddComponent<Image>().color = CorTinta;
            var t = NovoTexto("km", camadaTrilho, $"km {Mathf.RoundToInt(m / 1000f)}", 15f, TextAlignmentOptions.Center, CorTinta);
            t.rectTransform.sizeDelta = new Vector2(60f, 18f);
            t.rectTransform.anchoredPosition = pos + lado * 20f;
            t.fontStyle = FontStyles.Bold;
        }

        // começo da linha
        Vector2 ini = NoMapa(pontosTrilho[0]);
        var bolinha = NovoRect("Inicio", camadaTrilho, new Vector2(16f, 16f));
        bolinha.anchoredPosition = ini;
        var ib = bolinha.gameObject.AddComponent<Image>(); ib.sprite = anel; ib.color = CorTinta;
        var ti = NovoTexto("Inicio", camadaTrilho, "INÍCIO", 16f, TextAlignmentOptions.Center, CorTinta);
        ti.rectTransform.sizeDelta = new Vector2(80f, 20f);
        ti.rectTransform.anchoredPosition = ini + new Vector2(0f, -18f);
        ti.fontStyle = FontStyles.Bold;
    }

    private void RefazerCasas()
    {
        foreach (var e in FindObjectsByType<Estrutura>(FindObjectsSortMode.None))
        {
            if (e == null || e.GetComponentInParent<TrainInteraction>() != null) continue;
            Vector2 p = NoMapa(e.transform.position);
            // perto da borda direita o nome vai para a esquerda da casa
            bool esquerda = p.x > tamanho * 0.5f - 150f;
            var t = NovoTexto("Casa", areaMapa, NomeBonito(e.name), 17f, esquerda ? TextAlignmentOptions.Right : TextAlignmentOptions.Left, CorTinta);
            t.rectTransform.sizeDelta = new Vector2(160f, 20f);
            t.rectTransform.pivot = new Vector2(esquerda ? 1f : 0f, 0.5f);
            t.rectTransform.anchoredPosition = p + new Vector2(esquerda ? -12f : 12f, -14f);
            t.fontStyle = FontStyles.Bold;
            // casa: quadradinho de tinta no lugar
            var q = NovoRect("Lugar", areaMapa, new Vector2(9f, 9f));
            q.anchoredPosition = p;
            q.gameObject.AddComponent<Image>().color = CorTinta;
            nomesCasas.Add((e, t));
        }
        PorCima();
    }

    private void RefazerFlores(VirusVioleta v)
    {
        foreach (var m in marcasFlores) if (m.rt != null) Destroy(m.rt.gameObject);
        marcasFlores.Clear();
        float px = tamanho / Mathf.Max(1f, mundoTamanho.x);
        for (int i = 0; i < v.Canteiros.Count; i++)
        {
            // área de perigo (o raio do aviso) e uma florzinha no meio
            float r = Mathf.Max(16f, v.raioAviso * px * 2f);
            var rt = NovoRect("Flores", areaMapa, new Vector2(r, r));
            rt.anchoredPosition = NoMapa(v.Canteiros[i]);
            var zona = rt.gameObject.AddComponent<Image>(); zona.sprite = circulo; zona.color = new Color(CorVioleta.r, CorVioleta.g, CorVioleta.b, 0.35f);
            var miolo = NovoRect("Flor", rt, new Vector2(9f, 9f));
            var im = miolo.gameObject.AddComponent<Image>(); im.sprite = circulo; im.color = CorVioleta;
            var t = NovoTexto("Nome", rt, "flores!", 13f, TextAlignmentOptions.Center, new Color(0.42f, 0.1f, 0.62f));
            t.rectTransform.sizeDelta = new Vector2(70f, 16f);
            t.rectTransform.anchoredPosition = new Vector2(0f, r * 0.5f + 8f);
            t.fontStyle = FontStyles.Bold;
            rt.gameObject.SetActive(false);
            marcasFlores.Add((i, rt));
        }
        PorCima();
    }

    private void RefazerPaginas()
    {
        foreach (var m in marcasPaginas) if (m.rt != null) Destroy(m.rt.gameObject);
        marcasPaginas.Clear();
        foreach (var j in Jornal.Todos)
        {
            if (j == null || !j.PaginaStephenson) continue;
            var rt = Folhinha("Pagina", areaMapa);
            marcasPaginas.Add((j, rt));
        }
        PorCima();
    }

    private RectTransform Folhinha(string nome, Transform pai)
    {
        // folhinha: retângulo claro com borda escura, um pouco girado
        var rt = NovoRect(nome, pai, new Vector2(16f, 20f));
        rt.gameObject.AddComponent<Image>().color = CorTinta;
        rt.localEulerAngles = new Vector3(0f, 0f, 12f);
        var dentro = NovoRect("Papel", rt, new Vector2(11f, 15f));
        dentro.gameObject.AddComponent<Image>().color = CorPagina;
        return rt;
    }

    private void RefazerMontes()
    {
        foreach (var m in marcas) if (m.rt != null) Destroy(m.rt.gameObject);
        marcas.Clear();
        foreach (var monte in MonteDeCarvao.Todos)
        {
            if (monte == null) continue;
            var rt = Monte("Monte", areaMapa, out var cor);
            var texto = NovoTexto("Pedras", rt, "", 17f, TextAlignmentOptions.Center, CorTinta);
            texto.rectTransform.sizeDelta = new Vector2(60f, 20f);
            texto.rectTransform.anchoredPosition = new Vector2(0f, 20f);
            texto.fontStyle = FontStyles.Bold;
            marcas.Add((monte, rt, cor, texto));
        }
        PorCima();
    }

    private RectTransform Monte(string nome, Transform pai, out Image cor)
    {
        // contorno escuro + bolinha colorida
        var rt = NovoRect(nome, pai, new Vector2(22f, 22f));
        var borda = rt.gameObject.AddComponent<Image>();
        borda.sprite = circulo; borda.color = CorTinta;
        var dentro = NovoRect("Cor", rt, new Vector2(15f, 15f));
        cor = dentro.gameObject.AddComponent<Image>();
        cor.sprite = circulo; cor.color = CorCarvao;
        return rt;
    }

    // trem, base e Cândido sempre por cima de tudo
    private void PorCima()
    {
        marcaBase.SetAsLastSibling();
        nomeBase.SetAsLastSibling();
        marcaTrem.SetAsLastSibling();
        marcaJogador.SetAsLastSibling();
    }

    private Vector2 NoMapa(Vector3 mundo)
    {
        float u = (mundo.x - mundoMin.x) / Mathf.Max(1f, mundoTamanho.x);
        float v = (mundo.z - mundoMin.y) / Mathf.Max(1f, mundoTamanho.y);
        u = Mathf.Clamp01(u); v = Mathf.Clamp01(v);
        return new Vector2((u - 0.5f) * tamanho, (v - 0.5f) * tamanho);
    }

    // ângulo de uma direção no chão, em graus, a partir do norte (+Z) no sentido horário
    private static float Rumo(Vector3 dir) => Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

    // ------------------------------------------------------------ montagem da tela

    private void Montar()
    {
        var raiz = new GameObject("Mapa (tela)");
        raiz.transform.SetParent(transform, false);
        var canvas = raiz.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        var escala = raiz.AddComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.referenceResolution = new Vector2(1920f, 1080f);
        escala.matchWidthOrHeight = 1f;
        grupo = raiz.AddComponent<CanvasGroup>();
        grupo.alpha = 0f; grupo.blocksRaycasts = false; grupo.interactable = false;

        var fundo = NovoRect("Fundo", raiz.transform, Vector2.zero);
        fundo.anchorMin = Vector2.zero; fundo.anchorMax = Vector2.one;
        fundo.gameObject.AddComponent<Image>().color = new Color(0.02f, 0.02f, 0.02f, 0.9f);

        // o papel: moldura escura, borda de papel e o mapa
        float x0 = 170f;
        var moldura = NovoRect("Moldura", raiz.transform, new Vector2(tamanho + 30f, tamanho + 30f));
        moldura.anchoredPosition = new Vector2(x0, 0f);
        moldura.localEulerAngles = new Vector3(0f, 0f, -1.2f); // papel solto em cima da mesa, não um painel
        moldura.gameObject.AddComponent<Image>().color = new Color(0.2f, 0.14f, 0.08f, 0.55f);
        var borda = NovoRect("Borda", moldura, new Vector2(tamanho + 14f, tamanho + 14f));
        borda.gameObject.AddComponent<Image>().color = new Color(0.78f, 0.7f, 0.52f);

        areaMapa = NovoRect("Mapa", moldura, new Vector2(tamanho, tamanho));
        var img = areaMapa.gameObject.AddComponent<RawImage>();
        img.texture = imagem;
        img.color = imagem != null ? new Color(1f, 0.97f, 0.9f) : new Color(0.8f, 0.72f, 0.56f);
        areaMapa.gameObject.AddComponent<RectMask2D>();

        Grade();
        camadaTrilho = NovoRect("Trilho", areaMapa, new Vector2(tamanho, tamanho));
        Bussola();
        Escala();

        // a base do rádio, no fim da linha
        marcaBase = NovoRect("Base", areaMapa, new Vector2(24f, 24f));
        var ib = marcaBase.gameObject.AddComponent<Image>();
        ib.color = new Color(0.75f, 0.1f, 0.08f);
        marcaBase.localEulerAngles = new Vector3(0f, 0f, 45f);
        var contornoBase = marcaBase.gameObject.AddComponent<UnityEngine.UI.Outline>();
        contornoBase.effectColor = CorTinta; contornoBase.effectDistance = new Vector2(2f, 2f);
        // o nome fica ao lado (fora do losango girado), alinhado à direita para não sair do papel
        var tb = NovoTexto("Nome da Base", areaMapa, "BASE DO RÁDIO\n<size=70%>-132 432 -22</size>", 18f, TextAlignmentOptions.Right, new Color(0.55f, 0.04f, 0.02f));
        tb.rectTransform.sizeDelta = new Vector2(200f, 44f);
        tb.rectTransform.pivot = new Vector2(1f, 0f);
        tb.fontStyle = FontStyles.Bold;
        nomeBase = tb.rectTransform;

        marcaTrem = NovoRect("Trem", areaMapa, new Vector2(11f, 26f));
        var it = marcaTrem.gameObject.AddComponent<Image>();
        it.color = CorTrem;
        var contornoTrem = marcaTrem.gameObject.AddComponent<UnityEngine.UI.Outline>();
        contornoTrem.effectColor = CorTinta; contornoTrem.effectDistance = new Vector2(2f, 2f);

        marcaJogador = NovoRect("Jogador", areaMapa, new Vector2(22f, 28f));
        var ij = marcaJogador.gameObject.AddComponent<Image>();
        ij.sprite = seta; ij.color = CorJogador;
        var contornoJog = marcaJogador.gameObject.AddComponent<UnityEngine.UI.Outline>();
        contornoJog.effectColor = Color.white; contornoJog.effectDistance = new Vector2(1.5f, 1.5f);

        // o papel gasto por cima de tudo: dobras, manchas, bordas sujas (as marcas ficam "no" papel)
        var desgaste = NovoRect("Desgaste", areaMapa, new Vector2(tamanho, tamanho));
        var id = desgaste.gameObject.AddComponent<RawImage>();
        id.texture = Desgaste(512); id.raycastTarget = false;

        rodape = NovoTexto("Rodape", moldura, "", 19f, TextAlignmentOptions.Center, CorTextoFraco);
        rodape.rectTransform.anchoredPosition = new Vector2(0f, -tamanho * 0.5f - 34f);
        rodape.rectTransform.sizeDelta = new Vector2(tamanho + 100f, 26f);

        Legenda(raiz.transform, x0 - tamanho * 0.5f - 40f);
    }

    // painel à esquerda: título, o que falta e o que cada marca quer dizer
    private void Legenda(Transform raiz, float direita)
    {
        // um bilhete de papel pautado preso do lado do mapa, escrito a tinta (não um painel de interface)
        var bilhete = NovoRect("Bilhete", raiz, new Vector2(440f, tamanho * 0.9f));
        bilhete.pivot = new Vector2(1f, 0.5f);
        bilhete.anchoredPosition = new Vector2(direita + 34f, -8f);
        bilhete.localEulerAngles = new Vector3(0f, 0f, 1.8f);
        var ibl = bilhete.gameObject.AddComponent<RawImage>();
        ibl.texture = PapelPautado(256, 512); ibl.color = new Color(0.93f, 0.88f, 0.74f);
        var painel = NovoRect("Legenda", bilhete, new Vector2(400f, tamanho));
        painel.pivot = new Vector2(1f, 0.5f);
        painel.anchoredPosition = new Vector2(220f - 20f, 0f);
        float y = tamanho * 0.45f - 62f; // abaixo da beirada rasgada do bilhete
        var CorTexto = MapaDoMundo.CorTinta;                                   // tinta
        var CorTextoFraco = new Color(0.36f, 0.27f, 0.18f);                   // lápis

        var titulo = NovoTexto("Titulo", painel, "Mapa da ferrovia", 34f, TextAlignmentOptions.Left, CorTexto);
        Por(titulo.rectTransform, y, 400f, 40f); titulo.fontStyle = FontStyles.Bold | FontStyles.Italic; y -= 36f;
        var sub = NovoTexto("Sub", painel, "anotado pelo Cândido", 18f, TextAlignmentOptions.Left, CorTextoFraco);
        sub.fontStyle = FontStyles.Italic;
        Por(sub.rectTransform, y, 400f, 24f); y -= 50f;

        faltaTrilho = NovoTexto("Falta", painel, "", 22f, TextAlignmentOptions.Left, CorTexto);
        Por(faltaTrilho.rectTransform, y, 400f, 30f); y -= 26f;
        var objetivo = NovoTexto("Objetivo", painel, "siga os trilhos até a base do rádio", 17f, TextAlignmentOptions.Left, CorTextoFraco);
        Por(objetivo.rectTransform, y, 400f, 24f); y -= 56f;

        TMP_Text Item(RectTransform icone, string texto)
        {
            icone.SetParent(painel, false);
            icone.anchorMin = icone.anchorMax = new Vector2(1f, 0.5f);
            icone.anchoredPosition = new Vector2(-372f, y);
            var t = NovoTexto("Item", painel, texto, 20f, TextAlignmentOptions.Left, CorTexto);
            Por(t.rectTransform, y, 340f, 28f);
            y -= 40f;
            return t;
        }
        RectTransform Icone(Color cor, Sprite sprite, Vector2 tam, float giro = 0f)
        {
            var r = NovoRect("Icone", painel, tam);
            var im = r.gameObject.AddComponent<Image>(); im.sprite = sprite; im.color = cor;
            r.localEulerAngles = new Vector3(0f, 0f, giro);
            return r;
        }

        Item(Icone(CorJogador, seta, new Vector2(20f, 26f)), "você (Cândido)");
        Item(Icone(CorTrem, null, new Vector2(10f, 24f), 90f), "o trem");
        Item(Icone(new Color(0.75f, 0.1f, 0.08f), null, new Vector2(18f, 18f), 45f), "base do rádio (fim da linha)");
        Item(Icone(CorLapis, null, new Vector2(26f, 5f)), "trilho já percorrido");
        y -= 8f;
        var m = Monte("Icone", painel, out _);
        contaCarvao = Item(m, "carvão");
        contaPaginas = Item(Folhinha("Icone", painel), "páginas de Stephenson");
        var casa = NovoTexto("Icone", painel, "<s>Casa</s>", 15f, TextAlignmentOptions.Center, CorTexto);
        casa.rectTransform.sizeDelta = new Vector2(44f, 20f);
        contaCasas = Item(casa.rectTransform, "casas");
        var flor = Icone(new Color(CorVioleta.r, CorVioleta.g, CorVioleta.b, 0.6f), circulo, new Vector2(20f, 20f));
        contaFlores = Item(flor, "flores violeta");
        var aviso = NovoTexto("Aviso", painel, "flores violeta: não chegue perto sem máscara", 16f, TextAlignmentOptions.Left, new Color(0.78f, 0.6f, 0.95f));
        Por(aviso.rectTransform, y, 400f, 22f); y -= 50f;

        foreach (var t in painel.GetComponentsInChildren<TMP_Text>(true)) if (t.fontStyle == FontStyles.Normal) t.fontStyle = FontStyles.Italic;
        // a dica de fechar fica fora do bilhete, discreta
        var fechar = NovoTexto("Fechar", raiz, $"[{tecla}] fechar o mapa", 18f, TextAlignmentOptions.Left, MapaDoMundo.CorTextoFraco);
        fechar.rectTransform.anchorMin = fechar.rectTransform.anchorMax = new Vector2(0f, 0f);
        fechar.rectTransform.pivot = new Vector2(0f, 0f);
        fechar.rectTransform.sizeDelta = new Vector2(400f, 24f);
        fechar.rectTransform.anchoredPosition = new Vector2(40f, 30f);
    }

    private static void Por(RectTransform rt, float y, float largura, float altura)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
        rt.pivot = new Vector2(1f, 0.5f);
        rt.sizeDelta = new Vector2(largura, altura);
        rt.anchoredPosition = new Vector2(0f, y);
    }

    // grade a cada 100 m e as coordenadas na borda a cada 200 m
    private void Grade()
    {
        var camada = NovoRect("Grade", areaMapa, new Vector2(tamanho, tamanho));
        var cor = new Color(CorTinta.r, CorTinta.g, CorTinta.b, 0.05f); // grade quase apagada (é papel, não tela)
        for (float m = 100f; m < mundoTamanho.x; m += 100f)
        {
            float x = (m / mundoTamanho.x - 0.5f) * tamanho;
            var l = NovoRect("V", camada, new Vector2(1.5f, tamanho)); l.anchoredPosition = new Vector2(x, 0f);
            l.gameObject.AddComponent<Image>().color = cor;
            if (Mathf.RoundToInt(m) % 200 == 0)
            {
                var t = NovoTexto("X", camada, Mathf.RoundToInt(mundoMin.x + m).ToString(), 12f, TextAlignmentOptions.Center, new Color(CorTinta.r, CorTinta.g, CorTinta.b, 0.6f));
                t.rectTransform.sizeDelta = new Vector2(50f, 14f);
                t.rectTransform.anchoredPosition = new Vector2(x, -tamanho * 0.5f + 9f);
            }
        }
        for (float m = 100f; m < mundoTamanho.y; m += 100f)
        {
            float y = (m / mundoTamanho.y - 0.5f) * tamanho;
            var l = NovoRect("H", camada, new Vector2(tamanho, 1.5f)); l.anchoredPosition = new Vector2(0f, y);
            l.gameObject.AddComponent<Image>().color = cor;
            if (Mathf.RoundToInt(m) % 200 == 0)
            {
                var t = NovoTexto("Z", camada, Mathf.RoundToInt(mundoMin.y + m).ToString(), 12f, TextAlignmentOptions.Left, new Color(CorTinta.r, CorTinta.g, CorTinta.b, 0.6f));
                t.rectTransform.sizeDelta = new Vector2(50f, 14f);
                t.rectTransform.pivot = new Vector2(0f, 0.5f);
                t.rectTransform.anchoredPosition = new Vector2(-tamanho * 0.5f + 4f, y + 8f);
            }
        }
    }

    // rosa dos ventos simples no canto
    private void Bussola()
    {
        var b = NovoRect("Bussola", areaMapa, new Vector2(46f, 46f));
        b.anchoredPosition = new Vector2(tamanho * 0.5f - 40f, tamanho * 0.5f - 46f);
        var a = b.gameObject.AddComponent<Image>(); a.sprite = anel; a.color = new Color(CorTinta.r, CorTinta.g, CorTinta.b, 0.8f);
        var s = NovoRect("Norte", b, new Vector2(14f, 20f)); s.anchoredPosition = new Vector2(0f, 6f);
        var si = s.gameObject.AddComponent<Image>(); si.sprite = seta; si.color = CorLapis;
        var n = NovoTexto("N", b, "N", 18f, TextAlignmentOptions.Center, CorTinta);
        n.rectTransform.sizeDelta = new Vector2(30f, 20f);
        n.rectTransform.anchoredPosition = new Vector2(0f, 36f);
        n.fontStyle = FontStyles.Bold;
    }

    // barra de escala de 100 m no canto de cima, à esquerda
    private void Escala()
    {
        float px = 100f / mundoTamanho.x * tamanho;
        var barra = NovoRect("Escala", areaMapa, new Vector2(px, 5f));
        barra.anchoredPosition = new Vector2(-tamanho * 0.5f + 30f + px * 0.5f, tamanho * 0.5f - 40f);
        barra.gameObject.AddComponent<Image>().color = CorTinta;
        var t = NovoTexto("100 m", areaMapa, "100 m", 14f, TextAlignmentOptions.Center, CorTinta);
        t.rectTransform.sizeDelta = new Vector2(px, 16f);
        t.rectTransform.anchoredPosition = barra.anchoredPosition + new Vector2(0f, 12f);
        t.fontStyle = FontStyles.Bold;
    }

    private static RectTransform NovoRect(string nome, Transform pai, Vector2 tam)
    {
        var go = new GameObject(nome, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(pai, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = tam;
        return rt;
    }

    private TMP_Text NovoTexto(string nome, Transform pai, string texto, float tam, TextAlignmentOptions alinhar, Color cor)
    {
        var rt = NovoRect(nome, pai, new Vector2(300f, 40f));
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (fonte != null) t.font = fonte;
        t.text = texto; t.fontSize = tam; t.alignment = alinhar; t.color = cor;
        t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.NoWrap;
        t.richText = true;
        return t;
    }

    // ------------------------------------------------------------ desenhos simples

    // dobras (em três na largura, duas na altura), manchas de café, sujeira nas bordas e pintinhas
    private static Texture2D Desgaste(int n)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Mapa desgaste" };
        var px = new Color[n * n];
        var r = new System.Random(77);
        var marrom = new Color(0.33f, 0.2f, 0.08f);
        var manchas = new[] { (new Vector2(0.78f, 0.22f), 0.085f), (new Vector2(0.18f, 0.7f), 0.06f), (new Vector2(0.62f, 0.86f), 0.045f) };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                float a = 0f; Color c = marrom;
                // bordas: mais sujo e escuro perto da beirada, um pouco irregular
                float borda = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                float ruido = Mathf.PerlinNoise(u * 9f, v * 9f);
                a = Mathf.Max(a, Mathf.Clamp01(1f - borda / (0.06f + 0.04f * ruido)) * 0.45f);
                // dobras: uma linha escura com uma clara do lado
                foreach (float d in new[] { 1f / 3f, 2f / 3f })
                {
                    float dx = Mathf.Abs(u - d) * n;
                    if (dx < 1.2f) { a = Mathf.Max(a, 0.22f); }
                    else if (dx < 3f && u > d) { c = Color.Lerp(c, new Color(1f, 0.97f, 0.85f), 0.8f); a = Mathf.Max(a, 0.12f); }
                }
                float dy = Mathf.Abs(v - 0.5f) * n;
                if (dy < 1.2f) a = Mathf.Max(a, 0.22f);
                // manchas de café: anel mais escuro na borda da mancha
                foreach (var (centro, raio) in manchas)
                {
                    float dist = Vector2.Distance(new Vector2(u, v), centro) / raio;
                    float anel = Mathf.Exp(-Mathf.Pow((dist - 1f) * 9f, 2f)) * 0.3f + (dist < 1f ? 0.06f : 0f);
                    a = Mathf.Max(a, anel * (0.7f + 0.3f * Mathf.PerlinNoise(u * 40f, v * 40f)));
                }
                // pintinhas e manchinhas do tempo
                if (r.NextDouble() < 0.0015) a = Mathf.Max(a, 0.35f);
                a = Mathf.Max(a, Mathf.Clamp01(Mathf.PerlinNoise(u * 22f + 3f, v * 22f) - 0.62f) * 0.35f);
                px[y * n + x] = new Color(c.r, c.g, c.b, a);
            }
        tex.SetPixels(px); tex.Apply();
        return tex;
    }

    // papel de caderno: linhas azuis claras, a margem vermelha e a beirada de cima rasgada
    private static Texture2D PapelPautado(int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Bilhete" };
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                Color c = Color.white;
                if (y % 22 == 0 && v < 0.93f) c = Color.Lerp(c, new Color(0.55f, 0.68f, 0.85f), 0.55f);
                if (Mathf.Abs(x - w * 0.12f) < 1f) c = Color.Lerp(c, new Color(0.85f, 0.35f, 0.3f), 0.6f);
                c = Color.Lerp(c, new Color(0.8f, 0.72f, 0.55f), Mathf.PerlinNoise(u * 6f, v * 6f) * 0.25f);
                // beirada de cima rasgada
                float rasgo = 0.965f + 0.02f * Mathf.PerlinNoise(u * 30f, 0.5f) + 0.01f * Mathf.Sin(u * 90f);
                float a = v > rasgo ? 0f : 1f;
                px[y * w + x] = new Color(c.r, c.g, c.b, a);
            }
        tex.SetPixels(px); tex.Apply();
        return tex;
    }

    private static Sprite Circulo()
    {
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f));
                byte a = (byte)(Mathf.Clamp01(n / 2f - d) * 255);
                px[y * n + x] = new Color32(255, 255, 255, a);
            }
        tex.SetPixels32(px); tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }

    // só a borda de um círculo
    private static Sprite Anel()
    {
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f));
                float a = Mathf.Clamp01(n / 2f - d) * Mathf.Clamp01(d - (n / 2f - 7f));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px); tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }

    // seta apontando para cima (a frente do jogador)
    private static Sprite Seta()
    {
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        Vector2 a = new Vector2(n / 2f, n - 2f), b = new Vector2(4f, 2f), c = new Vector2(n - 4f, 2f), m = new Vector2(n / 2f, 18f);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                bool dentro = (NoTriangulo(p, a, b, m) || NoTriangulo(p, a, m, c));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(dentro ? 255 : 0));
            }
        tex.SetPixels32(px); tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }

    private static bool NoTriangulo(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float s1 = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
        float s2 = (c.x - b.x) * (p.y - b.y) - (c.y - b.y) * (p.x - b.x);
        float s3 = (a.x - c.x) * (p.y - c.y) - (a.y - c.y) * (p.x - c.x);
        return (s1 >= 0 && s2 >= 0 && s3 >= 0) || (s1 <= 0 && s2 <= 0 && s3 <= 0);
    }
}
