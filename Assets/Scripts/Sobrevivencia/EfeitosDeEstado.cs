using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// O corpo do Cândido na tela:
///  - golpe levado: borda vermelha, as cores somem um instante, a imagem "racha" (aberração) e um baque surdo;
///  - vida baixa: borda vermelha pulsando e o coração batendo (mais rápido quanto pior);
///  - fome/sede no fim: borda escura pulsando; sanidade baixa: roxo;
///  - flores violeta: o violeta sobe pelas bordas, as cores morrem, a imagem entorta e "respira" junto com a tosse;
///  - máscara de gás vestida: o visor (borda oval escura), a lente levemente curva, o embaçado a cada expiração
///    e a respiração dentro da máscara;
///  - tela preta no desmaio e no final.
/// Os efeitos de imagem são volumes de pós-processamento criados aqui (um por efeito, peso = intensidade).
/// </summary>
public class EfeitosDeEstado : MonoBehaviour
{
    public static EfeitosDeEstado Instance { get; private set; }

    private Image borda, preto, violeta, visor, embacado;
    private float golpe;
    private float escuro;      // 0..1 alvo da tela preta (desmaio, final)
    private float escuroAtual;
    private float velEscuro = 1f;
    private float vidaAntes = -1f;
    private float mascara;     // 0..1 (entra e sai suave)
    private float proximoCoracao;

    private Volume volDano, volFlor, volMascara;
    private LensDistortion distorcaoFlor;
    private AudioSource respiracao;

    private void Awake()
    {
        Instance = this;
        // os efeitos ficam por baixo da interface (o HUD continua legível com a máscara ou ferido)...
        var raiz = new GameObject("Efeitos de Estado");
        raiz.transform.SetParent(transform, false);
        var canvas = raiz.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -50;
        raiz.AddComponent<CanvasScaler>();
        // ...e o preto (desmaio, final) por cima de tudo
        var topo = new GameObject("Efeitos de Estado (preto)");
        topo.transform.SetParent(transform, false);
        var canvasTopo = topo.AddComponent<Canvas>();
        canvasTopo.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasTopo.sortingOrder = 150;
        topo.AddComponent<CanvasScaler>();

        borda = Cheia("Borda", raiz.transform);
        borda.sprite = Vinheta(0.62f, 1.3f);
        borda.color = Color.clear;
        // flores violeta: a tela inteira puxa para o violeta
        violeta = Cheia("Violeta", raiz.transform);
        violeta.color = Color.clear;
        // máscara de gás: o embaçado da expiração e o visor oval
        embacado = Cheia("Embacado", raiz.transform);
        embacado.sprite = Embacado();
        embacado.color = Color.clear;
        visor = Cheia("Visor", raiz.transform);
        visor.sprite = Visor();
        visor.color = Color.clear;
        preto = Cheia("Preto", topo.transform);
        preto.color = new Color(0f, 0f, 0f, 0f);

        MontarVolumes();
        respiracao = gameObject.AddComponent<AudioSource>();
        respiracao.clip = SonsDoMundo.Respiracao;
        respiracao.loop = true; respiracao.spatialBlend = 0f; respiracao.playOnAwake = false; respiracao.volume = 0f;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        foreach (var v in new[] { volDano, volFlor, volMascara })
            if (v != null && v.profile != null) Destroy(v.profile);
    }

    /// <summary>Flash vermelho de golpe.</summary>
    public static void Golpe() { if (Instance != null) Instance.golpe = 1f; }

    /// <summary>Escurece a tela (1) ou volta (0), na velocidade dada (por segundo).</summary>
    public static void Escurecer(float alvo, float velocidade)
    {
        if (Instance == null) return;
        Instance.escuro = alvo;
        Instance.velEscuro = velocidade;
    }

