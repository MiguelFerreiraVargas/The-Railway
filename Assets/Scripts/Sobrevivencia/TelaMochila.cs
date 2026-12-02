using System.Collections.Generic;
using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Tela da mochila (Tab ou I): uma grade em que cada item ocupa o seu espaço (bolsos 4x2, mochila 8x6).
/// Arrastar move a peça, R gira enquanto arrasta, clique mostra o item ao lado (usar, equipar, girar, largar),
/// clique duplo usa e arrastar para fora da grade larga no chão. O jogo não pausa.
/// </summary>
public class TelaMochila : MonoBehaviour
{
    public TMP_FontAsset fonte;
    public Key tecla = Key.Tab;
    public Key teclaAlternativa = Key.I;

    public static bool Aberta { get; private set; }
    public static TelaMochila Instance { get; private set; }

    private static readonly Color Papel = new Color(0.93f, 0.86f, 0.7f);
    private static readonly Color Laranja = new Color(1f, 0.69f, 0.25f);
    private const float Cel = 70f;

    private CanvasGroup grupo;
    private RectTransform grade, detalhes;
    private TMP_Text titulo, peso, naMao, detNome, detDesc;
    private Image barra;
    private RectTransform botoes;
    private readonly List<GameObject> celulas = new List<GameObject>();
    private readonly List<GameObject> pecasNaTela = new List<GameObject>();
    private bool sujo = true;
    private StarterAssetsInputs inputs;

    private GradeDaMochila.Peca selecionada;
    // arrastando
    private GradeDaMochila.Peca arrastada;
    private RectTransform fantasma;
    private Image fantasmaImg;
    private bool giradaArrastando;
    private Vector2 pegouEm;   // onde o mouse pegou a peça (em células, a partir do canto)
    private float ultimoClique;
    private GradeDaMochila.Peca ultimoClicado;

    private void Awake()
    {
        Instance = this;
        Aberta = false;
        Montar();
    }

    private void OnEnable()
    {
        if (PlayerInventory.Instance != null) PlayerInventory.Instance.OnInventoryChanged += Sujar;
    }

    private void OnDisable()
    {
        if (PlayerInventory.Instance != null) PlayerInventory.Instance.OnInventoryChanged -= Sujar;
        if (Aberta) Mostrar(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) { Instance = null; Aberta = false; }
    }

    private void Sujar() => sujo = true;

    private void Update()
    {
        bool bloqueado = PauseMenu.IsPaused || Leitura.Aberta || MapaDoMundo.Aberto || (PlayerStats.Instance != null && PlayerStats.Instance.Morto);
        var kb = Keyboard.current;
        // o Tab é da roda de armas quando ela existe (toque: mochila; segurar: armas)
        bool tab = kb != null && kb[tecla].wasPressedThisFrame && RodaDeArmas.Instance == null;
        if (kb != null && !bloqueado && (tab || kb[teclaAlternativa].wasPressedThisFrame)) Mostrar(!Aberta);
        else if (Aberta && (bloqueado || (kb != null && kb.escapeKey.wasPressedThisFrame))) Mostrar(false);

        grupo.alpha = Mathf.MoveTowards(grupo.alpha, Aberta ? 1f : 0f, Time.unscaledDeltaTime * 8f);
        if (!Aberta) return;
        if (inputs != null) inputs.look = Vector2.zero;
        // R: gira a peça que está sendo arrastada
        if (arrastada != null && kb != null && kb.rKey.wasPressedThisFrame)
        {
            giradaArrastando = !giradaArrastando;
            AtualizarFantasma(Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero);
        }
        if (sujo && arrastada == null) Refazer();
    }

    public void Mostrar(bool abrir)
    {
        if (abrir == Aberta) return;
        Aberta = abrir;
        grupo.blocksRaycasts = abrir; grupo.interactable = abrir;
        if (inputs == null) inputs = FindFirstObjectByType<StarterAssetsInputs>();
        bool iso = ModoCamera.Instance != null && ModoCamera.Instance.Isometrico;
        if (abrir)
        {
            sujo = true;
            if (EventSystem.current == null) new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            if (inputs != null) { inputs.cursorInputForLook = false; inputs.look = Vector2.zero; }
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }
        else
        {
            CancelarArraste();
            if (inputs != null) inputs.cursorInputForLook = true;
            if (!iso) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }
    }

