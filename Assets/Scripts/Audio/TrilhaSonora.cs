using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using StarterAssets;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Trilha sonora que muda com o que o Cândido está vivendo: explorando lá fora, dentro de uma casa,
/// viajando no trem, em perigo (pouca vida ou sanidade), em combate, na cena final e nos créditos.
/// Troca com fade entre duas faixas. Cada situação aceita uma música de verdade (campo do Inspector);
/// sem ela, a música é gerada pelo próprio jogo (sintetizada na hora, sem arquivo de áudio).
/// Instala-se sozinha nas cenas que têm o jogador.
/// </summary>
public class TrilhaSonora : MonoBehaviour
{
    public enum Estado { Nenhum, Explorando, DentroDeCasa, NoTrem, Perigo, Combate, Final, Creditos }

    [Header("Músicas (vazio = gerada pelo jogo)")]
    public AudioClip explorando;
    public AudioClip dentroDeCasa;
    public AudioClip noTrem;
    public AudioClip perigo;
    public AudioClip combate;
    public AudioClip final;
    public AudioClip creditos;

    [Header("Mixagem")]
    [Range(0f, 1f)] public float volume = 0.3f;
    [Tooltip("Segundos do fade entre uma música e outra.")]
    public float tempoTroca = 2.5f;
    [Tooltip("Segundos que uma situação precisa durar para a música trocar (evita trocar ao passar pela porta).")]
    public float firmeza = 1.5f;

    public static TrilhaSonora Instance { get; private set; }
    public Estado Atual { get; private set; } = Estado.Nenhum;

    private AudioSource[] faixas;
    private int ativa;
    private Estado? forcado;
    private Estado candidato = Estado.Nenhum;
    private float candidatoDesde;
    private TrainInteraction[] trens = new TrainInteraction[0];
    private Transform jogador;
    private Coroutine troca;
    private static readonly Dictionary<Estado, AudioClip> gerados = new Dictionary<Estado, AudioClip>();
    // amostras calculadas em segundo plano (o AudioClip só pode ser criado na thread principal)
    private static readonly ConcurrentDictionary<Estado, float[]> prontas = new ConcurrentDictionary<Estado, float[]>();
    private static Task preparo;

    // ------------------------------------------------------------------ instalação

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AoIniciar()
    {
        Instalar();
        SceneManager.sceneLoaded -= AoCarregar;
        SceneManager.sceneLoaded += AoCarregar;
    }

    private static void AoCarregar(Scene s, LoadSceneMode m) => Instalar();

    private static void Instalar()
    {
        if (FindFirstObjectByType<TrilhaSonora>() != null) return;
        if (FindFirstObjectByType<FirstPersonController>(FindObjectsInactive.Include) == null) return; // só nas cenas de jogo
        new GameObject("Trilha Sonora").AddComponent<TrilhaSonora>();
    }

    /// <summary>Prende a música numa situação (cena final, créditos), ignorando o resto.</summary>
    public static void Forcar(Estado e) { if (Instance != null) Instance.forcado = e; }
    public static void Liberar() { if (Instance != null) Instance.forcado = null; }

