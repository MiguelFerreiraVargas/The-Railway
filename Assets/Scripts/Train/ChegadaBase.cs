using System.Collections;
using System.Collections.Generic;
using System.Linq;
using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// A base do rádio (coordenadas -132 432 -22), no fim da ferrovia. Quando o Cândido chega, não resta
/// ninguém: os suprimentos acabaram, todos foram embora e o rádio parou quando a bateria acabou.
/// No portão, E entra e começa a cena final: ele anda pela base vazia, sozinho.
/// Tela preta, créditos subindo e volta para o menu.
/// </summary>
public class ChegadaBase : Interagivel
{
    public static ChegadaBase Instance { get; private set; }
    public const string FlagObjetivo = "final.base";

    public string cenaMenu = "Menu";
    public TMP_FontAsset fonte;

    /// <summary>Só para testes: a cena chama isto em cada momento importante (nome do momento).</summary>
    public static System.Action<string> Momento;
    /// <summary>Só para testes: pula as esperas longas.</summary>
    public static float Velocidade = 1f;

    private bool acabando;
    private TMP_Text legenda;

    public override string Texto => "ENTRAR NA BASE";
    public override bool Disponivel => base.Disponivel && !acabando;

    private void Awake()
    {
        Instance = this;
        acao = "ENTRAR NA BASE";
    }

    private void OnEnable() => TrainInteraction.ChegouAoFim += Chegou;
    private void OnDisable() => TrainInteraction.ChegouAoFim -= Chegou;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Start()
    {
        Objetivos.Adicionar(FlagObjetivo, "Chegar à base do rádio (-132 432 -22)");
        Objetivos.Detalhe(FlagObjetivo, "no fim da ferrovia   [M] mapa");
    }

    private void Chegou()
    {
        Narrador.Falar("As coordenadas... é aqui. Mas não tem luz nenhuma. Ninguém veio receber o trem.");
        Objetivos.Detalhe(FlagObjetivo, "desça do trem e entre pelo portão");
    }

    public override void Interagir()
    {
        if (acabando) return;
        acabando = true;
        GameFlags.Set(FlagObjetivo);
        StartCoroutine(Final());
    }

    private IEnumerator Esperar(float s) { yield return new WaitForSecondsRealtime(s / Mathf.Max(0.01f, Velocidade)); }

    // ------------------------------------------------------------------ a cena final

