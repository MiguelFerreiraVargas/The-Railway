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
/// A base do rádio (coordenadas -132 432 -22), no fim da ferrovia. Quando o Cândido chega, não tem
/// mais ninguém: os suprimentos acabaram, a base foi saqueada e o rádio parou. No portão, E entra e
/// começa a cena final: ele anda pela base vazia, as pessoas que ficaram saem do escuro e o cercam.
/// Tela preta, créditos subindo e volta para o menu.
/// </summary>
public class ChegadaBase : Interagivel
{
    public static ChegadaBase Instance { get; private set; }
    public const string FlagObjetivo = "final.base";

    public string cenaMenu = "Menu";
    public TMP_FontAsset fonte;
    [Tooltip("Quantas pessoas cercam o Cândido no final.")]
    public int quantasPessoas = 8;
    [Tooltip("Modelos das pessoas do final (personagens da pasta CalebeAssets3D/Characters_psx). Vazio = cópias escuras do Cândido.")]
    public GameObject[] modelosPessoas = new GameObject[0];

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
            "Então foi por isso que o rádio parou.",
        };
        float tempoFalas = 0f;
        foreach (var f in falas) tempoFalas += Mathf.Clamp(f.Length * 0.07f, 2.6f, 4.5f) + 0.6f;
        StartCoroutine(Mover(cam.transform, Ombro(3.2f, 2.1f), Ombro(2.2f, 1.8f), dentro + olhar * 6f + Vector3.up * 0.8f, tempoFalas));
        foreach (var f in falas) yield return Legenda(f);

        // eles saem do escuro
        var pessoas = CriarPessoas(dentro, olhar);
        Momento?.Invoke("pessoas");
        yield return Legenda("...");
        StartCoroutine(Andar(pessoas, dentro, 9f));
        // a câmera sobe devagar: dá para ver o cerco se fechando
        Vector3 alto = dentro + Vector3.up * 11f - olhar * 5f;
        StartCoroutine(Mover(cam.transform, cam.transform.position, alto, dentro, 9f));
        if (jogador != null) StartCoroutine(Girar(jogador, 9f));
        yield return Legenda("Tem gente. Eles estavam aqui o tempo todo.");
        yield return Legenda("Esperando o trem.");
        yield return Esperar(2.2f);
        Momento?.Invoke("cercado");
        yield return Legenda("Eles não vieram me salvar.");
        yield return Esperar(0.8f);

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

    // ------------------------------------------------------------------ as pessoas

    private List<Transform> CriarPessoas(Vector3 centro, Vector3 olhar)
    {
        var lista = new List<Transform>();
        var modelo = FindFirstObjectByType<CorpoAnimado>();
        var rnd = new System.Random(66);
        var modelos = modelosPessoas != null ? modelosPessoas.Where(m => m != null).ToArray() : new GameObject[0];
        if (modelo == null && modelos.Length == 0) return lista;
        for (int i = 0; i < quantasPessoas; i++)
        {
            // em volta, mais para os lados e para trás (de onde a câmera não olhava)
            float ang = (i + 0.5f) * 360f / quantasPessoas + rnd.Next(-12, 12);
            Vector3 dir = Quaternion.Euler(0f, ang, 0f) * olhar;
            Vector3 pos = Chao(centro + dir * (10f + rnd.Next(0, 30) / 10f));
            var raiz = new GameObject("Pessoa " + (i + 1)).transform;
            raiz.SetPositionAndRotation(pos, Quaternion.LookRotation(-dir, Vector3.up));
            if (modelos.Length > 0)
            {
                lista.Add(raiz);
                Personagem(modelos[i % modelos.Length], raiz, 1.62f + rnd.Next(0, 22) / 100f);
                continue;
            }
            var corpo = Instantiate(modelo.gameObject, raiz);
            corpo.transform.localPosition = modelo.transform.localPosition;
            corpo.transform.localRotation = modelo.transform.localRotation;
            corpo.transform.localScale = modelo.transform.localScale * (0.92f + rnd.Next(0, 14) / 100f);
            var ca = corpo.GetComponent<CorpoAnimado>();
            ca.raiz = raiz;
            ca.Segurando = false;
            // roupas sujas e escuras, cada um de um jeito
            float tom = 0.28f + rnd.Next(0, 20) / 100f;
            foreach (var r in corpo.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                foreach (var m in r.materials)
                {
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", m.GetColor("_BaseColor") * new Color(tom, tom * 0.95f, tom * 0.9f, 1f));
                    else if (m.HasProperty("_Color")) m.color *= new Color(tom, tom, tom, 1f);
                }
            }
            lista.Add(raiz);
        }
        return lista;
    }

    // um dos personagens PSX: altura de gente, escuro como quem está há dias no frio, animado por código
    private static void Personagem(GameObject modelo, Transform raiz, float altura)
    {
        var p = Instantiate(modelo, raiz);
        p.transform.localPosition = Vector3.zero;
        p.transform.localRotation = Quaternion.identity;
        var rs = p.GetComponentsInChildren<Renderer>();
        if (rs.Length > 0)
        {
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            if (b.size.y > 0.01f) p.transform.localScale *= altura / b.size.y;
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            p.transform.position += new Vector3(0f, raiz.position.y - b.min.y, 0f);
        }
        foreach (var r in p.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            foreach (var m in r.materials)
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", m.GetColor("_BaseColor") * new Color(0.62f, 0.6f, 0.58f, 1f));
        }
        var anim = p.AddComponent<CorpoAnimado>();
        anim.raiz = raiz;
    }

    // andam até fechar um círculo em volta do Cândido
    private IEnumerator Andar(List<Transform> pessoas, Vector3 centro, float duracao)
    {
        var inicio = pessoas.Select(p => p.position).ToList();
        var fim = new List<Vector3>();
        for (int i = 0; i < pessoas.Count; i++)
        {
            Vector3 dir = inicio[i] - centro; dir.y = 0f;
            fim.Add(Chao(centro + dir.normalized * 2.1f));
        }
        var atraso = pessoas.Select((p, i) => (i % 3) * 0.6f).ToList();
        for (float t = 0f; t < duracao; t += Time.unscaledDeltaTime * Velocidade)
        {
            for (int i = 0; i < pessoas.Count; i++)
            {
                if (pessoas[i] == null) continue;
                float k = Mathf.Clamp01((t - atraso[i]) / (duracao - 1.8f));
                k = k * k * (3f - 2f * k);
                Vector3 p = Chao(Vector3.Lerp(inicio[i], fim[i], k));
                Vector3 ver = centro - p; ver.y = 0f;
                pessoas[i].SetPositionAndRotation(p, Quaternion.Slerp(pessoas[i].rotation, Quaternion.LookRotation(ver, Vector3.up), 0.1f));
            }
            yield return null;
        }
    }

    // o Cândido vira devagar, olhando para quem chega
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