    private void Awake()
    {
        Instance = this;
        faixas = new AudioSource[2];
        for (int i = 0; i < 2; i++)
        {
            var a = gameObject.AddComponent<AudioSource>();
            a.loop = true; a.playOnAwake = false; a.spatialBlend = 0f; a.volume = 0f;
            a.priority = 0;
            faixas[i] = a;
        }
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Start()
    {
        trens = FindObjectsByType<TrainInteraction>(FindObjectsSortMode.None);
        var fpc = FindFirstObjectByType<FirstPersonController>();
        jogador = fpc != null ? fpc.transform : null;

        // gera as músicas que faltam fora da thread do jogo (sem engasgo quando cada uma toca pela primeira vez)
        if (preparo == null || preparo.IsCompleted)
            preparo = Task.Run(() =>
            {
                foreach (Estado e in System.Enum.GetValues(typeof(Estado)))
                    if (e != Estado.Nenhum && !prontas.ContainsKey(e)) prontas[e] = Sintetizador.Amostras(e);
            });
    }

    // ------------------------------------------------------------------ escolha da música

    private void Update()
    {
        Estado alvo = forcado ?? Decidir();
        bool urgente = forcado != null || alvo == Estado.Combate;
        if (alvo != candidato) { candidato = alvo; candidatoDesde = Time.unscaledTime; }
        if (alvo != Atual && (urgente || Time.unscaledTime - candidatoDesde >= firmeza)) Tocar(alvo);
    }

    private Estado Decidir()
    {
        if (ArmasDoJogador.EmCombate) return Estado.Combate;
        var stats = PlayerStats.Instance;
        if (stats != null && !stats.Morto && (stats.vida.Fracao < 0.25f || stats.sanidade.Fracao < 0.2f)) return Estado.Perigo;
        foreach (var t in trens)
        {
            if (t == null) continue;
            bool perto = jogador != null && Vector3.Distance(jogador.position, t.transform.position) < 18f;
            if (t.IsInsideTrain || (perto && Mathf.Abs(t.VelocidadeAtual) > 0.3f)) return Estado.NoTrem;
        }
        if (Estrutura.AlgumaComJogador) return Estado.DentroDeCasa;
        return Estado.Explorando;
    }

    private void Tocar(Estado e)
    {
        Atual = e;
        var clip = ClipDe(e);
        if (troca != null) StopCoroutine(troca);
        troca = StartCoroutine(Trocar(clip));
    }

    private IEnumerator Trocar(AudioClip clip)
    {
        var sai = faixas[ativa];
        ativa = 1 - ativa;
        var entra = faixas[ativa];
        entra.clip = clip;
        entra.volume = 0f;
        if (clip != null) entra.Play();
        float volSai = sai.volume;
        for (float t = 0f; t < tempoTroca; t += Time.unscaledDeltaTime)
        {
            float k = t / tempoTroca;
            entra.volume = Mathf.Lerp(0f, volume, k);
            sai.volume = Mathf.Lerp(volSai, 0f, k);
            yield return null;
        }
        entra.volume = volume;
        sai.volume = 0f;
        sai.Stop();
        troca = null;
    }

    private AudioClip ClipDe(Estado e)
    {
        AudioClip proprio = e switch
        {
            Estado.Explorando => explorando, Estado.DentroDeCasa => dentroDeCasa, Estado.NoTrem => noTrem,
            Estado.Perigo => perigo, Estado.Combate => combate, Estado.Final => final, Estado.Creditos => creditos, _ => null,
        };
        if (proprio != null) return proprio;
        if (e == Estado.Nenhum) return null;
        if (!gerados.TryGetValue(e, out var c) || c == null)
        {
            c = prontas.TryGetValue(e, out var amostras) ? Sintetizador.Clip(e, amostras) : Sintetizador.Gerar(e);
            gerados[e] = c;
        }
        return c;
    }
}

/// <summary>
/// As músicas geradas pelo jogo. Tudo é escrito "dando a volta" no fim do buffer, então as notas que
/// passam do fim continuam no começo e a faixa repete sem emenda.
/// </summary>
public static class Sintetizador
{
    private const int Taxa = 22050;

    public static AudioClip Gerar(TrilhaSonora.Estado e) => Clip(e, Amostras(e));

    public static AudioClip Clip(TrilhaSonora.Estado e, float[] b)
    {
        var clip = AudioClip.Create("Trilha " + e, b.Length, 1, Taxa, false);
        clip.SetData(b, 0);
        return clip;
    }

    /// <summary>As amostras de uma faixa (só conta, sem Unity: pode rodar fora da thread principal).</summary>
    public static float[] Amostras(TrilhaSonora.Estado e)
    {
        float[] b;
        switch (e)
        {
            case TrilhaSonora.Estado.Explorando: b = Explorando(); break;
            case TrilhaSonora.Estado.DentroDeCasa: b = Casa(); break;
            case TrilhaSonora.Estado.NoTrem: b = Trem(); break;
            case TrilhaSonora.Estado.Perigo: b = Perigo(); break;
            case TrilhaSonora.Estado.Combate: b = Combate(); break;
            case TrilhaSonora.Estado.Final: b = Final(); break;
            default: b = Creditos(); break;
        }
        Normalizar(b, 0.8f);
        return b;
    }