    // ------------------------------------------------------------ conteúdo

    private void Refazer()
    {
        sujo = false;
        var inv = PlayerInventory.Instance;
        if (inv == null) return;
        var g = inv.Grade;
        g.Sincronizar(inv.Slots);

        titulo.text = inv.TemMochila ? "MOCHILA" : "BOLSOS  <size=60%><color=#B0A080>(sem mochila: cabe pouco)</color></size>";
        int total = g.Largura * g.Altura, usadas = g.CelulasUsadas;
        peso.text = $"espaço {usadas}/{total}   ·   {inv.PesoAtual:0.0} kg";
        barra.fillAmount = total > 0 ? Mathf.Clamp01(usadas / (float)total) : 0f;
        barra.color = usadas / (float)Mathf.Max(1, total) > 0.85f ? new Color(0.85f, 0.3f, 0.2f) : Laranja;
        int carvao = inv.GetQuantity("carvao");
        naMao.text = carvao > 0 ? $"Na mão: pedra de carvão x{carvao}" : "";

        // células
        grade.sizeDelta = new Vector2(g.Largura * Cel, g.Altura * Cel);
        foreach (var c in celulas) Destroy(c);
        celulas.Clear();
        for (int y = 0; y < g.Altura; y++)
            for (int x = 0; x < g.Largura; x++)
            {
                var c = Rect("Celula", grade, new Vector2(Cel - 4f, Cel - 4f));
                Canto(c);
                c.anchoredPosition = new Vector2(x * Cel + 2f, -y * Cel - 2f);
                c.gameObject.AddComponent<Image>().color = new Color(0.14f, 0.12f, 0.1f, 0.9f);
                celulas.Add(c.gameObject);
            }

        // peças
        foreach (var p in pecasNaTela) Destroy(p);
        pecasNaTela.Clear();
        if (selecionada != null && !g.Pecas.Contains(selecionada)) selecionada = null;
        var armas = ArmasDoJogador.Instance;
        foreach (var p in g.Pecas)
        {
            if (p.x < 0) continue;
            var info = Itens.Get(p.id);
            bool equipada = armas != null && armas.Equipada == p.id;
            var r = Rect("Peca " + p.id, grade, new Vector2(p.L * Cel - 6f, p.A * Cel - 6f));
            Canto(r);
            r.anchoredPosition = new Vector2(p.x * Cel + 3f, -p.y * Cel - 3f);
            var img = r.gameObject.AddComponent<Image>();
            img.color = Cor(info.tipo) * (p == selecionada ? 1.35f : 1f);
            if (equipada || p == selecionada)
            {
                var o = r.gameObject.AddComponent<UnityEngine.UI.Outline>();
                o.effectColor = equipada ? new Color(1f, 0.75f, 0.3f) : Papel; o.effectDistance = new Vector2(3f, -3f);
            }
            var nome = Texto("Nome", r, info.nome, p.L * p.A > 1 ? 17f : 13f, TextAlignmentOptions.TopLeft, Papel);
            nome.textWrappingMode = TextWrappingModes.Normal;
            nome.rectTransform.anchorMin = Vector2.zero; nome.rectTransform.anchorMax = Vector2.one;
            nome.rectTransform.offsetMin = new Vector2(6f, 4f); nome.rectTransform.offsetMax = new Vector2(-4f, -4f);
            if (info.pilha > 1 || p.qtd > 1)
            {
                var q = Texto("Qtd", r, $"x{p.qtd}", 16f, TextAlignmentOptions.BottomRight, new Color(1f, 0.85f, 0.55f));
                q.rectTransform.anchorMin = Vector2.zero; q.rectTransform.anchorMax = Vector2.one;
                q.rectTransform.offsetMin = new Vector2(4f, 3f); q.rectTransform.offsetMax = new Vector2(-5f, -4f);
            }
            if (equipada)
            {
                var e = Texto("Mao", r, "na mão", 13f, TextAlignmentOptions.BottomLeft, new Color(1f, 0.75f, 0.3f));
                e.rectTransform.anchorMin = Vector2.zero; e.rectTransform.anchorMax = Vector2.one;
                e.rectTransform.offsetMin = new Vector2(6f, 3f); e.rectTransform.offsetMax = new Vector2(-4f, -4f);
            }
            var ev = r.gameObject.AddComponent<PecaDaMochila>();
            ev.tela = this; ev.peca = p;
            pecasNaTela.Add(r.gameObject);
        }
        Detalhes();
    }