    private void Update()
    {
        var s = PlayerStats.Instance;
        float dt = Time.unscaledDeltaTime;
        golpe = Mathf.MoveTowards(golpe, 0f, dt * 1.6f);

        Color cor = Color.clear;
        float pulso = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.2f);
        if (s != null)
        {
            // levou um golpe (não o veneno das flores, que tira aos pouquinhos)
            if (vidaAntes >= 0f && s.vida.atual < vidaAntes - 0.5f)
            {
                golpe = Mathf.Max(golpe, 0.75f);
                SonsDoMundo.Tocar2D(SonsDoMundo.Baque, 0.8f);
            }
            vidaAntes = s.vida.atual;

            // fome/sede no fim: escurece a borda, pulsando (vai desmaiar)
            float critico = Mathf.Clamp01(Mathf.Max(1f - s.fome.Fracao / 0.15f, 1f - s.sede.Fracao / 0.15f));
            // sanidade baixa: roxo
            float louco = Mathf.Clamp01(1f - s.sanidade.Fracao / 0.35f);

            cor = Color.Lerp(Color.clear, new Color(0f, 0f, 0f, 0.85f), critico * (0.55f + 0.45f * pulso));
            if (louco > 0f)
            {
                var roxo = new Color(0.35f, 0.05f, 0.45f, 0.75f * louco * (0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 1.3f)));
                cor = Color.Lerp(cor, roxo, roxo.a);
                cor.a = Mathf.Max(cor.a, roxo.a);
            }
            float ferido = Mathf.Clamp01((0.3f - s.vida.Fracao) / 0.3f);
            if (ferido > 0f) cor = Color.Lerp(cor, new Color(0.5f, 0f, 0f, 0.6f), ferido * pulso);

