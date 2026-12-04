using UnityEngine;

/// <summary>
/// Sons do dia a dia feitos na hora (o projeto quase não tem arquivos de som), no mesmo jeito do SonsDeArma:
/// porta rangendo e batendo, porta trancada, pegar um item, vasculhar um móvel, zíper da mochila, papel,
/// a respiração dentro da máscara de gás, a borracha da máscara, o coração disparado e o baque de um golpe.
/// Cada um é gerado uma vez e reaproveitado. Quem tem um AudioClip próprio no Inspector continua usando o dele.
/// </summary>
public static class SonsDoMundo
{
    private const int Taxa = 44100;

    private static AudioClip portaAbrir, portaFechar, tranco, pegar, vasculhar, ziper, papel, respiracao, mascara, coracao, baque, comer, beber;

    public static AudioClip PortaAbrir => portaAbrir != null ? portaAbrir : (portaAbrir = FazerRangido(7, 0.75f, false));
    public static AudioClip PortaFechar => portaFechar != null ? portaFechar : (portaFechar = FazerRangido(11, 0.45f, true));
    public static AudioClip Tranco => tranco != null ? tranco : (tranco = FazerTranco());
    public static AudioClip Pegar => pegar != null ? pegar : (pegar = FazerPegar());
    public static AudioClip Vasculhar => vasculhar != null ? vasculhar : (vasculhar = FazerVasculhar());
    public static AudioClip Ziper => ziper != null ? ziper : (ziper = FazerZiper());
    public static AudioClip Papel => papel != null ? papel : (papel = FazerPapel());
    /// <summary>Um ciclo de respiração dentro da máscara (puxa, pausa, solta pela válvula). Feito para tocar em loop.</summary>
    public static AudioClip Respiracao => respiracao != null ? respiracao : (respiracao = FazerRespiracao());
    /// <summary>Duração (s) do ciclo de respiração e o momento (0 a 1) em que começa a soltar o ar.</summary>
    public const float CicloRespiracao = 3.6f, InicioSoltar = 0.47f;
    public static AudioClip Mascara => mascara != null ? mascara : (mascara = FazerMascara());
    public static AudioClip Coracao => coracao != null ? coracao : (coracao = FazerCoracao());
    public static AudioClip Baque => baque != null ? baque : (baque = FazerBaque());
    public static AudioClip Comer => comer != null ? comer : (comer = FazerComer());
    public static AudioClip Beber => beber != null ? beber : (beber = FazerBeber());

    private static Transform jogador;

    /// <summary>
    /// Toca um som de algo no mundo. A câmera isométrica fica longe, então o volume cai pela distância até o
    /// Cândido (como no Zomboid, o som é "do personagem"), e o lado (esquerda/direita) vem da tela.
    /// </summary>
    public static void Tocar(AudioClip clip, Vector3 onde, float volume = 0.8f)
    {
        if (clip == null) return;
        if (jogador == null) { var j = GameObject.FindWithTag("Player"); if (j != null) jogador = j.transform; }
        float dist = jogador != null ? Vector3.Distance(jogador.position, onde) : 0f;
        float k = Mathf.Clamp01(1f - Mathf.Max(0f, dist - 2f) / 26f);
        if (k <= 0.01f) return;
        float pan = 0f;
        var cam = Camera.main;
        if (cam != null)
        {
            var v = cam.WorldToViewportPoint(onde);
            if (v.z > 0f) pan = Mathf.Clamp((v.x - 0.5f) * 1.2f, -0.7f, 0.7f);
        }
        Tocar2D(clip, volume * k, pan);
    }

    /// <summary>Toca um som "na cabeça" (interface, a própria respiração, a máscara).</summary>
    public static AudioSource Tocar2D(AudioClip clip, float volume = 0.8f, float pan = 0f)
    {
        if (clip == null) return null;
        var go = new GameObject("Som: " + clip.name);
        var a = go.AddComponent<AudioSource>();
        a.clip = clip; a.volume = volume; a.spatialBlend = 0f; a.panStereo = pan; a.pitch = Random.Range(0.95f, 1.05f);
        a.Play();
        Object.Destroy(go, clip.length / Mathf.Max(0.5f, a.pitch) + 0.1f);
        return a;
    }