    // ------------------------------------------------------------------ as faixas

    // lá fora: acordes lentos e melancólicos (lá menor) e notas soltas, como um violão ao longe
    private static float[] Explorando()
    {
        var b = Buffer(32f);
        int[][] acordes = { new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 55, 60, 64 }, new[] { 55, 59, 62 } };
        for (int i = 0; i < 4; i++)
        {
            Pad(b, i * 8f, 8f, acordes[i], 0.07f, 2.5f, 3f);
            Corda(b, i * 8f, acordes[i][0] - 12, 0.12f, 4f);
        }
        int[] escala = { 69, 72, 74, 76, 79, 81 };
        var rnd = new System.Random(7);
        for (float t = 1f; t < 32f; t += 2f)
            if (rnd.NextDouble() < 0.6) Corda(b, t + (float)rnd.NextDouble() * 0.3f, escala[rnd.Next(escala.Length)], 0.1f, 1.8f);
        return b;
    }

    // dentro de casa: um zumbido grave e uma caixinha de música desafinada
    private static float[] Casa()
    {
        var b = Buffer(24f);
        Drone(b, 38, 0.05f, 0.07f);
        Drone(b, 45, 0.03f, 0.05f);
        int[] notas = { 74, 77, 81, 84, 86, 89 };
        var rnd = new System.Random(13);
        for (float t = 0.5f; t < 24f; t += 1.5f)
            if (rnd.NextDouble() < 0.45) Sino(b, t, notas[rnd.Next(notas.Length)], 0.08f, 2.5f);
        Sino(b, 17.3f, 75, 0.06f, 4f); // a nota errada
        return b;
    }

    // no trem: o "tchuc-tchuc" dos trilhos, baixo marcando e uma melodia de viagem (mi menor)
    private static float[] Trem()
    {
        const float batida = 0.625f; // 96 bpm
        var b = Buffer(batida * 32f);
        int[] baixos = { 40, 36, 43, 38 };
        int[][] acordes = { new[] { 64, 67, 71 }, new[] { 60, 64, 67 }, new[] { 62, 67, 71 }, new[] { 62, 66, 69 } };
        for (int compasso = 0; compasso < 8; compasso++)
        {
            float c0 = compasso * 4f * batida;
            int g = compasso % 4;
            Pad(b, c0, 4f * batida, acordes[g], 0.035f, 0.4f, 0.8f);
            Corda(b, c0, baixos[g], 0.22f, 0.9f);
            Corda(b, c0 + 1.5f * batida, baixos[g], 0.14f, 0.5f);
            Corda(b, c0 + 2f * batida, baixos[g] + 7, 0.18f, 0.8f);
            for (int o = 0; o < 8; o++) Ruido(b, c0 + o * batida / 2f, o % 2 == 0 ? 0.1f : 0.05f, 0.07f, 0.15f);
        }
        int[] melodia = { 64, 67, 71, 72, 71, 67, 66, 67, 64, 67, 71, 74, 72, 71, 69, 71 };
        for (int i = 0; i < melodia.Length; i++) Corda(b, (16 + i) * batida, melodia[i], 0.11f, 0.9f);
        return b;
    }

    // perigo: coração batendo e dois zumbidos que brigam entre si
    private static float[] Perigo()
    {
        var b = Buffer(16f);
        Drone(b, 37, 0.05f, 0.1f);
        Drone(b, 38, 0.05f, 0.13f);
        Drone(b, 88, 0.006f, 0.4f);
        for (float t = 0f; t < 16f; t += 1f) { Bumbo(b, t, 0.4f); Bumbo(b, t + 0.28f, 0.25f); }
        return b;
    }