            // coração: com a vida baixa ou sufocando nas flores, cada vez mais rápido
            float aflito = Mathf.Max(ferido, Mathf.Clamp01((VirusVioleta.Intoxicacao - 0.45f) / 0.55f));
            if (aflito > 0.05f && !s.Morto && Time.unscaledTime >= proximoCoracao)
            {
                SonsDoMundo.Tocar2D(SonsDoMundo.Coracao, 0.35f + 0.45f * aflito);
                proximoCoracao = Time.unscaledTime + Mathf.Lerp(1.15f, 0.5f, aflito);
            }
        }
        if (golpe > 0f) cor = Color.Lerp(cor, new Color(0.75f, 0.02f, 0.02f, 0.85f), golpe);

        // intoxicado pelas flores: borda violeta fechando e a tela toda escurecendo, pulsando com a respiração
        float tox = VirusVioleta.Intoxicacao;
        if (tox > 0f)
        {
            float resp = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * (2.2f + tox * 3f));
            var v = new Color(0.22f, 0.02f, 0.32f, Mathf.Clamp01(tox * 1.2f) * resp);
            cor = Color.Lerp(cor, v, v.a);
            cor.a = Mathf.Max(cor.a, v.a);
        }
        violeta.color = new Color(0.06f, 0f, 0.1f, Mathf.Clamp01(tox * 0.55f));
        borda.color = cor;

        // máscara: entra e sai suave; respiração em loop e o visor embaçando a cada expiração
        mascara = Mathf.MoveTowards(mascara, MascaraDeGas.Vestida ? 1f : 0f, dt * 2.5f);
        visor.color = new Color(1f, 1f, 1f, mascara);
        if (MascaraDeGas.Vestida && !respiracao.isPlaying) { respiracao.time = 0f; respiracao.Play(); }
        respiracao.volume = 0.32f * mascara * (AudioListener.pause ? 0f : 1f);
        if (mascara <= 0.001f && respiracao.isPlaying) respiracao.Stop();
        float fog = 0f;
        if (respiracao.isPlaying && respiracao.clip != null)
        {
            float u = respiracao.time / respiracao.clip.length;
            float sobe = Mathf.InverseLerp(SonsDoMundo.InicioSoltar, SonsDoMundo.InicioSoltar + 0.2f, u);
            float desce = 1f - Mathf.InverseLerp(SonsDoMundo.InicioSoltar + 0.25f, SonsDoMundo.InicioSoltar + 0.5f, u);
            fog = Mathf.Clamp01(Mathf.Min(sobe, desce));
        }
        embacado.color = new Color(0.8f, 0.84f, 0.88f, 0.16f * fog * mascara);

        // pós-processamento: cada efeito com o seu peso
        if (volDano != null) volDano.weight = Mathf.Max(golpe, s != null ? 0.35f * Mathf.Clamp01((0.25f - s.vida.Fracao) / 0.25f) * pulso : 0f);
        if (volFlor != null)
        {
            volFlor.weight = Mathf.Clamp01(tox * 1.1f);
            if (distorcaoFlor != null) distorcaoFlor.intensity.value = -0.32f * Mathf.Sin(Time.unscaledTime * (1.4f + tox * 1.6f));
        }
        if (volMascara != null) volMascara.weight = mascara;

        escuroAtual = Mathf.MoveTowards(escuroAtual, escuro, dt * velEscuro);
        preto.color = new Color(0f, 0f, 0f, escuroAtual);
    }

    // ------------------------------------------------------------------ pós-processamento

    private void MontarVolumes()
    {
        volDano = NovoVolume("Efeito: golpe", 60, p =>
        {
            Vinheta(p, new Color(0.55f, 0f, 0f), 0.5f, 0.75f, false);
            p.Add<ChromaticAberration>(true).intensity.Override(0.85f);
            var c = p.Add<ColorAdjustments>(true); c.saturation.Override(-45f);
        });
        volFlor = NovoVolume("Efeito: flores violeta", 61, p =>
        {
            Vinheta(p, new Color(0.3f, 0.02f, 0.45f), 0.55f, 0.9f, false);
            p.Add<ChromaticAberration>(true).intensity.Override(1f);
            distorcaoFlor = p.Add<LensDistortion>(true);
            distorcaoFlor.intensity.Override(0f);
            distorcaoFlor.scale.Override(1.06f);
            var c = p.Add<ColorAdjustments>(true);
            c.saturation.Override(-40f);
            c.colorFilter.Override(new Color(0.88f, 0.74f, 1f));
        });
        volMascara = NovoVolume("Efeito: máscara de gás", 59, p =>
        {
            Vinheta(p, Color.black, 0.42f, 0.5f, true);
            var l = p.Add<LensDistortion>(true); l.intensity.Override(-0.16f); l.scale.Override(1.03f);
            var c = p.Add<ColorAdjustments>(true); c.saturation.Override(-18f); c.postExposure.Override(-0.12f);
        });
    }

    private Volume NovoVolume(string nome, int prioridade, System.Action<VolumeProfile> montar)
    {
        var go = new GameObject(nome);
        go.transform.SetParent(transform, false);
        var v = go.AddComponent<Volume>();
        v.isGlobal = true; v.priority = prioridade; v.weight = 0f;
        v.profile = ScriptableObject.CreateInstance<VolumeProfile>();
        v.profile.name = nome;
        montar(v.profile);
        return v;
    }

    private static void Vinheta(VolumeProfile p, Color cor, float intensidade, float suavidade, bool redonda)
    {
        var v = p.Add<Vignette>(true);
        v.color.Override(cor);
        v.intensity.Override(intensidade);
        v.smoothness.Override(suavidade);
        v.rounded.Override(redonda);
    }

    // ------------------------------------------------------------------ interface

    private static Image Cheia(string nome, Transform pai)
    {
        var go = new GameObject(nome, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(pai, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = go.AddComponent<Image>();
        img.raycastTarget = false;
        return img;
    }

    private static float Suave(float a, float b, float x) { float k = Mathf.Clamp01((x - a) / (b - a)); return k * k * (3f - 2f * k); }

    // transparente no meio, opaca nas bordas (ou o contrário, "meio" = mancha no centro)
    private static Sprite Vinheta(float inicio, float fim, bool meio = false)
    {
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = meio ? 1f - Suave(inicio, fim, d) : Suave(inicio, fim, d);
                px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
            }
        tex.SetPixels32(px); tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }

    // o vapor da expiração: sobe da parte de baixo do visor (perto da boca) e some antes do meio da tela
    private static Sprite Embacado()
    {
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx * 0.7f + (dy + 1.05f) * (dy + 1.05f));
                float a = 1f - Suave(0.25f, 1.05f, d);
                px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
            }
        tex.SetPixels32(px); tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }

    // o visor da máscara: janela oval larga, borda de borracha escura e um pouco de sujeira na lente
    private static Sprite Visor()
    {
        const int w = 256, h = 144;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[w * h];
        var r = new System.Random(5);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f;
                // elipse um pouco achatada embaixo (o nariz da máscara)
                float e = Mathf.Sqrt(dx * dx / (0.98f * 0.98f) + dy * dy / (dy < 0f ? 0.86f * 0.86f : 0.94f * 0.94f));
                float borda = Suave(0.86f, 1.0f, e);
                float sujeira = r.NextDouble() < 0.0025 ? 0.25f : 0f;
                float a = Mathf.Clamp01(borda + sujeira * (1f - borda));
                byte c = (byte)(borda > 0.5f ? 8 : 40);
                px[y * w + x] = new Color32(c, c, (byte)(c + 2), (byte)Mathf.RoundToInt(a * 245f));
            }
        tex.SetPixels32(px); tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
    }
}
