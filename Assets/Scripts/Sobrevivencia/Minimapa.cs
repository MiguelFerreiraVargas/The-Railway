using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.UI;

/// <summary>
/// Minimapa redondo no canto de cima à direita: um recorte do mapa de papel (a mesma imagem do mapa [M]) em
/// volta do Cândido, com o trilho, as casas e a base desenhados a tinta, a seta dele no meio e o "N" na
/// borda. Gira junto com a câmera isométrica: para cima no minimapa é para cima na tela.
/// Não usa câmera nenhuma (o minimapa antigo desenhava o mundo inteiro de novo todo quadro).
/// Some com o mapa aberto, a mochila, as cenas e o desmaio.
/// </summary>
public class Minimapa : MonoBehaviour
{
    [Tooltip("De onde vem a imagem e o tamanho do mundo (o mapa [M]). Vazio = acha sozinho.")]
    public MapaDoMundo mapa;
    [Tooltip("Diâmetro na tela (em pixels de uma tela 1920x1080).")]
    public float diametro = 230f;
    [Tooltip("Quantos metros de mundo cabem de borda a borda.")]
    public float alcance = 140f;
    [Tooltip("Distância do canto da tela (px em 1080p).")]
    public Vector2 margem = new Vector2(26f, 26f);
    [Tooltip("Resolução do desenho do trilho e das casas por cima do mapa.")]
    public int resolucaoTinta = 1024;

    private RectTransform giro, seta, norte, raiz;
    private RawImage imagem, tinta;
    private CanvasGroup grupo;
    private Texture2D texTinta;
    private Transform jogador;

    private static readonly Color Tinta = new Color(0.18f, 0.12f, 0.07f, 1f);

    private void Start()
    {
        if (mapa == null) mapa = FindFirstObjectByType<MapaDoMundo>(FindObjectsInactive.Include);
        if (mapa == null || mapa.imagem == null) { enabled = false; return; }
        Montar();
        DesenharTinta();
    }

    private void OnDestroy() { if (texTinta != null) Destroy(texTinta); }