    private static Color Cor(Itens.Tipo t)
    {
        switch (t)
        {
            case Itens.Tipo.Comida: return new Color(0.33f, 0.24f, 0.12f, 0.95f);
            case Itens.Tipo.Bebida: return new Color(0.14f, 0.24f, 0.3f, 0.95f);
            case Itens.Tipo.Arma: return new Color(0.3f, 0.12f, 0.1f, 0.95f);
            case Itens.Tipo.Municao: return new Color(0.28f, 0.26f, 0.12f, 0.95f);
            case Itens.Tipo.Material: return new Color(0.2f, 0.2f, 0.18f, 0.95f);
            default: return new Color(0.22f, 0.18f, 0.24f, 0.95f);
        }
    }

    // painel da direita: o item escolhido e o que dá para fazer com ele
    private void Detalhes()
    {
        foreach (Transform c in botoes) Destroy(c.gameObject);
        if (selecionada == null)
        {
            detNome.text = "";
            detDesc.text = "<color=#807060>Clique num item para ver.\nArraste para arrumar; [R] gira.\nArraste para fora da grade para largar.</color>";
            return;
        }
        var info = Itens.Get(selecionada.id);
        var armas = ArmasDoJogador.Instance;
        bool equipada = armas != null && armas.Equipada == info.id;
        detNome.text = info.nome + (selecionada.qtd > 1 ? $"  <color=#B0A080>x{selecionada.qtd}</color>" : "");
        string desc = info.descricao;
        if (info.id == "lanterna" && LuzDaLanterna.Instance != null) desc = $"Pilha: {Mathf.RoundToInt(LuzDaLanterna.Instance.Carga * 100f)}%   [L] liga e desliga";
        detDesc.text = $"{desc}\n<color=#807060>{info.peso * selecionada.qtd:0.0} kg   ·   ocupa {info.largura}x{info.altura}</color>";

        string acao = info.tipo == Itens.Tipo.Comida ? "COMER" : info.tipo == Itens.Tipo.Bebida ? "BEBER" : info.tipo == Itens.Tipo.Arma ? (equipada ? "GUARDAR" : "EQUIPAR") : info.id == "pilha" ? "PÔR NA LANTERNA" : info.id == "lanterna" ? (LanternaNaMao.Guardada ? "SEGURAR" : "GUARDAR") : null;
        float y = 0f;
        string id = info.id;
        if (acao != null) { Botao(botoes, acao, new Vector2(0f, y), () => Usar(id)); y -= 46f; }
        if (info.largura != info.altura) { var p = selecionada; Botao(botoes, "GIRAR", new Vector2(0f, y), () => Girar(p)); y -= 46f; }
        Botao(botoes, "LARGAR", new Vector2(0f, y), () => Largar(id));
    }

    private void Girar(GradeDaMochila.Peca p)
    {
        var g = PlayerInventory.Instance.Grade;
        if (!g.Mover(p, p.x, p.y, !p.girada))
        {
            // não cabe girada no mesmo canto: procura outro lugar em que caiba girada
            bool achou = false;
            for (int y = 0; y < g.Altura && !achou; y++)
                for (int x = 0; x < g.Largura && !achou; x++)
                    achou = g.Mover(p, x, y, !p.girada);
            if (!achou) { Narrador.Falar("Não cabe assim."); return; }
        }
        PlayerInventory.Instance.AvisarMudanca();
        sujo = true;
    }

    // ------------------------------------------------------------ mouse nas peças

