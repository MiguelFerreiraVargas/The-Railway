using UnityEngine;

/// <summary>
/// Sons das armas feitos na hora (o projeto não tem arquivos de tiro/golpe), em camadas como um som de
/// verdade: o tiro tem estalo, corpo, estrondo grave, cauda e eco no descampado; o ferrolho tem os
/// dois estalos de metal; o golpe é um "vush" de ar; o acerto muda entre carne (baque) e madeira (toc).
/// </summary>
public static class SonsDeArma
{
    private const int Taxa = 44100;

    private static AudioClip tiro, ferrolho, golpe, acertoCarne, acertoMadeira, clique;

    public static AudioClip Tiro => tiro != null ? tiro : (tiro = FazerTiro());
    public static AudioClip Ferrolho => ferrolho != null ? ferrolho : (ferrolho = FazerFerrolho());
    public static AudioClip Golpe => golpe != null ? golpe : (golpe = FazerGolpe());
    public static AudioClip AcertoCarne => acertoCarne != null ? acertoCarne : (acertoCarne = FazerAcertoCarne());
    public static AudioClip AcertoMadeira => acertoMadeira != null ? acertoMadeira : (acertoMadeira = FazerAcertoMadeira());
    public static AudioClip Clique => clique != null ? clique : (clique = FazerClique());

    private static float[] Vazio(float seg) => new float[Mathf.CeilToInt(seg * Taxa)];

    private static AudioClip Clip(string nome, float[] d, float pico = 0.95f)
    {
        float max = 0f;
        foreach (var v in d) max = Mathf.Max(max, Mathf.Abs(v));
        float k = max > 1e-5f ? pico / max : 1f;
        for (int i = 0; i < d.Length; i++) d[i] = (float)System.Math.Tanh(d[i] * k * 1.2f) / (float)System.Math.Tanh(1.2f);
        var c = AudioClip.Create(nome, d.Length, 1, Taxa, false);
        c.SetData(d, 0);
        return c;
    }