    private void Montar()
    {
        var cgo = new GameObject("Minimapa (tela)", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        cgo.transform.SetParent(transform, false);
        var canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30;
        var sc = cgo.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920f, 1080f);
        sc.matchWidthOrHeight = 1f; // a altura manda: em tela larga ele não cresce nem foge do canto
        grupo = cgo.GetComponent<CanvasGroup>();
        grupo.blocksRaycasts = false; grupo.interactable = false;

        // moldura: anel de metal escuro com borda clara
        raiz = Novo("Minimapa", cgo.transform, new Vector2(diametro + 16f, diametro + 16f));
        raiz.anchorMin = raiz.anchorMax = raiz.pivot = new Vector2(1f, 1f);
        raiz.anchoredPosition = -margem;
        var aro = raiz.gameObject.AddComponent<Image>();
        aro.sprite = Disco(256, 1f, 0f); aro.color = new Color(0.1f, 0.09f, 0.08f, 0.95f);
        var brilho = Novo("Aro", raiz, new Vector2(diametro + 6f, diametro + 6f));
        var ib = brilho.gameObject.AddComponent<Image>(); ib.sprite = Disco(256, 1f, 0.94f); ib.color = new Color(0.62f, 0.55f, 0.42f, 0.9f);

        // janela redonda (máscara) com o papel girando dentro
        var janela = Novo("Janela", raiz, new Vector2(diametro, diametro));
        var mask = janela.gameObject.AddComponent<Image>(); mask.sprite = Disco(256, 1f, 0f);
        janela.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        float lado = diametro * 1.45f; // cobre os cantos quando gira
        giro = Novo("Giro", janela, new Vector2(lado, lado));
        imagem = giro.gameObject.AddComponent<RawImage>();
        imagem.texture = mapa.imagem; imagem.color = new Color(1f, 0.97f, 0.9f);
        var rtTinta = Novo("Tinta", giro, new Vector2(lado, lado));
        tinta = rtTinta.gameObject.AddComponent<RawImage>();

        // sombra de borda (o papel fica mais escuro perto do aro)
        var borda = Novo("Sombra", janela, new Vector2(diametro, diametro));
        var sb = borda.gameObject.AddComponent<Image>(); sb.sprite = Disco(256, 1f, 0.72f, suave: true); sb.color = new Color(0.12f, 0.08f, 0.04f, 0.55f);

        // o Cândido: seta azul no meio
        seta = Novo("Jogador", raiz, new Vector2(16f, 20f));
        var isa = seta.gameObject.AddComponent<Image>(); isa.sprite = Seta(); isa.color = new Color(0.12f, 0.45f, 0.95f);
        var contorno = seta.gameObject.AddComponent<UnityEngine.UI.Outline>(); contorno.effectColor = Color.white; contorno.effectDistance = new Vector2(1.2f, 1.2f);

        // N no aro
        norte = Novo("Norte", raiz, new Vector2(24f, 24f));
        var fundoN = norte.gameObject.AddComponent<Image>(); fundoN.sprite = Disco(64, 1f, 0f); fundoN.color = new Color(0.1f, 0.09f, 0.08f, 1f);
        var tn = new GameObject("N", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        tn.transform.SetParent(norte, false);
        tn.rectTransform.sizeDelta = new Vector2(24f, 24f);
        tn.text = "N"; tn.fontSize = 17f; tn.alignment = TextAlignmentOptions.Center; tn.color = new Color(0.9f, 0.3f, 0.2f); tn.fontStyle = FontStyles.Bold;
        if (mapa.fonte != null) tn.font = mapa.fonte;
    }

    // trilho, casas e base, a tinta, numa textura do tamanho do mundo (feita uma vez)
    private void DesenharTinta()
    {
        int n = Mathf.Clamp(resolucaoTinta, 256, 2048);
        texTinta = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Minimapa tinta" };
        var px = new Color32[n * n];
        System.Func<Vector3, Vector2> uv = p => new Vector2((p.x - mapa.mundoMin.x) / mapa.mundoTamanho.x * n, (p.z - mapa.mundoMin.y) / mapa.mundoTamanho.y * n);
        float porMetro = n / Mathf.Max(1f, mapa.mundoTamanho.x);

        var trem = FindFirstObjectByType<TrainInteraction>();
        SplineContainer spline = trem != null && trem.splineAnimate != null ? trem.splineAnimate.Container : FindFirstObjectByType<SplineContainer>();
        if (spline != null)
        {
            float comp = spline.CalculateLength();
            int passos = Mathf.CeilToInt(comp / 0.8f);
            Vector2 anterior = uv(spline.EvaluatePosition(0f));
            for (int i = 1; i <= passos; i++)
            {
                Vector3 p = spline.EvaluatePosition(i / (float)passos);
                Vector2 q = uv(p);
                Linha(px, n, anterior, q, Mathf.Max(1.4f, 2.6f * porMetro), Tinta);
                // dormentes a cada ~4 m
                if (i % 5 == 0)
                {
                    Vector2 d = (q - anterior).normalized, lado = new Vector2(-d.y, d.x) * Mathf.Max(2.2f, 2.2f * porMetro);
                    Linha(px, n, q - lado, q + lado, 1f, Tinta);
                }
                anterior = q;
            }
        }
        foreach (var e in FindObjectsByType<Estrutura>(FindObjectsSortMode.None))
        {
            if (e == null || e.GetComponentInParent<TrainInteraction>() != null) continue;
            var rs = e.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) continue;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            Vector2 a = uv(b.min), c = uv(b.max);
            Retangulo(px, n, a, c, new Color(0.35f, 0.24f, 0.14f, 0.9f), Tinta);
        }
        texTinta.SetPixels32(px);
        texTinta.Apply();
        tinta.texture = texTinta;
    }