    // combate: pulsação rápida, baixo insistente e acordes ásperos
    private static float[] Combate()
    {
        const float batida = 60f / 140f;
        var b = Buffer(batida * 32f);
        int[] raizes = { 33, 33, 29, 31 };
        for (int compasso = 0; compasso < 8; compasso++)
        {
            float c0 = compasso * 4f * batida;
            int r = raizes[compasso % 4];
            for (int q = 0; q < 4; q++) Bumbo(b, c0 + q * batida, 0.45f);
            for (int o = 0; o < 8; o++)
            {
                Corda(b, c0 + o * batida / 2f, r + 12, 0.14f, 0.18f);
                Ruido(b, c0 + o * batida / 2f + batida / 4f, 0.04f, 0.03f, 0.6f);
            }
            Pad(b, c0 + 1.5f * batida, 0.35f, new[] { 57 + (r - 33), 58 + (r - 33) }, 0.05f, 0.01f, 0.2f);
            Pad(b, c0 + 3.5f * batida, 0.35f, new[] { 64 + (r - 33), 65 + (r - 33) }, 0.04f, 0.01f, 0.2f);
        }
        return b;
    }

    // a cena final: grave parado, uma dissonância que sobe e um coração fraco
    private static float[] Final()
    {
        var b = Buffer(30f);
        Drone(b, 33, 0.07f, 0.05f);
        Drone(b, 34, 0.05f, 0.07f);
        Pad(b, 6f, 20f, new[] { 69, 70 }, 0.025f, 8f, 6f);
        Pad(b, 14f, 14f, new[] { 81, 82 }, 0.015f, 6f, 6f);
        for (float t = 0f; t < 30f; t += 2f) Bumbo(b, t, 0.18f);
        return b;
    }