    internal void Clicou(GradeDaMochila.Peca p)
    {
        bool duplo = ultimoClicado == p && Time.unscaledTime - ultimoClique < 0.35f;
        ultimoClique = Time.unscaledTime; ultimoClicado = p;
        selecionada = p;
        if (duplo && Itens.Get(p.id).tipo != Itens.Tipo.Material) Usar(p.id);
        sujo = true;
    }

    internal void ComecouArraste(GradeDaMochila.Peca p, Vector2 tela)
    {
        arrastada = p; selecionada = p; giradaArrastando = p.girada;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(grade, tela, null, out var local);
        pegouEm = new Vector2(local.x / Cel - p.x, -local.y / Cel - p.y);
        fantasma = Rect("Arrastando", grade, Vector2.one);
        Canto(fantasma);
        fantasmaImg = fantasma.gameObject.AddComponent<Image>();
        fantasmaImg.raycastTarget = false;
        var t = Texto("Nome", fantasma, Itens.Nome(p.id), 16f, TextAlignmentOptions.TopLeft, Papel);
        t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
        t.rectTransform.offsetMin = new Vector2(6f, 4f); t.rectTransform.offsetMax = new Vector2(-4f, -4f);
        t.textWrappingMode = TextWrappingModes.Normal;
        foreach (var go in pecasNaTela) if (go.GetComponent<PecaDaMochila>()?.peca == p) go.GetComponent<Image>().color *= 0.4f;
        AtualizarFantasma(tela);
    }

    internal void Arrastou(Vector2 tela) { if (arrastada != null) AtualizarFantasma(tela); }