    private void LateUpdate()
    {
        if (jogador == null)
        {
            var j = GameObject.FindWithTag("Player");
            if (j == null) return;
            jogador = j.transform;
        }
        // some quando não faz sentido estar na tela
        bool visivel = !MapaDoMundo.Aberto && !TelaMochila.Aberta && !Cutscene.Ativa && !Desmaio.Ativo && !PauseMenu.IsPaused
            && !(PlayerStats.Instance != null && PlayerStats.Instance.Morto);
        grupo.alpha = Mathf.MoveTowards(grupo.alpha, visivel ? 1f : 0f, Time.unscaledDeltaTime * 6f);

        var cam = Camera.main;
        float yaw = cam != null ? cam.transform.eulerAngles.y : 0f;
        // recorte do papel em volta do Cândido (a imagem gira em volta do centro dela)
        float u = (jogador.position.x - mapa.mundoMin.x) / mapa.mundoTamanho.x;
        float v = (jogador.position.z - mapa.mundoMin.y) / mapa.mundoTamanho.y;
        float w = alcance * 1.45f / mapa.mundoTamanho.x, h = alcance * 1.45f / mapa.mundoTamanho.y;
        var r = new Rect(u - w * 0.5f, v - h * 0.5f, w, h);
        imagem.uvRect = r; tinta.uvRect = r;
        giro.localEulerAngles = new Vector3(0f, 0f, yaw);
        // a seta aponta para onde ele olha, na tela
        seta.localEulerAngles = new Vector3(0f, 0f, yaw - jogador.eulerAngles.y);
        // o N fica no aro, do lado do norte do mundo
        float ang = (90f + yaw) * Mathf.Deg2Rad;
        norte.anchoredPosition = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (diametro * 0.5f + 1f);
    }

    // ------------------------------------------------------------------ desenho

    private static void Linha(Color32[] px, int n, Vector2 a, Vector2 b, float largura, Color cor)
    {
        float dist = Vector2.Distance(a, b);
        int passos = Mathf.Max(1, Mathf.CeilToInt(dist));
        for (int s = 0; s <= passos; s++) Ponto(px, n, Vector2.Lerp(a, b, s / (float)passos), largura * 0.5f, cor);
    }

    private static void Ponto(Color32[] px, int n, Vector2 c, float raio, Color cor)
    {
        int x0 = Mathf.FloorToInt(c.x - raio - 1), x1 = Mathf.CeilToInt(c.x + raio + 1);
        int y0 = Mathf.FloorToInt(c.y - raio - 1), y1 = Mathf.CeilToInt(c.y + raio + 1);
        for (int y = Mathf.Max(0, y0); y <= Mathf.Min(n - 1, y1); y++)
            for (int x = Mathf.Max(0, x0); x <= Mathf.Min(n - 1, x1); x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c);
                float a = Mathf.Clamp01(raio + 0.5f - d) * cor.a;
                if (a <= 0f) continue;
                var antes = (Color)px[y * n + x];
                var rgb = antes.a > 0f ? Color.Lerp(antes, cor, a) : cor;
                px[y * n + x] = new Color(rgb.r, rgb.g, rgb.b, Mathf.Max(antes.a, a));
            }
    }

    private static void Retangulo(Color32[] px, int n, Vector2 a, Vector2 b, Color miolo, Color borda)
    {
        int x0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.x, b.x)), 0, n - 1), x1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.x, b.x)), 0, n - 1);
        int y0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.y, b.y)), 0, n - 1), y1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.y, b.y)), 0, n - 1);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                px[y * n + x] = (x == x0 || x == x1 || y == y0 || y == y1) ? (Color32)borda : (Color32)miolo;
    }

    private static RectTransform Novo(string nome, Transform pai, Vector2 tam)
    {
        var go = new GameObject(nome, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(pai, false);
        rt.sizeDelta = tam;
        return rt;
    }

    // disco cheio (ou anel, com "dentro" > 0); "suave" = escurece só perto da borda
    private static Sprite Disco(int n, float fora, float dentro, bool suave = false)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var p = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f).magnitude;
                float a = Mathf.Clamp01((fora - d) * n * 0.5f);
                if (dentro > 0f) a *= suave ? Mathf.Clamp01((d - dentro) / (fora - dentro)) : Mathf.Clamp01((d - dentro) * n * 0.5f);
                p[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        tex.SetPixels32(p); tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }

    private static Sprite Seta()
    {
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var p = new Color32[n * n];
        Vector2 a = new Vector2(32, 62), b = new Vector2(6, 4), c = new Vector2(58, 4), m = new Vector2(32, 18);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var q = new Vector2(x + 0.5f, y + 0.5f);
                bool dentro = Tri(q, a, b, m) || Tri(q, a, m, c);
                p[y * n + x] = new Color32(255, 255, 255, (byte)(dentro ? 255 : 0));
            }
        tex.SetPixels32(p); tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }

    private static bool Tri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
        float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
        float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
        bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
        return !(neg && pos);
    }
}