    // créditos: lá menor lento, melodia triste por cima
    private static float[] Creditos()
    {
        var b = Buffer(40f);
        int[][] acordes = { new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 55, 60, 64 }, new[] { 56, 59, 64 } };
        int[][] frases = { new[] { 76, 72, 69 }, new[] { 72, 69, 65 }, new[] { 72, 67, 64 }, new[] { 71, 68, 64 } };
        for (int i = 0; i < 8; i++)
        {
            float t0 = i * 5f;
            int g = i % 4;
            Pad(b, t0, 5f, acordes[g], 0.05f, 1.5f, 2.5f);
            Corda(b, t0, acordes[g][0] - 12, 0.12f, 4f);
            for (int n = 0; n < 3; n++) Corda(b, t0 + n * 1.5f, frases[g][n] + (i >= 4 && n == 0 ? 12 : 0), 0.13f, 2.5f);
        }
        return b;
    }

    // ------------------------------------------------------------------ instrumentos

    private static float[] Buffer(float segundos) => new float[Mathf.RoundToInt(segundos * Taxa)];
    private static float Hz(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);
    private static void Somar(float[] b, int i, float v) { b[((i % b.Length) + b.Length) % b.Length] += v; }

    // acorde sustentado, com duas vozes levemente desafinadas por nota (som de órgão/cordas)
    private static void Pad(float[] b, float t0, float dur, int[] notas, float amp, float ataque, float soltura)
    {
        int ini = Mathf.RoundToInt(t0 * Taxa), n = Mathf.RoundToInt((dur + soltura) * Taxa);
        foreach (int nota in notas)
        {
            float f = Hz(nota);
            for (int s = 0; s < n; s++)
            {
                float t = s / (float)Taxa;
                float env = Mathf.Min(1f, t / Mathf.Max(0.01f, ataque)) * (t > dur ? Mathf.Max(0f, 1f - (t - dur) / soltura) : 1f);
                if (env <= 0f) continue;
                float w = 2f * Mathf.PI * t;
                float v = Mathf.Sin(w * f * 0.998f) + Mathf.Sin(w * f * 1.002f) + 0.3f * Mathf.Sin(w * f * 2f);
                Somar(b, ini + s, v * amp * env * 0.45f);
            }
        }
    }

    // nota tocada (violão/piano simples): ataque rápido e queda exponencial
    private static void Corda(float[] b, float t0, int nota, float amp, float queda)
    {
        float f = Hz(nota);
        int ini = Mathf.RoundToInt(t0 * Taxa), n = Mathf.RoundToInt(queda * 3f * Taxa);
        for (int s = 0; s < n; s++)
        {
            float t = s / (float)Taxa;
            float env = Mathf.Min(1f, t / 0.005f) * Mathf.Exp(-t * 3f / queda);
            float w = 2f * Mathf.PI * f * t;
            float v = Mathf.Sin(w) + 0.35f * Mathf.Sin(2f * w) * Mathf.Exp(-t * 4f) + 0.12f * Mathf.Sin(3f * w) * Mathf.Exp(-t * 7f);
            Somar(b, ini + s, v * amp * env);
        }
    }

    // sino/caixinha de música: harmônicos fora da série, cada um some num tempo
    private static void Sino(float[] b, float t0, int nota, float amp, float queda)
    {
        float f = Hz(nota);
        int ini = Mathf.RoundToInt(t0 * Taxa), n = Mathf.RoundToInt(queda * 3f * Taxa);
        for (int s = 0; s < n; s++)
        {
            float t = s / (float)Taxa;
            float w = 2f * Mathf.PI * f * t;
            float v = Mathf.Sin(w) * Mathf.Exp(-t * 2.5f / queda) + 0.5f * Mathf.Sin(w * 2.76f) * Mathf.Exp(-t * 6f / queda) + 0.25f * Mathf.Sin(w * 5.4f) * Mathf.Exp(-t * 12f / queda);
            Somar(b, ini + s, v * amp * Mathf.Min(1f, t / 0.002f));
        }
    }

    // zumbido contínuo do começo ao fim (frequência ajustada para fechar ciclos inteiros: sem estalo na volta)
    private static void Drone(float[] b, int nota, float amp, float lfo)
    {
        float dur = b.Length / (float)Taxa;
        float f = Mathf.Round(Hz(nota) * dur) / dur;
        float l = Mathf.Max(1f, Mathf.Round(lfo * dur)) / dur;
        for (int s = 0; s < b.Length; s++)
        {
            float t = s / (float)Taxa;
            float w = 2f * Mathf.PI * f * t;
            float v = (Mathf.Sin(w) + 0.4f * Mathf.Sin(2f * w)) * (0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * l * t));
            b[s] += v * amp;
        }
    }

    // batida grave (bumbo / coração)
    private static void Bumbo(float[] b, float t0, float amp)
    {
        int ini = Mathf.RoundToInt(t0 * Taxa), n = Mathf.RoundToInt(0.35f * Taxa);
        float fase = 0f;
        for (int s = 0; s < n; s++)
        {
            float t = s / (float)Taxa;
            float f = 45f + 55f * Mathf.Exp(-t * 18f);
            fase += 2f * Mathf.PI * f / Taxa;
            Somar(b, ini + s, Mathf.Sin(fase) * Mathf.Exp(-t * 9f) * amp);
        }
    }

    // ruído curto filtrado (trilho, chimbal): brilho = 0 abafado ... 1 agudo
    private static void Ruido(float[] b, float t0, float amp, float queda, float brilho)
    {
        int ini = Mathf.RoundToInt(t0 * Taxa), n = Mathf.RoundToInt(queda * 4f * Taxa);
        var rnd = new System.Random(ini);
        float y = 0f, k = Mathf.Lerp(0.05f, 0.9f, brilho);
        for (int s = 0; s < n; s++)
        {
            float t = s / (float)Taxa;
            float x = (float)(rnd.NextDouble() * 2.0 - 1.0);
            y += k * (x - y);
            Somar(b, ini + s, y * amp * Mathf.Exp(-t / queda));
        }
    }

    private static void Normalizar(float[] b, float pico)
    {
        float max = 0f;
        foreach (var v in b) max = Mathf.Max(max, Mathf.Abs(v));
        if (max < 1e-5f) return;
        float g = pico / max;
        for (int i = 0; i < b.Length; i++) b[i] *= g;
    }
}
