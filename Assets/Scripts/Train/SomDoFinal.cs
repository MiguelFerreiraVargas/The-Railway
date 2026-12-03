using UnityEngine;

/// <summary>
/// Sons da cena final feitos por código (o projeto não tem gravação de voz): o choro (inspirações
/// trêmulas e solucos) e o grito. Uma voz simples: pulsos da garganta passando por três "formantes"
/// (as ressonâncias da boca de um "ã"/"u"), com bastante ar e rouquidão por cima.
/// Se existir um clipe gravado em Resources/Audio/Final/choro ou .../grito, ele é usado no lugar.
/// </summary>
public static class SomDoFinal
{
    private const int Taxa = 22050;

    public static AudioClip Choro()
    {
        var gravado = Resources.Load<AudioClip>("Audio/Final/choro");
        if (gravado != null) return gravado;
        var rnd = new System.Random(7);
        float dur = 8f;
        var buf = new float[(int)(dur * Taxa)];
        float t = 0.2f;
        while (t < dur - 1f)
        {
            // inspiração trêmula (dois ou três trancos de ar)
            int trancos = 2 + rnd.Next(2);
            for (int k = 0; k < trancos; k++)
            {
                Ar(buf, t, 0.16f + (float)rnd.NextDouble() * 0.06f, 0.22f, 1400f, rnd);
                t += 0.2f + (float)rnd.NextDouble() * 0.05f;
            }
            t += 0.1f;
            // o soluço: um "uh" curto que cai, às vezes dois
            int solucos = 1 + rnd.Next(2);
            for (int k = 0; k < solucos; k++)
            {
                float f0 = 210f + (float)rnd.NextDouble() * 40f;
                Voz(buf, t, 0.34f + (float)rnd.NextDouble() * 0.2f, f0, f0 * 0.72f, 0.5f, new[] { 520f, 950f, 2400f }, 0.5f, rnd);
                t += 0.42f + (float)rnd.NextDouble() * 0.15f;
            }
            t += 0.45f + (float)rnd.NextDouble() * 0.5f;
        }
        return Fechar("Choro", buf);
    }

    public static AudioClip Grito()
    {
        var gravado = Resources.Load<AudioClip>("Audio/Final/grito");
        if (gravado != null) return gravado;
        var rnd = new System.Random(11);
        float dur = 3.4f;
        var buf = new float[(int)(dur * Taxa)];
        // puxa o ar, depois o grito longo que racha no fim
        Ar(buf, 0.05f, 0.35f, 0.3f, 1100f, rnd);
        Voz(buf, 0.45f, 2.7f, 330f, 270f, 1f, new[] { 820f, 1250f, 2650f }, 0.85f, rnd, subir: 1.25f);
        return Fechar("Grito", buf);
    }

    // ar passando: ruído filtrado com um envelope rápido (inspiração)
    private static void Ar(float[] buf, float inicio, float dur, float volume, float centro, System.Random rnd)
    {
        var bp = new Biquad(centro, 1.2f);
        int a = (int)(inicio * Taxa), n = (int)(dur * Taxa);
        for (int i = 0; i < n && a + i < buf.Length; i++)
        {
            float x = i / (float)n;
            float env = Mathf.Sin(x * Mathf.PI) * (0.75f + 0.25f * Mathf.Sin(i * 2f * Mathf.PI * 13f / Taxa));
            buf[a + i] += bp.Passar((float)rnd.NextDouble() * 2f - 1f) * env * volume * 2.2f;
        }
    }

    // voz: pulsos da garganta (f0 caindo ou subindo) + ar, pelos formantes
    private static void Voz(float[] buf, float inicio, float dur, float f0De, float f0Ate, float volume, float[] formantes, float rouco, System.Random rnd, float subir = 0f)
    {
        var f = new Biquad[formantes.Length];
        for (int k = 0; k < formantes.Length; k++) f[k] = new Biquad(formantes[k], k == 0 ? 5f : 7f);
        var grave = new Biquad(150f, 0.7f);
        int a = (int)(inicio * Taxa), n = (int)(dur * Taxa);
        float fase = 0f, jitter = 0f;
        for (int i = 0; i < n && a + i < buf.Length; i++)
        {
            float x = i / (float)n;
            // no grito o tom sobe no começo (o desespero) e cai no fim
            float f0 = Mathf.Lerp(f0De, f0Ate, x * x);
            if (subir > 0f) f0 *= Mathf.Lerp(1f, subir, Mathf.Sin(Mathf.Min(1f, x * 2.2f) * Mathf.PI * 0.5f)) * Mathf.Lerp(1f, 0.85f, Mathf.Max(0f, x - 0.7f) / 0.3f);
            if (i % 200 == 0) jitter = ((float)rnd.NextDouble() - 0.5f) * 0.04f * (1f + rouco);
            f0 *= 1f + 0.025f * Mathf.Sin(i * 2f * Mathf.PI * 5.5f / Taxa) + jitter;
            fase += f0 / Taxa;
            if (fase >= 1f) fase -= 1f;
            // pulso da glote: sobe devagar, fecha rápido
            float pulso = fase < 0.6f ? Mathf.Sin(fase / 0.6f * Mathf.PI * 0.5f) : Mathf.Cos((fase - 0.6f) / 0.4f * Mathf.PI * 0.5f);
            pulso = pulso * 2f - 1f;
            float ar = ((float)rnd.NextDouble() * 2f - 1f) * (0.25f + 0.55f * rouco);
            float fonte = pulso * (1f - 0.35f * rouco) + ar;
            float saida = 0f;
            for (int k = 0; k < f.Length; k++) saida += f[k].Passar(fonte) * (k == 0 ? 1f : k == 1 ? 0.7f : 0.35f);
            saida += grave.Passar(pulso) * 0.15f;
            // rouquidão: satura um pouco
            saida = (float)System.Math.Tanh(saida * (1.5f + 2.5f * rouco)) * 0.6f;
            float env = Mathf.Min(1f, x / 0.06f) * Mathf.Min(1f, (1f - x) / 0.25f);
            buf[a + i] += saida * env * volume;
        }
    }

    private static AudioClip Fechar(string nome, float[] buf)
    {
        float pico = 0.001f;
        foreach (var v in buf) pico = Mathf.Max(pico, Mathf.Abs(v));
        for (int i = 0; i < buf.Length; i++) buf[i] = buf[i] / pico * 0.85f;
        var c = AudioClip.Create(nome, buf.Length, 1, Taxa, false);
        c.SetData(buf, 0);
        return c;
    }

    // filtro passa-faixa simples (RBJ)
    private class Biquad
    {
        private readonly float b0, b1, b2, a1, a2;
        private float x1, x2, y1, y2;

        public Biquad(float freq, float q)
        {
            float w = 2f * Mathf.PI * freq / Taxa, alfa = Mathf.Sin(w) / (2f * q), a0 = 1f + alfa;
            b0 = alfa / a0; b1 = 0f; b2 = -alfa / a0;
            a1 = -2f * Mathf.Cos(w) / a0; a2 = (1f - alfa) / a0;
        }

        public float Passar(float x)
        {
            float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
            x2 = x1; x1 = x; y2 = y1; y1 = y;
            return y;
        }
    }
}