    // ------------------------------------------------------------------ base

    private static float[] Vazio(float seg) => new float[Mathf.CeilToInt(seg * Taxa)];

    private static AudioClip Clip(string nome, float[] d, float pico = 0.9f)
    {
        float max = 0f;
        foreach (var v in d) max = Mathf.Max(max, Mathf.Abs(v));
        float k = max > 1e-5f ? pico / max : 1f;
        for (int i = 0; i < d.Length; i++) d[i] = (float)System.Math.Tanh(d[i] * k * 1.15f) / (float)System.Math.Tanh(1.15f);
        var c = AudioClip.Create(nome, d.Length, 1, Taxa, false);
        c.SetData(d, 0);
        return c;
    }

    // ruído filtrado em banda (dois passa-baixas: o de cima menos o de baixo)
    private struct Banda
    {
        float a, b; readonly float ka, kb;
        public Banda(float baixo, float alto) { a = b = 0f; ka = Coef(alto); kb = Coef(baixo); }
        public float Passar(float x) { a += (x - a) * ka; b += (x - b) * kb; return a - b; }
        static float Coef(float hz) => 1f - Mathf.Exp(-2f * Mathf.PI * hz / Taxa);
    }

    private static float Env(float t, float ataque, float queda) => t < 0f ? 0f : Mathf.Clamp01(t / Mathf.Max(1e-4f, ataque)) * Mathf.Exp(-Mathf.Max(0f, t - ataque) / Mathf.Max(1e-4f, queda));

    private static void Batida(float[] d, float quando, float freq, float queda, float forca, System.Random r)
    {
        int i0 = Mathf.FloorToInt(quando * Taxa);
        float fase = 0f;
        var ruido = new Banda(200f, 2500f);
        for (int i = i0; i < d.Length && i < i0 + (int)(queda * 6f * Taxa); i++)
        {
            float t = (i - i0) / (float)Taxa;
            fase += 2f * Mathf.PI * freq * (1f + 0.6f * Mathf.Exp(-t / 0.01f)) / Taxa;
            float e = Mathf.Exp(-t / queda);
            d[i] += (Mathf.Sin(fase) * 0.8f + ruido.Passar((float)(r.NextDouble() * 2 - 1)) * 1.6f * Mathf.Exp(-t / 0.006f)) * e * forca;
        }
    }

    // ------------------------------------------------------------------ portas