    private IEnumerator Final()
    {
        // o Cândido para; o HUD some
        var fpc = FindFirstObjectByType<FirstPersonController>();
        var inputs = FindFirstObjectByType<StarterAssetsInputs>();
        if (inputs != null) { inputs.move = Vector2.zero; inputs.look = Vector2.zero; }
        if (fpc != null) fpc.enabled = false;
        var stats = PlayerStats.Instance;
        if (stats != null) stats.enabled = false; // ninguém morre de fome nos créditos
        Narrador.Calar();
        TrilhaSonora.Forcar(TrilhaSonora.Estado.Final);

        var tela = MontarTela(out var preto, out var texto, out legenda);
        foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (c.isRootCanvas && c.gameObject != tela) c.enabled = false;

        yield return Fade(preto, 0f, 1f, 1.2f);
        Momento?.Invoke("preto");

        // o Cândido já dentro do portão, olhando para a base
        Transform baseRaiz = transform.parent != null ? transform.parent : transform;
        Vector3 dentro = Chao(transform.position - baseRaiz.forward * 4.5f);
        Vector3 olhar = -baseRaiz.forward;
        Transform jogador = fpc != null ? fpc.transform : null;
        if (jogador != null)
        {
            var cc = jogador.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            jogador.SetPositionAndRotation(dentro, Quaternion.LookRotation(olhar, Vector3.up));
        }

        // câmera da cena (por cima de tudo) e uma luz fria de lua, para dar para ver no escuro
        var camGo = new GameObject("Camera do Final");
        var cam = camGo.AddComponent<Camera>();
        cam.depth = 100; cam.fieldOfView = 42f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 400f;
        var lua = new GameObject("Luz do Final").AddComponent<Light>();
        lua.type = LightType.Point; lua.range = 30f; lua.intensity = 6f; lua.color = new Color(0.55f, 0.62f, 0.85f);
        lua.transform.position = dentro + Vector3.up * 9f - olhar * 2f;
        var lanterna = new GameObject("Lanterna do Final").AddComponent<Light>();
        lanterna.type = LightType.Spot; lanterna.range = 16f; lanterna.spotAngle = 55f; lanterna.intensity = 12f;
        lanterna.color = new Color(1f, 0.92f, 0.75f);
        lanterna.transform.SetPositionAndRotation(dentro + Vector3.up * 1.3f, Quaternion.LookRotation(olhar + Vector3.down * 0.25f));

        // plano 1: por trás do ombro, a base vazia na frente
        Vector3 Ombro(float recuo, float altura) => dentro - olhar * recuo + Vector3.up * altura + Vector3.Cross(Vector3.up, olhar) * 0.6f;
        cam.transform.SetPositionAndRotation(Ombro(3.2f, 2.1f), Quaternion.LookRotation((dentro + olhar * 6f + Vector3.up * 0.8f) - Ombro(3.2f, 2.1f)));
        yield return Fade(preto, 1f, 0f, 1.6f);
        Momento?.Invoke("base vazia");

        var falas = new[]
        {
            "Não tem ninguém.",
            "As barracas no chão. A fogueira apagada faz dias.",
            "Os caixotes... vazios. Os suprimentos acabaram.",
            "O rádio ficou chamando sozinho até a bateria acabar.",
        };
        float tempoFalas = 0f;
        foreach (var f in falas) tempoFalas += Mathf.Clamp(f.Length * 0.07f, 2.6f, 4.5f) + 0.6f;
        StartCoroutine(Mover(cam.transform, Ombro(3.2f, 2.1f), Ombro(2.2f, 1.8f), dentro + olhar * 6f + Vector3.up * 0.8f, tempoFalas));
        foreach (var f in falas) yield return Legenda(f);

        // não resta ninguém: a câmera sobe devagar e mostra o Cândido sozinho no meio da base vazia
        Momento?.Invoke("sozinho");
        Vector3 alto = dentro + Vector3.up * 13f - olhar * 4f;
        StartCoroutine(Mover(cam.transform, cam.transform.position, alto, dentro, 11f));
        if (jogador != null) StartCoroutine(Girar(jogador, 9f));
        yield return Legenda("Eu cheguei.");
        yield return Legenda("E não sobrou ninguém para me receber.");
        yield return Esperar(1.5f);
        Momento?.Invoke("fim da cena");
        yield return Legenda("Só eu.");
        yield return Esperar(0.8f);

        // ele não aguenta: cai de joelhos, chora e grita sozinho no meio da base
        var corpo = jogador != null ? jogador.GetComponentInChildren<CorpoAnimado>(true) : null;
        var voz = gameObject.AddComponent<AudioSource>();
        voz.spatialBlend = 0f; voz.volume = 0.9f; voz.ignoreListenerPause = true;
        var eco = gameObject.AddComponent<AudioEchoFilter>();
        eco.delay = 380f; eco.decayRatio = 0.32f; eco.wetMix = 0.45f; eco.dryMix = 1f;
        Vector3 perto = dentro + olhar * 2.6f + Vector3.up * 1.1f + Vector3.Cross(Vector3.up, olhar) * 0.8f;
        StartCoroutine(Mover(cam.transform, cam.transform.position, perto, dentro + Vector3.up * 0.5f, 4f));
        for (float t = 0f; t < 1.3f; t += Time.unscaledDeltaTime * Velocidade)
        {
            if (corpo != null) corpo.Ajoelhar = Mathf.SmoothStep(0f, 1f, t / 1.3f);
            yield return null;
        }
        if (corpo != null) corpo.Ajoelhar = 1f;
        Momento?.Invoke("de joelhos");
        if (corpo != null) corpo.Chorar = 1f;
        voz.clip = SomDoFinal.Choro(); voz.Play();
        yield return Legenda("(chorando)");
        Momento?.Invoke("chorando");
        yield return Legenda("Eu atravessei tudo... pra isso?");
        yield return Legenda("Por quê...");
        yield return Esperar(0.6f);

        // o grito: a câmera sobe rápido e ele fica pequeno no meio do nada
        voz.Stop();
        voz.PlayOneShot(SomDoFinal.Grito());
        Vector3 longe = dentro + Vector3.up * 22f - olhar * 9f;
        StartCoroutine(Mover(cam.transform, cam.transform.position, longe, dentro, 3.2f));
        StartCoroutine(Tremer(cam.transform, 1.2f, 0.12f));
        for (float t = 0f; t < 0.45f; t += Time.unscaledDeltaTime * Velocidade)
        {
            if (corpo != null) { corpo.Gritar = Mathf.SmoothStep(0f, 1f, t / 0.45f); corpo.Chorar = 0f; }
            yield return null;
        }
        if (corpo != null) corpo.Gritar = 1f;
        Momento?.Invoke("grito");
        legenda.fontSize *= 1.4f;
        yield return Legenda("NINGUÉÉÉM!");
        legenda.fontSize /= 1.4f;
        if (corpo != null) { corpo.Gritar = 0f; corpo.Chorar = 1f; }
        yield return Esperar(1.6f);

        // corte seco para o preto
        preto.alpha = 1f;
        legenda.text = "";
        Destroy(camGo);
        yield return Esperar(2.5f);

        texto.rectTransform.anchoredPosition = Vector2.zero;
        texto.text = "A ferrovia termina aqui.";
        yield return Fade(texto, 0f, 1f, 1.5f);
        yield return Esperar(3.5f);
        yield return Fade(texto, 1f, 0f, 1.2f);

        // créditos subindo (qualquer tecla acelera)
        TrilhaSonora.Forcar(TrilhaSonora.Estado.Creditos);
        Momento?.Invoke("creditos");
        yield return Creditos(tela.transform);

        Momento?.Invoke("fim");
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        if (Application.CanStreamedLevelBeLoaded(cenaMenu)) SceneManager.LoadScene(cenaMenu);
        Destroy(tela);
    }

