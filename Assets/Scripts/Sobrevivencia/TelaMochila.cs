using System.Collections.Generic;
using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Inventário (Tab ou I), no jeito do Project Zomboid com grade: cada contêiner (o inventário do Cândido
/// e, se ele tiver, a mochila) aparece numa linha com o ícone e o peso à esquerda e a grade ao lado.
/// Os itens são só o ícone (e a quantidade); o mouse em cima mostra nome e descrição.
/// Arrastar move (também de um contêiner para o outro), [R] gira enquanto arrasta, clique duplo usa,
/// botão direito abre as ações e soltar fora das grades larga no chão. O jogo não pausa.
/// </summary>
public class TelaMochila : MonoBehaviour
{
    public TMP_FontAsset fonte;
    public Key tecla = Key.Tab;
    public Key teclaAlternativa = Key.I;

    public static bool Aberta { get; private set; }
    public static TelaMochila Instance { get; private set; }

    private static readonly Color Papel = new Color(0.93f, 0.88f, 0.76f);
    private static readonly Color Laranja = new Color(1f, 0.69f, 0.25f);
    private static readonly Color FundoJanela = new Color(0.08f, 0.08f, 0.08f, 0.94f);
    private static readonly Color Borda = new Color(0.55f, 0.55f, 0.55f, 1f);
    private const float Cel = 58f;

    private class Bloco
    {
        public RectTransform raiz, grade, info;
        public TMP_Text titulo, peso;
        public Image icone;
    }

    private CanvasGroup grupo;
    private RectTransform janela, dica, menu, fechaMenu;
    private TMP_Text dicaNome, dicaTexto, naMao, rodape;
    private readonly Bloco[] blocos = new Bloco[2];
    private readonly List<GameObject> pecasNaTela = new List<GameObject>();
    private readonly List<GameObject> celulas = new List<GameObject>();
    private bool sujo = true;
    private StarterAssetsInputs inputs;

    private GradeDaMochila.Peca sobMouse, selecionada;
    // arrastando
    private GradeDaMochila.Peca arrastada;
    private RectTransform fantasma;
    private Image fantasmaImg, fantasmaIcone;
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
        bool bloqueado = Cutscene.Ativa || PauseMenu.IsPaused || Leitura.Aberta || MapaDoMundo.Aberto || (PlayerStats.Instance != null && PlayerStats.Instance.Morto);
        var kb = Keyboard.current;
        // o Tab é da roda de armas quando ela existe (toque: mochila; segurar: armas)
        bool tab = kb != null && kb[tecla].wasPressedThisFrame && RodaDeArmas.Instance == null;
        if (kb != null && !bloqueado && (tab || kb[teclaAlternativa].wasPressedThisFrame)) Mostrar(!Aberta);
        else if (Aberta && (bloqueado || (kb != null && kb.escapeKey.wasPressedThisFrame)))
        {
            if (menu.gameObject.activeSelf && !bloqueado) FecharMenu();
            else Mostrar(false);
        }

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
        AtualizarDica();
    }

    public void Mostrar(bool abrir)
    {
        if (abrir == Aberta) return;
        Aberta = abrir;
        SonsDoMundo.Tocar2D(SonsDoMundo.Ziper, 0.4f);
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
            FecharMenu();
            sobMouse = null;
            if (inputs != null) inputs.cursorInputForLook = true;
            if (!iso) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }
    }

    // ------------------------------------------------------------ conteúdo

    private static readonly Dictionary<string, Sprite> icones = new Dictionary<string, Sprite>();

    public static Sprite Icone(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (!icones.TryGetValue(id, out var s)) icones[id] = s = Resources.Load<Sprite>("Icones/" + id);
        return s;
    }

    private void Refazer()
    {
        sujo = false;
        var inv = PlayerInventory.Instance;
        if (inv == null) return;
        var g = inv.Grade;
        g.Sincronizar(inv.Slots);

        foreach (var c in celulas) Destroy(c);
        celulas.Clear();
        foreach (var p in pecasNaTela) Destroy(p);
        pecasNaTela.Clear();
        if (selecionada != null && !g.Pecas.Contains(selecionada)) selecionada = null;
        if (sobMouse != null && !g.Pecas.Contains(sobMouse)) sobMouse = null;

        // blocos, um embaixo do outro
        float y = -14f;
        for (int k = 0; k < blocos.Length; k++)
        {
            var b = blocos[k];
            var cx = g.Caixas[k];
            b.raiz.gameObject.SetActive(cx.Ativa);
            if (!cx.Ativa) continue;
            b.raiz.anchoredPosition = new Vector2(14f, y);
            float altGrade = cx.Altura * Cel;
            float alt = 30f + Mathf.Max(altGrade, 150f) + 8f;
            b.raiz.sizeDelta = new Vector2(170f + cx.Largura * Cel + 10f, alt);
            y -= alt + 12f;

            b.titulo.text = k == PlayerInventory.CaixaBolsos ? "Inventário do Cândido" : "Mochila";
            float peso = g.PesoNa(k);
            b.peso.text = $"{peso:0.0} / {cx.capacidadeKg:0} <size=75%>kg</size>";
            b.peso.color = peso > cx.capacidadeKg ? new Color(1f, 0.45f, 0.35f) : Papel;
            b.icone.sprite = Icone(k == PlayerInventory.CaixaBolsos ? "_bolsos" : "mochila");
            b.icone.enabled = b.icone.sprite != null;

            b.grade.sizeDelta = new Vector2(cx.Largura * Cel, cx.Altura * Cel);
            for (int gy = 0; gy < cx.Altura; gy++)
                for (int gx = 0; gx < cx.Largura; gx++)
                {
                    var c = Rect("Celula", b.grade, new Vector2(Cel - 2f, Cel - 2f));
                    Canto(c);
                    c.anchoredPosition = new Vector2(gx * Cel + 1f, -gy * Cel - 1f);
                    var img = c.gameObject.AddComponent<Image>();
                    img.color = new Color(0.17f, 0.17f, 0.17f, 0.95f);
                    img.raycastTarget = false;
                    celulas.Add(c.gameObject);
                }
        }
        janela.sizeDelta = new Vector2(Mathf.Max(blocos[0].raiz.sizeDelta.x, g.Caixas[1].Ativa ? blocos[1].raiz.sizeDelta.x : 0f) + 28f, -y + 40f);
        rodape.rectTransform.anchoredPosition = new Vector2(0f, 14f);

        int carvao = inv.GetQuantity("carvao");
        naMao.text = carvao > 0 ? $"Na mão: pedra de carvão x{carvao}" : "";

        // peças
        var armas = ArmasDoJogador.Instance;
        foreach (var p in g.Pecas)
        {
            if (p.x < 0 || !g.Caixas[p.caixa].Ativa) continue;
            var info = Itens.Get(p.id);
            bool equipada = armas != null && armas.Equipada == p.id;
            var r = Rect("Peca " + p.id, blocos[p.caixa].grade, new Vector2(p.L * Cel - 2f, p.A * Cel - 2f));
            Canto(r);
            r.anchoredPosition = new Vector2(p.x * Cel + 1f, -p.y * Cel - 1f);
            var fundo = r.gameObject.AddComponent<Image>();
            fundo.color = Cor(info.tipo) * (p == selecionada ? 1.45f : 1f);
            if (equipada || p == selecionada)
            {
                var o = r.gameObject.AddComponent<UnityEngine.UI.Outline>();
                o.effectColor = equipada ? Laranja : Papel; o.effectDistance = new Vector2(2f, -2f);
            }
            PorIcone(r, p.id, p.girada, p.L, p.A);
            if (info.pilha > 1 || p.qtd > 1)
            {
                var q = Texto("Qtd", r, p.qtd.ToString(), 17f, TextAlignmentOptions.BottomRight, Color.white);
                Esticar(q.rectTransform, new Vector2(2f, 1f), new Vector2(-4f, -2f));
                q.fontStyle = FontStyles.Bold;
                q.outlineWidth = 0.25f; q.outlineColor = Color.black;
            }
            if (equipada)
            {
                var e = Texto("Mao", r, "E", 14f, TextAlignmentOptions.TopRight, Laranja);
                Esticar(e.rectTransform, new Vector2(2f, 2f), new Vector2(-4f, -2f));
            }
            var ev = r.gameObject.AddComponent<PecaDaMochila>();
            ev.tela = this; ev.peca = p;
            pecasNaTela.Add(r.gameObject);
        }
    }

    // o ícone feito para "largura x altura"; girada, a imagem vira 90°
    private void PorIcone(RectTransform r, string id, bool girada, int l, int a)
    {
        var s = Icone(id);
        if (s == null)
        {
            // sem ícone: o nome, pequeno (não deve acontecer; o comando "icones" gera todos)
            var t = Texto("Nome", r, Itens.Nome(id), 12f, TextAlignmentOptions.Center, Papel);
            t.textWrappingMode = TextWrappingModes.Normal;
            Esticar(t.rectTransform, new Vector2(3f, 3f), new Vector2(-3f, -3f));
            return;
        }
        var go = new GameObject("Icone", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(r, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        float w = l * Cel - 8f, h = a * Cel - 8f;
        rt.sizeDelta = girada ? new Vector2(h, w) : new Vector2(w, h);
        if (girada) rt.localRotation = Quaternion.Euler(0f, 0f, 90f);
        var img = go.GetComponent<Image>();
        img.sprite = s; img.preserveAspect = true; img.raycastTarget = false;
    }

    private static Color Cor(Itens.Tipo t)
    {
        switch (t)
        {
            case Itens.Tipo.Comida: return new Color(0.16f, 0.3f, 0.14f, 0.95f);
            case Itens.Tipo.Bebida: return new Color(0.13f, 0.24f, 0.3f, 0.95f);
            case Itens.Tipo.Arma: return new Color(0.32f, 0.13f, 0.28f, 0.95f);
            case Itens.Tipo.Municao: return new Color(0.34f, 0.3f, 0.12f, 0.95f);
            case Itens.Tipo.Material: return new Color(0.3f, 0.22f, 0.12f, 0.95f);
            default: return new Color(0.26f, 0.26f, 0.26f, 0.95f);
        }
    }

    // a caixinha com nome e descrição seguindo o mouse
    private void AtualizarDica()
    {
        var p = arrastada == null && !menu.gameObject.activeSelf ? sobMouse : null;
        dica.gameObject.SetActive(p != null);
        if (p == null) return;
        var info = Itens.Get(p.id);
        var armas = ArmasDoJogador.Instance;
        dicaNome.text = info.nome + (p.qtd > 1 ? $"  <color=#B0A080>x{p.qtd}</color>" : "");
        string desc = info.descricao;
        if (info.id == "lanterna" && LuzDaLanterna.Instance != null) desc = $"Pilha: {Mathf.RoundToInt(LuzDaLanterna.Instance.Carga * 100f)}%   [L] liga e desliga";
        if (armas != null && armas.Equipada == info.id) desc += "\n<color=#FFB040>Na mão.</color>";
        string acao = Acao(info);
        dicaTexto.text = $"{desc}\n<color=#8A8070>{info.peso * p.qtd:0.00} kg" + (acao != null ? $"   ·   duplo clique: {acao.ToLower()}" : "") + "   ·   botão direito: opções</color>";
        dicaTexto.ForceMeshUpdate();
        float alt = 46f + dicaTexto.preferredHeight + 10f;
        dica.sizeDelta = new Vector2(380f, alt);
        Vector2 m = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        var canvas = dica.GetComponentInParent<Canvas>();
        float esc = canvas != null ? canvas.scaleFactor : 1f;
        float x = m.x + 22f * esc, y = m.y - 16f * esc;
        if (x + 380f * esc > Screen.width) x = m.x - 22f * esc - 380f * esc;
        y = Mathf.Max(y, alt * esc + 6f);
        dica.position = new Vector3(x, y, 0f);
    }

    private string Acao(Itens.Info info)
    {
        var armas = ArmasDoJogador.Instance;
        bool equipada = armas != null && armas.Equipada == info.id;
        return info.tipo == Itens.Tipo.Comida && info.id != "carne_queimada" ? "COMER"
            : info.tipo == Itens.Tipo.Bebida ? "BEBER"
            : info.tipo == Itens.Tipo.Arma ? (equipada ? "GUARDAR" : "EQUIPAR")
            : info.id == "pilha" ? "PÔR NA LANTERNA"
            : info.id == "lanterna" ? (LanternaNaMao.Guardada ? "SEGURAR" : "GUARDAR")
            : info.id == "mascara" ? (MascaraDeGas.Vestida ? "TIRAR" : "VESTIR")
            : null;
    }

    // ------------------------------------------------------------ menu do botão direito

    private void AbrirMenu(GradeDaMochila.Peca p, Vector2 tela)
    {
        FecharMenu();
        selecionada = p; sujo = true;
        var info = Itens.Get(p.id);
        var opcoes = new List<(string, UnityEngine.Events.UnityAction)>();
        string acao = Acao(info);
        string id = p.id;
        if (acao != null) opcoes.Add((acao, () => { Usar(id); FecharMenu(); }));
        if (info.largura != info.altura) opcoes.Add(("GIRAR", () => { Girar(p); FecharMenu(); }));
        opcoes.Add(("LARGAR", () => { Largar(id); FecharMenu(); }));
        if (p.qtd > 1) opcoes.Add(("LARGAR TODOS", () => { Largar(id, p.qtd); FecharMenu(); }));

        fechaMenu.gameObject.SetActive(true);
        menu.gameObject.SetActive(true);
        menu.sizeDelta = new Vector2(220f, opcoes.Count * 34f + 8f);
        for (int i = 0; i < opcoes.Count; i++) Botao(menu, opcoes[i].Item1, new Vector2(0f, -4f - i * 34f), opcoes[i].Item2);
        var canvas = menu.GetComponentInParent<Canvas>();
        float esc = canvas != null ? canvas.scaleFactor : 1f;
        menu.position = new Vector3(Mathf.Min(tela.x + 4f, Screen.width - 224f * esc), Mathf.Max(tela.y - 4f, menu.sizeDelta.y * esc + 4f), 0f);
    }

    private void FecharMenu()
    {
        if (menu == null) return;
        foreach (Transform c in menu) Destroy(c.gameObject);
        menu.gameObject.SetActive(false);
        fechaMenu.gameObject.SetActive(false);
    }

    private void Girar(GradeDaMochila.Peca p)
    {
        var g = PlayerInventory.Instance.Grade;
        if (!g.Mover(p, p.caixa, p.x, p.y, !p.girada))
        {
            // não cabe girada no mesmo canto: procura outro lugar em que caiba girada
            bool achou = false;
            for (int c = 0; c < g.Caixas.Count && !achou; c++)
                for (int y = 0; y < g.Caixas[c].Altura && !achou; y++)
                    for (int x = 0; x < g.Caixas[c].Largura && !achou; x++)
                        achou = g.Mover(p, c, x, y, !p.girada);
            if (!achou) { Narrador.Falar("Não cabe assim."); return; }
        }
        PlayerInventory.Instance.AvisarMudanca();
        sujo = true;
    }

    // ------------------------------------------------------------ mouse nas peças

    internal void Entrou(GradeDaMochila.Peca p) => sobMouse = p;
    internal void Saiu(GradeDaMochila.Peca p) { if (sobMouse == p) sobMouse = null; }

    internal void Clicou(GradeDaMochila.Peca p, PointerEventData.InputButton botao, Vector2 tela)
    {
        if (botao == PointerEventData.InputButton.Right) { AbrirMenu(p, tela); return; }
        FecharMenu();
        bool duplo = ultimoClicado == p && Time.unscaledTime - ultimoClique < 0.35f;
        ultimoClique = Time.unscaledTime; ultimoClicado = p;
        selecionada = p;
        if (duplo && Acao(Itens.Get(p.id)) != null) Usar(p.id);
        sujo = true;
    }

    internal void ComecouArraste(GradeDaMochila.Peca p, Vector2 tela)
    {
        FecharMenu();
        arrastada = p; selecionada = p; giradaArrastando = p.girada;
        var grade = blocos[p.caixa].grade;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(grade, tela, null, out var local);
        pegouEm = new Vector2(local.x / Cel - p.x, -local.y / Cel - p.y);
        fantasma = Rect("Arrastando", janela, Vector2.one);
        Canto(fantasma);
        fantasmaImg = fantasma.gameObject.AddComponent<Image>();
        fantasmaImg.raycastTarget = false;
        foreach (var go in pecasNaTela)
            if (go.GetComponent<PecaDaMochila>()?.peca == p)
                foreach (var img in go.GetComponentsInChildren<Image>()) img.color *= new Color(1f, 1f, 1f, 0.35f);
        AtualizarFantasma(tela);
    }

    internal void Arrastou(Vector2 tela) { if (arrastada != null) AtualizarFantasma(tela); }

    // contêiner e célula do canto da peça onde ela cairia (o mouse continua no ponto em que pegou)
    private bool Alvo(Vector2 tela, out int caixa, out Vector2Int celula)
    {
        var g = PlayerInventory.Instance.Grade;
        var pega = giradaArrastando == arrastada.girada ? pegouEm : new Vector2(pegouEm.y, pegouEm.x);
        for (int c = 0; c < blocos.Length; c++)
        {
            if (!g.Caixas[c].Ativa) continue;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(blocos[c].grade, tela, null, out var local);
            float px = local.x / Cel, py = -local.y / Cel;
            if (px > -0.4f && py > -0.4f && px < g.Caixas[c].Largura + 0.4f && py < g.Caixas[c].Altura + 0.4f)
            {
                caixa = c;
                celula = new Vector2Int(Mathf.RoundToInt(px - pega.x), Mathf.RoundToInt(py - pega.y));
                return true;
            }
        }
        caixa = -1; celula = Vector2Int.zero;
        return false;
    }

    private void AtualizarFantasma(Vector2 tela)
    {
        if (arrastada == null || fantasma == null) return;
        var g = PlayerInventory.Instance.Grade;
        var i = Itens.Get(arrastada.id);
        int l = giradaArrastando ? i.altura : i.largura, a = giradaArrastando ? i.largura : i.altura;
        bool dentro = Alvo(tela, out int caixa, out var alvo);
        fantasma.sizeDelta = new Vector2(l * Cel - 2f, a * Cel - 2f);
        foreach (Transform c in fantasma) Destroy(c.gameObject);
        PorIcone(fantasma, arrastada.id, giradaArrastando, l, a);
        if (dentro)
        {
            var grade = blocos[caixa].grade;
            Vector3 mundo = grade.TransformPoint(new Vector3(alvo.x * Cel + 1f, -alvo.y * Cel - 1f, 0f));
            fantasma.position = mundo;
        }
        else
        {
            var canvas = janela.GetComponentInParent<Canvas>();
            float esc = canvas != null ? canvas.scaleFactor : 1f;
            fantasma.position = new Vector3(tela.x - pegouEm.x * Cel * esc, tela.y + pegouEm.y * Cel * esc, 0f);
        }
        bool cabe = dentro && g.Livre(caixa, alvo.x, alvo.y, l, a, arrastada);
        fantasmaImg.color = !dentro ? new Color(0.6f, 0.45f, 0.2f, 0.55f) : cabe ? new Color(0.3f, 0.6f, 0.25f, 0.6f) : new Color(0.7f, 0.15f, 0.12f, 0.6f);
    }

    internal void SoltouArraste(Vector2 tela)
    {
        if (arrastada == null) return;
        var p = arrastada;
        bool dentro = Alvo(tela, out int caixa, out var alvo);
        bool gir = giradaArrastando;
        CancelarArraste();
        if (!dentro)
        {
            // jogou para fora das grades: larga no chão (só se soltou fora da janela)
            if (!RectTransformUtility.RectangleContainsScreenPoint(janela, tela, null)) Largar(p.id, p.qtd);
            return;
        }
        if (PlayerInventory.Instance.Grade.Mover(p, caixa, alvo.x, alvo.y, gir)) PlayerInventory.Instance.AvisarMudanca();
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
        else if (id == "mascara")
        {
            MascaraDeGas.Vestir(!MascaraDeGas.Vestida);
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

    private void Largar(string id, int quantos = 1)
    {
        var inv = PlayerInventory.Instance;
        if (inv == null) return;
        var armas = ArmasDoJogador.Instance;
        if (armas != null && armas.Equipada == id) armas.Equipar("");
        if (id == "mascara" && MascaraDeGas.Vestida) MascaraDeGas.Vestir(false);
        int qtd = Itens.Get(id).tipo == Itens.Tipo.Municao ? Mathf.Min(Mathf.Max(10, quantos), inv.GetQuantity(id)) : Mathf.Min(quantos, inv.GetQuantity(id));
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

        // a janela fica à esquerda, como no Zomboid (o mundo continua à vista)
        janela = Rect("Janela", raiz.transform, new Vector2(720f, 640f));
        janela.anchorMin = janela.anchorMax = new Vector2(0f, 0.5f); janela.pivot = new Vector2(0f, 0.5f);
        janela.anchoredPosition = new Vector2(40f, 20f);
        janela.gameObject.AddComponent<Image>().color = FundoJanela;
        var contorno = janela.gameObject.AddComponent<UnityEngine.UI.Outline>();
        contorno.effectColor = new Color(0.35f, 0.35f, 0.35f, 0.9f); contorno.effectDistance = new Vector2(2f, -2f);

        for (int k = 0; k < blocos.Length; k++) blocos[k] = NovoBloco(k);

        naMao = Texto("Na mao", janela, "", 18f, TextAlignmentOptions.BottomLeft, new Color(0.85f, 0.75f, 0.55f));
        naMao.rectTransform.anchorMin = naMao.rectTransform.anchorMax = naMao.rectTransform.pivot = Vector2.zero;
        naMao.rectTransform.anchoredPosition = new Vector2(16f, 40f); naMao.rectTransform.sizeDelta = new Vector2(500f, 24f);
        rodape = Texto("Dica", janela, $"<color=#E8B04A>[{tecla}]</color> fechar   <color=#E8B04A>[arrastar]</color> arrumar   <color=#E8B04A>[R]</color> girar   <color=#E8B04A>[duplo clique]</color> usar   <color=#E8B04A>[botão direito]</color> opções", 15f, TextAlignmentOptions.Bottom, new Color(0.7f, 0.66f, 0.58f));
        rodape.rectTransform.anchorMin = new Vector2(0f, 0f); rodape.rectTransform.anchorMax = new Vector2(1f, 0f); rodape.rectTransform.pivot = new Vector2(0.5f, 0f);
        rodape.rectTransform.sizeDelta = new Vector2(0f, 22f);

        // clique fora do menu fecha o menu
        fechaMenu = Rect("Fecha Menu", raiz.transform, Vector2.zero);
        fechaMenu.anchorMin = Vector2.zero; fechaMenu.anchorMax = Vector2.one;
        var fm = fechaMenu.gameObject.AddComponent<Image>(); fm.color = new Color(0f, 0f, 0f, 0.001f);
        fechaMenu.gameObject.AddComponent<Button>().onClick.AddListener(FecharMenu);
        fechaMenu.gameObject.SetActive(false);

        menu = Rect("Menu", raiz.transform, new Vector2(220f, 100f));
        menu.anchorMin = menu.anchorMax = Vector2.zero; menu.pivot = new Vector2(0f, 1f);
        menu.gameObject.AddComponent<Image>().color = new Color(0.1f, 0.1f, 0.1f, 0.97f);
        var mo = menu.gameObject.AddComponent<UnityEngine.UI.Outline>(); mo.effectColor = Borda; mo.effectDistance = new Vector2(1f, -1f);
        menu.gameObject.SetActive(false);

        // caixinha de descrição (segue o mouse)
        dica = Rect("Descricao", raiz.transform, new Vector2(380f, 120f));
        dica.anchorMin = dica.anchorMax = Vector2.zero; dica.pivot = new Vector2(0f, 1f);
        var di = dica.gameObject.AddComponent<Image>(); di.color = new Color(0.05f, 0.05f, 0.05f, 0.95f); di.raycastTarget = false;
        var dob = dica.gameObject.AddComponent<UnityEngine.UI.Outline>(); dob.effectColor = Borda; dob.effectDistance = new Vector2(1f, -1f);
        dicaNome = Texto("Nome", dica, "", 22f, TextAlignmentOptions.TopLeft, Papel);
        dicaNome.fontStyle = FontStyles.Bold;
        Topo(dicaNome.rectTransform, 10f, 30f);
        dicaTexto = Texto("Texto", dica, "", 17f, TextAlignmentOptions.TopLeft, new Color(0.82f, 0.78f, 0.7f));
        dicaTexto.textWrappingMode = TextWrappingModes.Normal;
        Topo(dicaTexto.rectTransform, 42f, 200f);
        dica.gameObject.SetActive(false);
    }

    private Bloco NovoBloco(int k)
    {
        var b = new Bloco();
        b.raiz = Rect("Conteiner " + k, janela, new Vector2(600f, 200f));
        Canto(b.raiz);

        // faixa do título (como a aba do Zomboid)
        var faixa = Rect("Titulo", b.raiz, new Vector2(0f, 26f));
        faixa.anchorMin = new Vector2(0f, 1f); faixa.anchorMax = new Vector2(1f, 1f); faixa.pivot = new Vector2(0f, 1f);
        faixa.anchoredPosition = Vector2.zero;
        faixa.gameObject.AddComponent<Image>().color = new Color(0.2f, 0.2f, 0.2f, 1f);
        b.titulo = Texto("Texto", faixa, "", 18f, TextAlignmentOptions.Left, Color.white);
        Esticar(b.titulo.rectTransform, new Vector2(8f, 0f), new Vector2(-8f, 0f));

        // ícone e peso do contêiner
        b.info = Rect("Info", b.raiz, new Vector2(156f, 150f));
        Canto(b.info);
        b.info.anchoredPosition = new Vector2(0f, -30f);
        b.info.gameObject.AddComponent<Image>().color = new Color(0.14f, 0.14f, 0.14f, 1f);
        var io = b.info.gameObject.AddComponent<UnityEngine.UI.Outline>(); io.effectColor = Borda; io.effectDistance = new Vector2(1f, -1f);
        var ic = Rect("Icone", b.info, new Vector2(100f, 100f));
        ic.anchoredPosition = new Vector2(0f, 14f);
        b.icone = ic.gameObject.AddComponent<Image>();
        b.icone.preserveAspect = true; b.icone.raycastTarget = false;
        b.peso = Texto("Peso", b.info, "", 19f, TextAlignmentOptions.Center, Papel);
        b.peso.rectTransform.anchoredPosition = new Vector2(0f, -55f); b.peso.rectTransform.sizeDelta = new Vector2(150f, 26f);

        // grade
        b.grade = Rect("Grade", b.raiz, new Vector2(Cel, Cel));
        Canto(b.grade);
        b.grade.anchoredPosition = new Vector2(166f, -30f);
        b.grade.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.04f, 0.04f, 1f);
        var go = b.grade.gameObject.AddComponent<UnityEngine.UI.Outline>(); go.effectColor = Borda; go.effectDistance = new Vector2(1f, -1f);
        return b;
    }

    private static void Topo(RectTransform r, float y, float alt)
    {
        r.anchorMin = new Vector2(0f, 1f); r.anchorMax = new Vector2(1f, 1f); r.pivot = new Vector2(0.5f, 1f);
        r.anchoredPosition = new Vector2(0f, -y); r.sizeDelta = new Vector2(-20f, alt);
    }

    private static void Esticar(RectTransform r, Vector2 min, Vector2 max)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = min; r.offsetMax = max;
    }

    private static void Canto(RectTransform r)
    {
        r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f);
    }

    private void Botao(RectTransform pai, string texto, Vector2 pos, UnityEngine.Events.UnityAction acao)
    {
        var b = Rect("Botao " + texto, pai, new Vector2(212f, 32f));
        b.anchorMin = b.anchorMax = new Vector2(0.5f, 1f); b.pivot = new Vector2(0.5f, 1f);
        b.anchoredPosition = pos;
        var img = b.gameObject.AddComponent<Image>();
        img.color = new Color(0.16f, 0.16f, 0.16f);
        var bt = b.gameObject.AddComponent<Button>();
        var cores = bt.colors; cores.highlightedColor = new Color(1.9f, 1.5f, 0.9f); cores.pressedColor = new Color(1.4f, 1.1f, 0.6f); bt.colors = cores;
        bt.onClick.AddListener(acao);
        var t = Texto("T", b, texto, 17f, TextAlignmentOptions.Left, Papel);
        Esticar(t.rectTransform, new Vector2(12f, 0f), new Vector2(-6f, 0f));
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