    // rangido: atrito da dobradiça (tom que desliza e treme) + estalos; ao fechar termina com a batida e o trinco
    private static AudioClip FazerRangido(int semente, float seg, bool fecha)
    {
        var r = new System.Random(semente);
        var d = Vazio(seg + (fecha ? 0.35f : 0.1f));
        float fase = 0f;
        var atrito = new Banda(500f, 3200f);
        for (int i = 0; i < Mathf.CeilToInt(seg * Taxa); i++)
        {
            float t = i / (float)Taxa, u = t / seg;
            float f = Mathf.Lerp(fecha ? 780f : 420f, fecha ? 520f : 880f, u) * (1f + 0.05f * Mathf.Sin(t * 2f * Mathf.PI * 7f) + 0.03f * Mathf.Sin(t * 2f * Mathf.PI * 23f));
            fase += 2f * Mathf.PI * f / Taxa;
            // o atrito "agarra e solta": a amplitude pulsa
            float agarra = 0.55f + 0.45f * Mathf.Sin(t * 2f * Mathf.PI * (11f + 6f * u));
            float env = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI) * agarra;
            float tom = Mathf.Sin(fase) + 0.35f * Mathf.Sin(fase * 2.01f) + 0.18f * Mathf.Sin(fase * 3.02f);
            d[i] += (tom * 0.35f + atrito.Passar((float)(r.NextDouble() * 2 - 1)) * 1.4f) * env;
        }
        if (fecha)
        {
            Batida(d, seg + 0.02f, 85f, 0.07f, 1.6f, r);   // a folha batendo no batente
            Batida(d, seg + 0.11f, 1800f, 0.012f, 0.5f, r); // o trinco
        }
        return Clip(fecha ? "Porta Fechando" : "Porta Abrindo", d, 0.8f);
    }

    private static AudioClip FazerTranco()
    {
        var r = new System.Random(3);
        var d = Vazio(0.7f);
        for (int k = 0; k < 3; k++)
        {
            float q = 0.04f + k * 0.17f + (float)r.NextDouble() * 0.03f;
            Batida(d, q, 1500f + k * 120f, 0.015f, 0.6f, r); // a maçaneta
            Batida(d, q + 0.025f, 95f, 0.06f, 1.2f, r);      // a porta batendo na fechadura
        }
        return Clip("Porta Trancada", d);
    }

    // ------------------------------------------------------------------ itens e móveis

    // pegar: um farfalhar curto de pano/plástico e um toque
    private static AudioClip FazerPegar()
    {
        var r = new System.Random(5);
        var d = Vazio(0.3f);
        var b = new Banda(900f, 5000f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Taxa;
            d[i] = b.Passar((float)(r.NextDouble() * 2 - 1)) * Env(t, 0.015f, 0.07f) * (0.7f + 0.3f * Mathf.Sin(t * 180f));
        }
        Batida(d, 0.02f, 420f, 0.02f, 0.5f, r);
        return Clip("Pegar Item", d, 0.7f);
    }

    // vasculhar: várias mexidas (gaveta, coisas batendo), em tempos irregulares
    private static AudioClip FazerVasculhar()
    {
        var r = new System.Random(9);
        var d = Vazio(0.9f);
        var b = new Banda(600f, 4200f);
        float[] quando = { 0.02f, 0.16f, 0.27f, 0.43f, 0.6f, 0.71f };
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Taxa, env = 0f;
            foreach (var q in quando) env += Env(t - q, 0.01f, 0.06f);
            d[i] = b.Passar((float)(r.NextDouble() * 2 - 1)) * env * 0.9f;
        }
        Batida(d, 0.05f, 180f, 0.05f, 0.9f, r);  // a gaveta
        Batida(d, 0.33f, 260f, 0.03f, 0.6f, r);
        Batida(d, 0.62f, 900f, 0.02f, 0.35f, r); // uma lata
        return Clip("Vasculhar", d, 0.75f);
    }

    private static AudioClip FazerZiper()
    {
        var r = new System.Random(13);
        var d = Vazio(0.45f);
        var b = new Banda(1500f, 7000f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Taxa;
            float dentes = Mathf.Max(0f, Mathf.Sin(t * 2f * Mathf.PI * Mathf.Lerp(55f, 85f, t / 0.45f)));
            d[i] = b.Passar((float)(r.NextDouble() * 2 - 1)) * dentes * dentes * Mathf.Sin(Mathf.Clamp01(t / 0.42f) * Mathf.PI);
        }
        return Clip("Ziper", d, 0.6f);
    }

    private static AudioClip FazerPapel()
    {
        var r = new System.Random(17);
        var d = Vazio(0.5f);
        var b = new Banda(1200f, 6500f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Taxa;
            float estalos = r.NextDouble() < 0.004 ? 3f : 1f;
            d[i] = b.Passar((float)(r.NextDouble() * 2 - 1)) * estalos * Env(t, 0.03f, 0.18f);
        }
        return Clip("Papel", d, 0.6f);
    }

    private static AudioClip FazerComer()
    {
        var r = new System.Random(19);
        var d = Vazio(0.8f);
        var b = new Banda(300f, 2500f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Taxa;
            float mastiga = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 2f * Mathf.PI * 3.6f)), 6f);
            d[i] = b.Passar((float)(r.NextDouble() * 2 - 1)) * mastiga * Mathf.Exp(-t / 0.7f);
        }
        return Clip("Comer", d, 0.6f);
    }

    private static AudioClip FazerBeber()
    {
        var r = new System.Random(23);
        var d = Vazio(0.9f);
        float fase = 0f;
        var b = new Banda(200f, 1500f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Taxa;
            float gole = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 2f * Mathf.PI * 2.4f)), 4f);
            fase += 2f * Mathf.PI * (180f + 220f * gole) / Taxa;
            d[i] = (Mathf.Sin(fase) * 0.4f + b.Passar((float)(r.NextDouble() * 2 - 1)) * 0.8f) * gole;
        }
        return Clip("Beber", d, 0.6f);
    }

    // ------------------------------------------------------------------ máscara, corpo

    // dentro da máscara: puxa o ar pelo filtro (chiado abafado subindo), uma pausa curta e solta pela
    // válvula (mais grave, com a borracha da válvula batendo rápido). O fim encaixa no começo (loop).
    private static AudioClip FazerRespiracao()
    {
        var r = new System.Random(29);
        var d = Vazio(CicloRespiracao);
        var puxa = new Banda(250f, 1400f);
        var solta = new Banda(120f, 700f);
        float ini = InicioSoltar * CicloRespiracao;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Taxa;
            float x = (float)(r.NextDouble() * 2 - 1);
            float envPuxa = t < 1.45f ? Mathf.Sin(t / 1.45f * Mathf.PI) * Mathf.Lerp(0.6f, 1f, t / 1.45f) : 0f;
            float ts = t - ini;
            float envSolta = ts > 0f && ts < 1.3f ? Mathf.Sin(ts / 1.3f * Mathf.PI) : 0f;
            float valvula = 0.6f + 0.4f * Mathf.Sin(t * 2f * Mathf.PI * 32f); // a borracha da válvula tremendo
            d[i] = puxa.Passar(x) * envPuxa * 1.1f + solta.Passar(x) * envSolta * valvula * 1.5f;
        }
        Batida(d, ini, 900f, 0.008f, 0.25f, r); // a válvula abrindo
        return Clip("Respiracao na Mascara", d, 0.55f);
    }

    // borracha esticando e o encaixe no rosto
    private static AudioClip FazerMascara()
    {
        var r = new System.Random(31);
        var d = Vazio(0.6f);
        float fase = 0f;
        var b = new Banda(300f, 2200f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Taxa;
            fase += 2f * Mathf.PI * (240f + 160f * Mathf.Sin(t * 9f)) / Taxa;
            float env = t < 0.35f ? Mathf.Sin(t / 0.35f * Mathf.PI) : 0f;
            d[i] = (Mathf.Sin(fase) * 0.25f + b.Passar((float)(r.NextDouble() * 2 - 1)) * 0.9f) * env;
        }
        Batida(d, 0.38f, 110f, 0.05f, 1f, r); // encaixou
        return Clip("Mascara", d, 0.7f);
    }

    // "tum-tum" grave
    private static AudioClip FazerCoracao()
    {
        var r = new System.Random(37);
        var d = Vazio(0.55f);
        Batida(d, 0.0f, 52f, 0.07f, 1.2f, r);
        Batida(d, 0.2f, 46f, 0.09f, 0.85f, r);
        return Clip("Coracao", d, 0.9f);
    }

    // golpe levado: baque surdo no corpo
    private static AudioClip FazerBaque()
    {
        var r = new System.Random(41);
        var d = Vazio(0.35f);
        Batida(d, 0.0f, 70f, 0.08f, 1.4f, r);
        var b = new Banda(150f, 1800f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Taxa;
            d[i] += b.Passar((float)(r.NextDouble() * 2 - 1)) * Env(t, 0.002f, 0.04f) * 1.2f;
        }
        return Clip("Baque", d);
    }
}