    private static Vector3 Chao(Vector3 p)
    {
        var ter = Terrain.activeTerrain;
        if (ter != null) p.y = ter.SampleHeight(p) + ter.transform.position.y;
        return p;
    }

    private IEnumerator Tremer(Transform t, float duracao, float forca)
    {
        for (float s = 0f; s < duracao && t != null; s += Time.unscaledDeltaTime * Velocidade)
        {
            float k = forca * (1f - s / duracao);
            t.position += new Vector3(Random.Range(-k, k), Random.Range(-k, k), Random.Range(-k, k));
            yield return null;
        }
    }

    // o Cândido vira devagar, olhando a base vazia em volta
    private IEnumerator Girar(Transform jogador, float duracao)
    {
        var de = jogador.rotation;
        var para = de * Quaternion.Euler(0f, 150f, 0f);
        for (float t = 0f; t < duracao; t += Time.unscaledDeltaTime * Velocidade)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / duracao);
            jogador.rotation = Quaternion.Slerp(de, para, k);
            yield return null;
        }
    }

    private IEnumerator Mover(Transform t, Vector3 de, Vector3 para, Vector3 alvo, float duracao)
    {
        for (float s = 0f; s < duracao && t != null; s += Time.unscaledDeltaTime * Velocidade)
        {
            float k = Mathf.SmoothStep(0f, 1f, s / duracao);
            t.position = Vector3.Lerp(de, para, k);
            t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(alvo - t.position), 0.08f);
            yield return null;
        }
    }

    // ------------------------------------------------------------------ texto e tela

    private IEnumerator Legenda(string frase)
    {
        legenda.text = frase;
        yield return Fade(legenda, 0f, 1f, 0.5f);
        yield return Esperar(Mathf.Clamp(frase.Length * 0.07f, 2.6f, 4.5f));
        yield return Fade(legenda, 1f, 0f, 0.5f);
    }

    private IEnumerator Fade(CanvasGroup g, float de, float para, float tempo)
    {
        for (float t = 0f; t < tempo; t += Time.unscaledDeltaTime * Velocidade) { g.alpha = Mathf.Lerp(de, para, t / tempo); yield return null; }
        g.alpha = para;
    }

    private IEnumerator Fade(TMP_Text x, float de, float para, float tempo)
    {
        for (float t = 0f; t < tempo; t += Time.unscaledDeltaTime * Velocidade) { x.alpha = Mathf.Lerp(de, para, t / tempo); yield return null; }
        x.alpha = para;
    }

    private IEnumerator Creditos(Transform pai)
    {
        var go = new GameObject("Creditos", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(pai, false);
        rt.anchorMin = new Vector2(0.5f, 0f); rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(1400f, 10f);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (fonte != null) t.font = fonte;
        t.fontSize = 34f; t.alignment = TextAlignmentOptions.Top;
        t.color = new Color(0.93f, 0.86f, 0.7f);
        t.textWrappingMode = TextWrappingModes.Normal;
        t.text = Creditos();
        t.ForceMeshUpdate();
        float altura = t.preferredHeight;
        rt.sizeDelta = new Vector2(1400f, altura);

        // sobe do pé da tela até sumir no alto
        float telaAltura = ((RectTransform)pai).rect.height;
        float de = 0f, ate = altura + telaAltura;
        const float velocidade = 70f; // px por segundo (na resolução 1920x1080)
        float y = de;
        while (y < ate)
        {
            bool rapido = (Keyboard.current != null && Keyboard.current.anyKey.isPressed) || (Mouse.current != null && Mouse.current.leftButton.isPressed);
            y += Time.unscaledDeltaTime * velocidade * (rapido ? 6f : 1f) * Velocidade;
            rt.anchoredPosition = new Vector2(0f, y);
            yield return null;
        }
        Destroy(go);
    }

    private static string Creditos()
    {
        string Titulo(string s) => $"<size=60%><color=#B8862E>{s}</color></size>\n";
        var sb = new System.Text.StringBuilder();
        sb.Append("<size=220%>THE RAILWAY</size>\n\n\n");
        sb.Append(Titulo("EM HOMENAGEM A"));
        sb.Append("<size=130%>GEORGE STEPHENSON</size>\n<size=70%>1781 - 1848\no pai das ferrovias</size>\n\n\n");
        sb.Append(Titulo("EQUIPE"));
        foreach (var n in CreditosDoJogo.Equipe) sb.Append(n).Append('\n');
        sb.Append("\n\n");
        foreach (var (secao, itens) in CreditosDoJogo.Assets)
        {
            sb.Append(Titulo(secao));
            foreach (var i in itens) sb.Append("<size=80%>").Append(i).Append("</size>\n");
            sb.Append("\n");
        }
        sb.Append("\n\n<size=80%>Obrigado por jogar.</size>\n");
        return sb.ToString();
    }

    private GameObject MontarTela(out CanvasGroup preto, out TMP_Text texto, out TMP_Text legendaTexto)
    {
        var raiz = new GameObject("Final do Jogo");
        var canvas = raiz.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var escala = raiz.AddComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.referenceResolution = new Vector2(1920f, 1080f); escala.matchWidthOrHeight = 1f;
        var fundo = new GameObject("Preto", typeof(RectTransform), typeof(CanvasGroup));
        var rf = (RectTransform)fundo.transform; rf.SetParent(raiz.transform, false);
        rf.anchorMin = Vector2.zero; rf.anchorMax = Vector2.one; rf.offsetMin = rf.offsetMax = Vector2.zero;
        fundo.AddComponent<Image>().color = Color.black;
        preto = fundo.GetComponent<CanvasGroup>();
        preto.alpha = 0f;
        texto = NovoTexto(raiz.transform, 44f, Vector2.zero);
        // legenda embaixo da tela
        legendaTexto = NovoTexto(raiz.transform, 36f, Vector2.zero);
        var lr = legendaTexto.rectTransform;
        lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 0f);
        lr.pivot = new Vector2(0.5f, 0f);
        lr.anchoredPosition = new Vector2(0f, 90f);
        legendaTexto.fontStyle = FontStyles.Italic;
        return raiz;
    }

    private TMP_Text NovoTexto(Transform pai, float tam, Vector2 pos)
    {
        var go = new GameObject("Texto", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(pai, false);
        rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(1500f, 300f);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (fonte != null) t.font = fonte;
        t.fontSize = tam; t.alignment = TextAlignmentOptions.Center;
        t.color = new Color(0.93f, 0.86f, 0.7f);
        t.textWrappingMode = TextWrappingModes.Normal;
        t.alpha = 0f;
        return t;
    }
}