    // célula do canto da peça onde ela cairia (o mouse continua no ponto em que pegou)
    private Vector2Int Alvo(Vector2 tela, out bool dentro)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(grade, tela, null, out var local);
        var g = PlayerInventory.Instance.Grade;
        float px = local.x / Cel, py = -local.y / Cel;
        dentro = px > -0.5f && py > -0.5f && px < g.Largura + 0.5f && py < g.Altura + 0.5f;
        var pega = giradaArrastando == arrastada.girada ? pegouEm : new Vector2(pegouEm.y, pegouEm.x);
        return new Vector2Int(Mathf.RoundToInt(px - pega.x - 0.5f + 0.5f), Mathf.RoundToInt(py - pega.y - 0.5f + 0.5f));
    }

    private void AtualizarFantasma(Vector2 tela)
    {
        if (arrastada == null || fantasma == null) return;
        var g = PlayerInventory.Instance.Grade;
        var i = Itens.Get(arrastada.id);
        int l = giradaArrastando ? i.altura : i.largura, a = giradaArrastando ? i.largura : i.altura;
        var alvo = Alvo(tela, out bool dentro);
        fantasma.sizeDelta = new Vector2(l * Cel - 6f, a * Cel - 6f);
        fantasma.anchoredPosition = new Vector2(alvo.x * Cel + 3f, -alvo.y * Cel - 3f);
        bool cabe = dentro && g.Livre(alvo.x, alvo.y, l, a, arrastada);
        fantasmaImg.color = !dentro ? new Color(0.6f, 0.45f, 0.2f, 0.7f) : cabe ? new Color(0.3f, 0.55f, 0.25f, 0.8f) : new Color(0.65f, 0.15f, 0.12f, 0.8f);
    }

    internal void SoltouArraste(Vector2 tela)
    {
        if (arrastada == null) return;
        var p = arrastada;
        var alvo = Alvo(tela, out bool dentro);
        bool gir = giradaArrastando;
        CancelarArraste();
        if (!dentro) { Largar(p.id); return; } // jogou para fora da grade: larga no chão
        if (PlayerInventory.Instance.Grade.Mover(p, alvo.x, alvo.y, gir)) PlayerInventory.Instance.AvisarMudanca();
        sujo = true;
    }

    private void CancelarArraste()
    {
        if (fantasma != null) Destroy(fantasma.gameObject);
        fantasma = null; arrastada = null;
        sujo = true;
    }

    // ------------------------------------------------------------ ações

    private void Usar(string id)
    {
        var info = Itens.Get(id);
        var inv = PlayerInventory.Instance;
        var stats = PlayerStats.Instance;
        if (id == "lanterna")
        {
            LanternaNaMao.Guardar(!LanternaNaMao.Guardada);
        }
        else if (id == "pilha")
        {
            var luz = LuzDaLanterna.Instance;
            if (!LanternaNaMao.TemLanterna) Narrador.Falar("Pilha... mas cadê a lanterna?");
            else if (luz != null && luz.PorPilha()) Narrador.Falar("Pilha nova.");
        }
        else if (info.tipo == Itens.Tipo.Arma)
        {
            var armas = ArmasDoJogador.Instance;
            if (armas != null) armas.Equipar(armas.Equipada == id ? "" : id);
        }
        else if (id == "carne_queimada")
        {
            // não come: fica na mochila
            Narrador.Falar("Nossa... isso parece um carvão.");
        }
        else if (stats != null && inv != null && inv.GetQuantity(id) > 0)
        {
            var c = stats.GetConsumivel(id);
            if (c == null && id == "carne_crua")
                c = new PlayerStats.ItemConsumivel { itemId = id, nome = "CARNE CRUA", fome = 30f, vida = -8f, sanidade = -3f };
            if (c != null && inv.RemoveItem(id, 1))
            {
                stats.Aplicar(c);
                if (id == "carne_crua") Narrador.Falar("Crua... o estômago revirou.");
            }
        }
        sujo = true;
    }

    private void Largar(string id)
    {
        var inv = PlayerInventory.Instance;
        if (inv == null) return;
        var armas = ArmasDoJogador.Instance;
        if (armas != null && armas.Equipada == id) armas.Equipar("");
        int qtd = Itens.Get(id).tipo == Itens.Tipo.Municao ? Mathf.Min(10, inv.GetQuantity(id)) : 1;
        if (qtd <= 0 || !inv.RemoveItem(id, qtd)) return;
        // o item aparece no chão na frente do Cândido, para pegar de novo
        if (armas != null) armas.SoltarDaMochila(id, qtd);
        sujo = true;
    }

    // ------------------------------------------------------------ montagem

    private void Montar()
    {
        var raiz = new GameObject("Mochila (tela)");
        raiz.transform.SetParent(transform, false);
        var canvas = raiz.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 190;
        var escala = raiz.AddComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.referenceResolution = new Vector2(1920f, 1080f);
        escala.matchWidthOrHeight = 1f;
        raiz.AddComponent<GraphicRaycaster>();
        grupo = raiz.AddComponent<CanvasGroup>();
        grupo.alpha = 0f; grupo.blocksRaycasts = false; grupo.interactable = false;

        var fundo = Rect("Fundo", raiz.transform, Vector2.zero);
        fundo.anchorMin = Vector2.zero; fundo.anchorMax = Vector2.one;
        fundo.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

        var painel = Rect("Painel", raiz.transform, new Vector2(1060f, 700f));
        painel.gameObject.AddComponent<Image>().color = new Color(0.07f, 0.06f, 0.05f, 0.95f);

        titulo = Texto("Titulo", painel, "MOCHILA", 36f, TextAlignmentOptions.Left, Papel);
        titulo.rectTransform.anchoredPosition = new Vector2(-150f, 310f); titulo.rectTransform.sizeDelta = new Vector2(700f, 44f);
        peso = Texto("Peso", painel, "", 20f, TextAlignmentOptions.Right, Papel);
        peso.rectTransform.anchoredPosition = new Vector2(330f, 268f); peso.rectTransform.sizeDelta = new Vector2(320f, 30f);
        var fundoBarra = Rect("Barra", painel, new Vector2(620f, 10f));
        fundoBarra.anchoredPosition = new Vector2(-190f, 268f);
        fundoBarra.gameObject.AddComponent<Image>().color = new Color(0.2f, 0.17f, 0.13f);
        var enche = Rect("Enche", fundoBarra, new Vector2(620f, 10f));
        barra = enche.gameObject.AddComponent<Image>();
        barra.type = Image.Type.Filled; barra.fillMethod = Image.FillMethod.Horizontal;
        barra.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
        naMao = Texto("Na mao", painel, "", 18f, TextAlignmentOptions.Left, new Color(0.85f, 0.75f, 0.55f));
        naMao.rectTransform.anchoredPosition = new Vector2(-150f, -300f); naMao.rectTransform.sizeDelta = new Vector2(700f, 26f);

        // a grade fica à esquerda, com o canto de cima preso
        grade = Rect("Grade", painel, new Vector2(8 * Cel, 6 * Cel));
        grade.anchorMin = grade.anchorMax = new Vector2(0f, 1f); grade.pivot = new Vector2(0f, 1f);
        grade.anchoredPosition = new Vector2(30f, -110f);
        grade.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.035f, 0.03f, 1f);

        // detalhes do item à direita
        detalhes = Rect("Detalhes", painel, new Vector2(400f, 440f));
        detalhes.anchorMin = detalhes.anchorMax = new Vector2(1f, 1f); detalhes.pivot = new Vector2(1f, 1f);
        detalhes.anchoredPosition = new Vector2(-30f, -110f);
        detalhes.gameObject.AddComponent<Image>().color = new Color(0.11f, 0.09f, 0.07f, 0.95f);
        detNome = Texto("Nome", detalhes, "", 26f, TextAlignmentOptions.TopLeft, Papel);
        detNome.rectTransform.anchoredPosition = new Vector2(0f, 180f); detNome.rectTransform.sizeDelta = new Vector2(360f, 40f);
        detDesc = Texto("Desc", detalhes, "", 18f, TextAlignmentOptions.TopLeft, new Color(0.8f, 0.72f, 0.58f));
        detDesc.textWrappingMode = TextWrappingModes.Normal;
        detDesc.rectTransform.anchoredPosition = new Vector2(0f, 90f); detDesc.rectTransform.sizeDelta = new Vector2(360f, 120f);
        botoes = Rect("Botoes", detalhes, new Vector2(360f, 160f));
        botoes.anchoredPosition = new Vector2(0f, -100f);

        var dica = Texto("Dica", painel, $"<color=#E8B04A>[{tecla}]</color> fechar    <color=#E8B04A>[arrastar]</color> arrumar    <color=#E8B04A>[R]</color> girar    <color=#E8B04A>[duplo clique]</color> usar", 18f, TextAlignmentOptions.Center, new Color(0.75f, 0.68f, 0.55f));
        dica.rectTransform.anchoredPosition = new Vector2(0f, -330f); dica.rectTransform.sizeDelta = new Vector2(1000f, 26f);
    }

    private static void Canto(RectTransform r)
    {
        r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f);
    }

    private void Botao(RectTransform pai, string texto, Vector2 pos, UnityEngine.Events.UnityAction acao)
    {
        var b = Rect("Botao " + texto, pai, new Vector2(240f, 38f));
        b.anchorMin = b.anchorMax = new Vector2(0.5f, 1f); b.pivot = new Vector2(0.5f, 1f);
        b.anchoredPosition = pos;
        var img = b.gameObject.AddComponent<Image>();
        img.color = new Color(0.3f, 0.22f, 0.12f);
        var bt = b.gameObject.AddComponent<Button>();
        var cores = bt.colors; cores.highlightedColor = new Color(1f, 0.8f, 0.5f); cores.pressedColor = new Color(0.8f, 0.6f, 0.3f); bt.colors = cores;
        bt.onClick.AddListener(acao);
        var t = Texto("T", b, texto, 18f, TextAlignmentOptions.Center, Papel);
        t.rectTransform.sizeDelta = new Vector2(240f, 38f);
    }

    private static RectTransform Rect(string nome, Transform pai, Vector2 tam)
    {
        var go = new GameObject(nome, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(pai, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = tam;
        return rt;
    }

    private TMP_Text Texto(string nome, Transform pai, string texto, float tam, TextAlignmentOptions alinhar, Color cor)
    {
        var rt = Rect(nome, pai, new Vector2(400f, 40f));
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (fonte != null) t.font = fonte;
        t.text = texto; t.fontSize = tam; t.alignment = alinhar; t.color = cor;
        t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }
}