    private static AudioClip FazerTiro()
    {
        var r = new System.Random(7);
        var d = Vazio(1.7f);
        float lp1 = 0f, lp2 = 0f, lp3 = 0f, anterior = 0f, fase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Taxa;
            float ruido = (float)(r.NextDouble() * 2 - 1);
            // estalo: ruído agudo (só a diferença entre amostras), bem curto
            float agudo = ruido - anterior; anterior = ruido;
            float estalo = agudo * Mathf.Exp(-t / 0.0035f) * 1.4f;
            // corpo: ruído médio que cai rápido
            lp1 += (ruido - lp1) * 0.22f;
            float corpo = lp1 * Mathf.Exp(-t / 0.055f) * 2.2f;
            // estrondo: grave que desce de 110 Hz para 38 Hz
            float f = 38f + 72f * Mathf.Exp(-t / 0.08f);
            fase += 2f * Mathf.PI * f / Taxa;
            float estrondo = Mathf.Sin(fase) * Mathf.Exp(-t / 0.2f) * 0.9f;
            // cauda: ruído bem grave que se arrasta (o som rolando no descampado)
            lp2 += (ruido - lp2) * 0.035f;
            lp3 += (lp2 - lp3) * 0.05f;
            float cauda = lp3 * Mathf.Exp(-t / 0.55f) * 5f * Mathf.Clamp01(t / 0.02f);
            d[i] = estalo + corpo + estrondo + cauda;
        }
        // ecos (morro, mata): cópias atrasadas, mais graves e baixas
        Eco(d, 0.23f, 0.3f, 0.08f);
        Eco(d, 0.51f, 0.16f, 0.05f);
        return Clip("Tiro do Rifle", d);
    }

    private static void Eco(float[] d, float atraso, float ganho, float filtro)
    {
        int a = Mathf.RoundToInt(atraso * Taxa);
        var copia = (float[])d.Clone();
        float lp = 0f;
        for (int i = a; i < d.Length; i++)
        {
            lp += (copia[i - a] - lp) * filtro;
            d[i] += lp * ganho * 3f;
        }
    }

    // um estalo de metal: ruído curtíssimo com duas notas agudas que ressoam um pouco
    private static void Metal(float[] d, float quando, float forca, float f1, float f2, System.Random r)
    {
        int ini = Mathf.RoundToInt(quando * Taxa);
        for (int i = ini; i < d.Length && i < ini + Taxa / 10; i++)
        {
            float t = (i - ini) / (float)Taxa;
            float ruido = (float)(r.NextDouble() * 2 - 1) * Mathf.Exp(-t / 0.0025f);
            float som = (Mathf.Sin(2f * Mathf.PI * f1 * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * f2 * t)) * Mathf.Exp(-t / 0.018f) * 0.5f;
            d[i] += (ruido + som) * forca;
        }
    }

    private static AudioClip FazerFerrolho()
    {
        var r = new System.Random(11);
        var d = Vazio(0.55f);
        Metal(d, 0.0f, 0.7f, 2900f, 4300f, r);        // destrava
        float lp = 0f;
        for (int i = Mathf.RoundToInt(0.06f * Taxa); i < Mathf.RoundToInt(0.26f * Taxa); i++)
        {
            // o ferrolho deslizando para trás e para a frente
            float t = i / (float)Taxa;
            lp += ((float)(r.NextDouble() * 2 - 1) - lp) * 0.35f;
            float env = Mathf.Sin(Mathf.Clamp01((t - 0.06f) / 0.2f) * Mathf.PI);
            d[i] += lp * env * 0.35f;
        }
        Metal(d, 0.14f, 0.5f, 2300f, 3600f, r);       // cápsula saindo
        Metal(d, 0.3f, 1f, 2600f, 3900f, r);          // trava de novo
        return Clip("Ferrolho", d, 0.7f);
    }

    private static AudioClip FazerGolpe()
    {
        var r = new System.Random(13);
        var d = Vazio(0.32f);
        float lp = 0f, lp2 = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Taxa, k = t / 0.32f;
            // o filtro abre no meio do movimento (o ar cortado) e fecha de novo
            float corte = Mathf.Lerp(0.015f, 0.2f, Mathf.Sin(k * Mathf.PI));
            float ruido = (float)(r.NextDouble() * 2 - 1);
            lp += (ruido - lp) * corte;
            lp2 += (lp - lp2) * corte;
            float env = Mathf.Pow(Mathf.Sin(k * Mathf.PI), 2f);
            d[i] = (lp - lp2 * 0.5f) * env;
        }
        return Clip("Golpe", d, 0.55f);
    }

    private static AudioClip FazerAcertoCarne()
    {
        var r = new System.Random(17);
        var d = Vazio(0.28f);
        float lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Taxa;
            lp += ((float)(r.NextDouble() * 2 - 1) - lp) * 0.12f;
            float baque = Mathf.Sin(2f * Mathf.PI * (70f + 40f * Mathf.Exp(-t / 0.03f)) * t) * Mathf.Exp(-t / 0.07f);
            d[i] = baque + lp * 3f * Mathf.Exp(-t / 0.035f);
        }
        return Clip("Acerto Carne", d, 0.8f);
    }

    private static AudioClip FazerAcertoMadeira()
    {
        var r = new System.Random(19);
        var d = Vazio(0.35f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Taxa;
            float toc = (Mathf.Sin(2f * Mathf.PI * 240f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 515f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * 830f * t)) * Mathf.Exp(-t / 0.055f);
            float lasca = (float)(r.NextDouble() * 2 - 1) * Mathf.Exp(-t / 0.012f) * 0.8f;
            d[i] = toc + lasca;
        }
        return Clip("Acerto Madeira", d, 0.8f);
    }

    private static AudioClip FazerClique()
    {
        var r = new System.Random(23);
        var d = Vazio(0.1f);
        Metal(d, 0f, 1f, 3400f, 5200f, r);
        return Clip("Clique", d, 0.5f);
    }
}
