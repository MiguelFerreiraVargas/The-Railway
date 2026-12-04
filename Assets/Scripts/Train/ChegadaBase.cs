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
/// No portão, E entra e começa a cena final: ele anda pelo acampamento vazio (AcampamentoDaBase): a
/// entrada, onde dormiam, a fogueira apagada e o rádio sem bateria, e fica sozinho.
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
    /// <summary>Ritmo normal da cena final (1 = o ritmo antigo, mais lento).</summary>
    public const float VelocidadePadrao = 1.3f;
    public static float Velocidade = VelocidadePadrao;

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
        // o Cândido para; o HUD some; a partir daqui o jogador só assiste
        Cutscene.Entrar();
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
        var acamp = AcampamentoDaBase.Instance;
        Vector3 dentro = Chao(transform.position - baseRaiz.forward * (acamp != null ? 2.2f : 4.5f));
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
        lua.type = LightType.Point; lua.range = 34f; lua.intensity = 5f; lua.color = new Color(0.55f, 0.62f, 0.85f);
        lua.transform.position = baseRaiz.position + Vector3.up * 10f;
        // a lanterna do Cândido vai com ele, apontando para onde ele olha
        var lanterna = new GameObject("Lanterna do Final").AddComponent<Light>();
        lanterna.type = LightType.Spot; lanterna.range = 14f; lanterna.spotAngle = 55f; lanterna.intensity = 10f;
        lanterna.color = new Color(1f, 0.92f, 0.75f);
        lanterna.transform.SetPositionAndRotation(dentro + Vector3.up * 1.3f, Quaternion.LookRotation(olhar + Vector3.down * 0.25f));
        if (jogador != null) StartCoroutine(SeguirLanterna(lanterna.transform, jogador));

        Vector3 Ombro(float recuo, float altura) => dentro - olhar * recuo + Vector3.up * altura + Vector3.Cross(Vector3.up, olhar) * 0.6f;
        if (acamp == null)
        {
            // (sem o acampamento montado: a cena antiga, parado no portão)
            cam.transform.SetPositionAndRotation(Ombro(3.2f, 2.1f), Quaternion.LookRotation((dentro + olhar * 6f + Vector3.up * 0.8f) - Ombro(3.2f, 2.1f)));
            yield return Fade(preto, 1f, 0f, 1.6f);
            Momento?.Invoke("base vazia");
            foreach (var f in new[] { "Não tem ninguém.", "As barracas no chão. A fogueira apagada faz dias.", "Os caixotes... vazios. Os suprimentos acabaram.", "O rádio ficou chamando sozinho até a bateria acabar." })
                yield return Legenda(f);
        }
        else
        {
            // a caminhada: a entrada (o posto do vigia), onde dormiam, a fogueira, e por fim o rádio
            Vector3 lado = Vector3.Cross(Vector3.up, baseRaiz.forward);
            Vector3 Plano(Vector3 foco, float deLado, float recuo = 4.4f, float altura = 3.6f) => foco + baseRaiz.forward * recuo + Vector3.up * altura + lado * deLado;
            Vector3 foco1 = acamp.Entrada + Vector3.up * 0.6f;
            // de dentro da base, olhando de volta para o portão: o posto do vigia e o Cândido entrando
            Vector3 cam1 = Plano(foco1, -2.4f, -4.8f, 3.4f);
            cam.transform.SetPositionAndRotation(cam1, Quaternion.LookRotation(foco1 - cam1));
            yield return Fade(preto, 1f, 0f, 1.6f);
            Momento?.Invoke("base vazia");
            if (jogador != null) yield return Andar(jogador, acamp.ParadaEntrada, acamp.Entrada);
            yield return Legenda("Não tem ninguém.");
            yield return Legenda("A cadeira do vigia, virada para o trilho. Ficavam esperando alguém chegar.");

            // onde dormiam
            Vector3 foco2 = acamp.Barraca + Vector3.up * 0.7f;
            StartCoroutine(Mover(cam.transform, cam.transform.position, Plano(foco2, 2.8f, 4.6f, 3.4f), foco2, 3.4f));
            if (jogador != null) yield return Andar(jogador, acamp.ParadaBarraca, acamp.Barraca);
            Momento?.Invoke("barraca");
            yield return Legenda("Uma barraca aberta. Um saco de dormir esquecido.");
            yield return Legenda("Os outros levaram o que dava para carregar.");

            // a fogueira
            Vector3 foco3 = acamp.Fogueira + Vector3.up * 0.4f;
            StartCoroutine(Mover(cam.transform, cam.transform.position, Plano(foco3, -3.0f, 4.2f, 3.2f), foco3, 3f));
            if (jogador != null) yield return Andar(jogador, acamp.ParadaFogueira, acamp.Fogueira);
            Momento?.Invoke("fogueira");
            yield return Legenda("A fogueira apagada faz dias.");
            yield return Legenda("Panela vazia. Umas canecas. Os suprimentos acabaram.");

            // o rádio: o foco acende devagar e a luzinha da bateria apaga de vez
            Vector3 foco4 = acamp.Radio;
            StartCoroutine(Mover(cam.transform, cam.transform.position, foco4 + (acamp.ParadaRadio - foco4).normalized * 3.2f + lado * 1.6f + Vector3.up * 1.9f, foco4, 4f));
            if (jogador != null) yield return Andar(jogador, acamp.ParadaRadio, acamp.Radio);
            Momento?.Invoke("radio");
            yield return Legenda("O rádio que chamava todo mundo...");
            yield return acamp.ApagarRadio();
            yield return Legenda("A bateria acabou. Chamou até o fim, para ninguém.");

            // ele se vira para o acampamento vazio (as próximas cenas partem daqui)
            dentro = jogador != null ? jogador.position : acamp.ParadaRadio;
            olhar = Vector3.ProjectOnPlane(acamp.Fogueira - dentro, Vector3.up).normalized;
            if (jogador != null) yield return Virar(jogador, olhar, 1.4f);
        }

        // não resta ninguém: a câmera sobe devagar e mostra o Cândido sozinho no meio da base vazia
        Momento?.Invoke("sozinho");
        Vector3 alto = dentro + Vector3.up * 13f - olhar * 4f;
        StartCoroutine(Mover(cam.transform, cam.transform.position, alto, dentro, 11f));
        if (jogador != null && acamp == null) StartCoroutine(Girar(jogador, 9f));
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

    // anda até um ponto (o corpo anima pela posição), olha para o que interessa
    private IEnumerator Andar(Transform j, Vector3 para, Vector3 olharPara, float velocidade = 1.35f)
    {
        Vector3 de = j.position;
        para = Chao(para);
        Vector3 d = para - de; d.y = 0f;
        float dist = d.magnitude;
        if (dist > 0.05f)
        {
            var rumo = Quaternion.LookRotation(d / dist, Vector3.up);
            for (float s = 0f; s < dist; s += Time.unscaledDeltaTime * Velocidade * velocidade)
            {
                var p = Vector3.Lerp(de, para, s / dist);
                j.position = Chao(p);
                j.rotation = Quaternion.RotateTowards(j.rotation, rumo, 240f * Time.unscaledDeltaTime * Velocidade);
                yield return null;
            }
            j.position = para;
        }
        var olhar = Vector3.ProjectOnPlane(olharPara - j.position, Vector3.up);
        if (olhar.sqrMagnitude > 0.01f) yield return Virar(j, olhar.normalized, 0.6f);
    }

    private IEnumerator Virar(Transform j, Vector3 direcao, float duracao)
    {
        var de = j.rotation;
        var para = Quaternion.LookRotation(direcao, Vector3.up);
        for (float t = 0f; t < duracao; t += Time.unscaledDeltaTime * Velocidade)
        {
            j.rotation = Quaternion.Slerp(de, para, Mathf.SmoothStep(0f, 1f, t / duracao));
            yield return null;
        }
        j.rotation = para;
    }

    private IEnumerator SeguirLanterna(Transform luz, Transform j)
    {
        while (luz != null && j != null)
        {
            luz.position = j.position + Vector3.up * 1.25f + j.forward * 0.25f;
            luz.rotation = Quaternion.Slerp(luz.rotation, Quaternion.LookRotation(j.forward + Vector3.down * 0.45f), 0.15f);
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
        yield return Esperar(Mathf.Clamp(frase.Length * 0.065f, 2.2f, 4f));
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
