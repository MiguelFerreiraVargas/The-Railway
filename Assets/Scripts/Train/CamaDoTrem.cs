using System.Collections;
using System.Linq;
using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// A barraca com o saco de dormir no vagão do trem: ganha colisão e vira o lugar de dormir.
/// Dormir escurece a tela, passa algumas horas (recupera vida, sanidade e fôlego, mas dá fome
/// e sede) e salva o jogo. Só de novo depois de um tempo. O Cândido deita no saco de dormir
/// enquanto a tela escurece e levanta dele quando ela clareia. Montada quando a cena da viagem
/// carrega, sem mexer na cena.
/// </summary>
public class CamaDoTrem : Interagivel
{
    [Header("Dormir")]
    public float vida = 30f;
    public float sanidade = 35f;
    public float fome = 12f;
    public float sede = 15f;
    public float higiene = 5f;
    [Tooltip("Tempo (s, de jogo) até dar sono de novo.")]
    public float intervalo = 180f;

    public static bool Dormindo { get; private set; }

    private TrainInteraction trem;
    private float proximoSono;

    private static readonly string[] sonhos =
    {
        "Sonhei com o apito... e com vozes que não vêm mais.",
        "Dormi. Pouco, mas dormi. O ferro do vagão ainda está frio.",
        "Acordei com o coração na boca. Era só o vento na lona.",
        "Ninguém no sonho falou comigo. Só o trem.",
    };

    public override string Texto => "DORMIR";
    public override float Prioridade => 0.6f;
    public override bool Disponivel => base.Disponivel && !Dormindo && trem != null && !trem.IsInsideTrain && !trem.Subindo && !trem.Descendo;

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
        Dormindo = false;
        if (FindFirstObjectByType<ChegadaBase>(FindObjectsInactive.Include) == null) return; // só na cena da viagem
        foreach (var t in FindObjectsByType<TrainInteraction>(FindObjectsSortMode.None))
        {
            if (t.GetComponentInChildren<CamaDoTrem>(true) != null) continue;
            var raiz = t.transform.root;
            var tenda = raiz.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "Shelter_tent");
            var sacos = raiz.GetComponentsInChildren<Transform>(true).Where(x => x.name.StartsWith("sleeping_bag")).ToList();
            if (tenda == null && sacos.Count == 0) continue;
            var ancora = tenda != null ? tenda : sacos[0];
            var cama = new GameObject("Cama do Trem").transform;
            cama.SetParent(ancora.parent, false);
            cama.SetPositionAndRotation(ancora.position, ancora.rotation);
            if (tenda != null) tenda.SetParent(cama, true);
            foreach (var s in sacos) s.SetParent(cama, true);

            // colisão: a lona pelo formato dela, os sacos como caixas
            if (tenda != null)
                foreach (var mf in tenda.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null && mf.GetComponent<Collider>() == null)
                        mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            foreach (var s in sacos)
                foreach (var mf in s.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null && mf.GetComponent<Collider>() == null)
                        mf.gameObject.AddComponent<BoxCollider>();

            var c = cama.gameObject.AddComponent<CamaDoTrem>();
            c.trem = t;
        }
    }

    public override void Interagir()
    {
        if (!Disponivel) return;
        if (ArmasDoJogador.EmCombate) { Narrador.Falar("Dormir agora? Com eles por perto? Não."); return; }
        if (VirusVioleta.Intoxicacao > 0.1f) { Narrador.Falar("Não consigo nem respirar direito... dormir assim, não."); return; }
        if (Time.time < proximoSono) { Narrador.Falar("Ainda não estou com sono."); return; }
        StartCoroutine(Dormir());
    }

    private IEnumerator Dormir()
    {
        Dormindo = true;
        Cutscene.Entrar();
        var stats = PlayerStats.Instance;
        var fpc = stats != null ? stats.Jogador : FindFirstObjectByType<FirstPersonController>();
        bool fpcAntes = fpc != null && fpc.enabled;
        if (fpc != null) fpc.enabled = false;
        var corpo = fpc != null ? fpc.GetComponentInChildren<CorpoAnimado>() : null;
        var cc = fpc != null ? fpc.GetComponent<CharacterController>() : null;
        bool ccAntes = cc != null && cc.enabled;

        var tela = MontarTela();
        var som = SomAmbiente();

        // vai até o saco de dormir (anda, sobe no vagão) e deita; só então a tela escurece
        if (fpc != null && corpo != null && LugarDeDeitar(fpc.transform, out var lugar, out var rumo))
        {
            if (cc != null) cc.enabled = false;
            yield return Deitar(fpc.transform, corpo, lugar, rumo);
        }

        // 1) o vagão vai escurecendo pelas bordas, ainda dá para ver o lugar por um instante
        for (float t = 0f; t < 1f; t += Time.deltaTime / 2.2f)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            tela.escuro.color = new Color(0f, 0f, 0f, 0.5f * k);
            tela.vinheta.color = new Color(0f, 0f, 0f, 0.95f * k);
            if (som != null) som.volume = 0.18f * k;
            yield return null;
        }
        yield return new WaitForSeconds(0.7f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.1f) { tela.escuro.color = new Color(0f, 0f, 0f, Mathf.Lerp(0.5f, 1f, t)); yield return null; }
        tela.escuro.color = Color.black;

        // 2) o relógio de estação passa as horas
        int horaIni = 22, minIni = 10 + Random.Range(0, 5) * 10;
        const float horas = 6f;
        tela.relogio.alpha = 0f;
        tela.Ponteiros(horaIni, minIni);
        tela.Digital(horaIni, minIni);
        tela.texto.text = "";
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f) { tela.relogio.alpha = t; yield return null; }
        tela.relogio.alpha = 1f;

        // o que muda é medido de verdade (os limites de 0 a 100 contam)
        var antes = stats != null ? Valores(stats) : null;
        if (stats != null)
        {
            stats.Curar(vida);
            stats.Acalmar(sanidade);
            stats.Comer(-fome);
            stats.Beber(-sede);
            stats.Lavar(-higiene);
            if (stats.Jogador != null) stats.Jogador.staminaAtual = stats.Jogador.staminaMax;
        }
        var depois = stats != null ? Valores(stats) : null;
        proximoSono = Time.time + intervalo;

        bool salvou = false;
        const float giro = 3.6f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / giro)
        {
            // devagar no começo, rápido no meio, assenta no fim
            float k = Mathf.SmoothStep(0f, 1f, t);
            float total = (horaIni * 60f + minIni) + k * horas * 60f;
            int h = Mathf.FloorToInt(total / 60f) % 24, m = Mathf.FloorToInt(total % 60f);
            tela.Ponteiros(total / 60f, total % 60f);
            tela.Digital(h, m);
            // salva no meio da noite, com a tela preta (como uma cama de save)
            if (!salvou && t > 0.5f)
            {
                salvou = true;
                var save = FindFirstObjectByType<GameSaveController>();
                if (save != null && save.player != null && save.playTimeTracker != null)
                {
                    save.SaveGame(GameSaveController.ChooseAutoSaveSlot());
                    tela.texto.text = "<size=70%>jogo salvo</size>";
                }
            }
            yield return null;
        }
        yield return new WaitForSeconds(0.6f);
        for (float t = 1f; t > 0f; t -= Time.deltaTime / 0.5f) { tela.relogio.alpha = t; tela.texto.alpha = t; yield return null; }
        tela.relogio.alpha = 0f;

        // 3) acorda: o vagão volta aos poucos e o resumo do que mudou aparece por um instante
        tela.texto.alpha = 1f;
        tela.texto.text = depois != null ? Resumo(antes, depois) : "";
        tela.texto.rectTransform.anchoredPosition = new Vector2(0f, -330f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 2.4f)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            tela.escuro.color = new Color(0f, 0f, 0f, 1f - k);
            tela.vinheta.color = new Color(0f, 0f, 0f, 0.95f * (1f - k * 0.75f));
            if (som != null) som.volume = 0.18f * (1f - k);
            yield return null;
        }
        tela.escuro.color = Color.clear;
        if (corpo != null && corpo.Levantar < 0.999f)
        {
            // levanta do saco de dormir (deitado -> sentado -> apoiado no joelho -> de pé)
            for (float t = 0f; t < 1f; t += Time.deltaTime / 3.2f) { corpo.Levantar = Mathf.SmoothStep(0f, 1f, t); yield return null; }
            corpo.Levantar = 1f;
            // anda até a beirada, desce do vagão e volta para onde estava antes de deitar
            if (subiu)
            {
                yield return Caminhar(fpc.transform, beiraVagao, 1.2f);
                yield return Escalar(fpc.transform, corpo, beiraChao);
            }
            yield return Caminhar(fpc.transform, ondeEstava);
        }
        if (cc != null && ccAntes) cc.enabled = true;
        if (fpc != null && fpcAntes) fpc.enabled = true;
        Dormindo = false;
        Cutscene.Sair();
        Narrador.Falar(sonhos[Random.Range(0, sonhos.Length)]);
        yield return new WaitForSeconds(2.6f);
        for (float t = 1f; t > 0f; t -= Time.deltaTime / 0.8f)
        {
            tela.texto.alpha = t;
            tela.vinheta.color = new Color(0f, 0f, 0f, 0.24f * t);
            yield return null;
        }
        if (som != null) Destroy(som.gameObject);
        Destroy(tela.raiz);
    }

    // Onde o jogador fica para o corpo deitado cair em cima do saco (ou da barraca), e para que lado:
    // ao longo do comprimento do saco, virado o mínimo possível em relação a onde ele olha
    private bool LugarDeDeitar(Transform jogador, out Vector3 lugar, out Quaternion rumo)
    {
        lugar = jogador.position; rumo = jogador.rotation;
        var mf = GetComponentsInChildren<MeshFilter>(true).Where(m => m.sharedMesh != null && m.name.ToLowerInvariant().Contains("sleeping"))
            .Concat(GetComponentsInChildren<MeshFilter>(true).Where(m => m.sharedMesh != null && m.transform.parent != null && m.transform.parent.name.StartsWith("sleeping_bag")))
            .FirstOrDefault() ?? GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(m => m.sharedMesh != null);
        if (mf == null) return false;
        var b = mf.sharedMesh.bounds;
        Vector3 centro = mf.transform.TransformPoint(b.center);
        // o eixo mais comprido do saco, deitado no chão
        Vector3 eixo = Vector3.zero; float maior = 0f;
        for (int i = 0; i < 3; i++)
        {
            Vector3 e = mf.transform.TransformVector(i == 0 ? new Vector3(b.size.x, 0, 0) : i == 1 ? new Vector3(0, b.size.y, 0) : new Vector3(0, 0, b.size.z));
            e.y = 0f;
            if (e.magnitude > maior) { maior = e.magnitude; eixo = e; }
        }
        if (eixo.sqrMagnitude < 1e-4f) return false;
        eixo.Normalize();
        if (Vector3.Dot(eixo, jogador.forward) < 0f) eixo = -eixo;
        rumo = Quaternion.LookRotation(eixo, Vector3.up);
        // deitado, o quadril fica uns 0,5 m atrás do ponto do jogador: o quadril vai no meio do saco,
        // e o "chão" do corpo é o tampo do saco (que fica em cima do vagão)
        float topo = centro.y;
        foreach (var h in Physics.RaycastAll(centro + Vector3.up * 1.5f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            if (h.collider.transform.IsChildOf(transform) || h.collider.transform.IsChildOf(mf.transform)) { topo = h.point.y; break; }
        lugar = new Vector3(centro.x, topo, centro.z) + eixo * 0.5f;
        return true;
    }

    private Vector3 ondeEstava;

    private Vector3 beiraChao, beiraVagao;
    private bool subiu;

    // anda pelo chão (a animação de andar vem do próprio deslocamento), virando para onde vai
    private static IEnumerator Caminhar(Transform j, Vector3 para, float velocidade = 1.5f)
    {
        Vector3 de = j.position;
        Vector3 d = para - de; d.y = 0f;
        float dist = d.magnitude;
        if (dist < 0.05f) { j.position = para; yield break; }
        var rumo = Quaternion.LookRotation(d / dist, Vector3.up);
        for (float s = 0f; s < dist; s += Time.deltaTime * velocidade)
        {
            var p = Vector3.Lerp(de, para, s / dist);
            j.SetPositionAndRotation(p, Quaternion.RotateTowards(j.rotation, rumo, 360f * Time.deltaTime));
            yield return null;
        }
        j.position = para;
    }

    // sobe (ou desce) a lateral do vagão: agacha, impulsiona e passa a perna, sem pular de uma vez
    private static IEnumerator Escalar(Transform j, CorpoAnimado corpo, Vector3 para, float tempo = 1.1f)
    {
        Vector3 de = j.position;
        bool subindo = para.y > de.y;
        for (float t = 0f; t < 1f; t += Time.deltaTime / tempo)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            // a altura vem antes do avanço quando sobe (apoia e ergue o corpo) e depois quando desce
            float ky = subindo ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.5f)) : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.5f - 0.5f));
            var p = new Vector3(Mathf.Lerp(de.x, para.x, k), Mathf.Lerp(de.y, para.y, ky), Mathf.Lerp(de.z, para.z, k));
            j.position = p;
            if (corpo != null) corpo.Levantar = 1f - 0.3f * Mathf.Sin(t * Mathf.PI); // agachado no meio do esforço
            yield return null;
        }
        j.position = para;
        if (corpo != null) corpo.Levantar = 1f;
    }

    // onde ele sobe: a lateral do vagão do lado em que ele está (o primeiro sólido entre ele e o saco)
    private void AcharBeira(Transform j, Vector3 lugar)
    {
        subiu = false;
        Vector3 alvo = new Vector3(lugar.x, j.position.y, lugar.z);
        Vector3 d = alvo - j.position; d.y = 0f;
        float dist = d.magnitude;
        if (lugar.y - j.position.y < 0.4f || dist < 0.1f) return; // já está em cima (ou no mesmo nível)
        d /= dist;
        Vector3 origem = j.position + Vector3.up * 0.5f;
        if (!Physics.Raycast(origem, d, out var hit, dist + 0.5f, ~0, QueryTriggerInteraction.Ignore)) return;
        beiraChao = j.position + d * Mathf.Max(0f, hit.distance - 0.4f);
        beiraVagao = new Vector3(hit.point.x, lugar.y, hit.point.z) + d * 0.45f;
        subiu = true;
    }

    private IEnumerator Deitar(Transform jogador, CorpoAnimado corpo, Vector3 lugar, Quaternion rumo)
    {
        ondeEstava = jogador.position;
        AcharBeira(jogador, lugar);
        if (subiu)
        {
            yield return Caminhar(jogador, beiraChao);
            yield return Escalar(jogador, corpo, beiraVagao);
        }
        yield return Caminhar(jogador, lugar, 1.2f);
        // vira para o comprimento do saco antes de deitar
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f) { jogador.rotation = Quaternion.Slerp(jogador.rotation, rumo, t); yield return null; }
        jogador.SetPositionAndRotation(lugar, rumo);
        // de pé -> apoiado no joelho -> sentado -> deitado
        for (float t = 0f; t < 1f; t += Time.deltaTime / 2.6f) { corpo.Levantar = 1f - Mathf.SmoothStep(0f, 1f, t); yield return null; }
        corpo.Levantar = 0f;
    }

    // vida, fome, sede, sanidade (0 a 100)
    private static float[] Valores(PlayerStats s) => new[] { s.vida.atual, s.fome.atual, s.sede.atual, s.sanidade.atual };

    /// <summary>Último resumo mostrado ao acordar (para testes).</summary>
    public static string UltimoResumo { get; private set; } = "";

    private static string Resumo(float[] a, float[] d)
    {
        string Linha(string nome, float delta, bool bomSubir)
        {
            int v = Mathf.RoundToInt(delta);
            if (v == 0) return null;
            bool bom = (v > 0) == bomSubir;
            string cor = bom ? "#9FD07A" : "#E07A5F";
            return $"{nome} <color={cor}>{(v > 0 ? "+" : "")}{v}</color>";
        }
        var partes = new System.Collections.Generic.List<string>();
        foreach (var l in new[] { Linha("VIDA", d[0] - a[0], true), Linha("SANIDADE", d[3] - a[3], true), Linha("FOME", d[1] - a[1], true), Linha("SEDE", d[2] - a[2], true) })
            if (l != null) partes.Add(l);
        partes.Add("FÔLEGO <color=#9FD07A>cheio</color>");
        UltimoResumo = string.Join("     ", partes);
        return "<size=70%><color=#B8A685>6 horas de descanso</color></size>\n" + UltimoResumo;
    }

    // grilos lá fora (o som de ambiente que a cena já usa), baixinho durante o sono
    private AudioSource SomAmbiente()
    {
        AudioClip clip = null;
        foreach (var a in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            if (a.clip != null && a.clip.name.ToLowerInvariant().Contains("grilo")) { clip = a.clip; break; }
        if (clip == null) return null;
        var go = new GameObject("Som do Sono");
        var src = go.AddComponent<AudioSource>();
        src.clip = clip; src.loop = true; src.spatialBlend = 0f; src.volume = 0f;
        src.Play();
        return src;
    }

    private class Tela
    {
        public GameObject raiz;
        public Image escuro, vinheta;
        public CanvasGroup relogio;
        public RectTransform horas, minutos;
        public TMP_Text digital, texto;

        public void Ponteiros(float hora, float minuto)
        {
            horas.localEulerAngles = new Vector3(0f, 0f, -(hora % 12f) * 30f);
            minutos.localEulerAngles = new Vector3(0f, 0f, -minuto * 6f);
        }

        public void Digital(int h, int m) => digital.text = $"{h:00}:{m:00}";
    }

    private static readonly Color Latao = new Color(0.72f, 0.56f, 0.3f);
    private static readonly Color Mostrador = new Color(0.9f, 0.86f, 0.74f);
    private static readonly Color Tinta = new Color(0.12f, 0.09f, 0.06f);

    private static Tela MontarTela()
    {
        var tela = new Tela();
        var go = new GameObject("Dormindo (tela)");
        tela.raiz = go;
        var cv = go.AddComponent<Canvas>();
        cv.renderMode = RenderMode.ScreenSpaceOverlay;
        cv.sortingOrder = 900;
        var esc = go.AddComponent<CanvasScaler>();
        esc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        esc.referenceResolution = new Vector2(1920f, 1080f);
        esc.matchWidthOrHeight = 1f;

        tela.vinheta = Cheia("Vinheta", go.transform);
        tela.vinheta.sprite = Vinheta();
        tela.vinheta.color = Color.clear;
        tela.escuro = Cheia("Escuro", go.transform);
        tela.escuro.color = Color.clear;

        // relógio de estação: aro de latão, mostrador de papel, doze marcas e dois ponteiros
        var rel = Rect("Relogio", go.transform, new Vector2(300f, 300f));
        rel.anchoredPosition = new Vector2(0f, 40f);
        tela.relogio = rel.gameObject.AddComponent<CanvasGroup>();
        tela.relogio.alpha = 0f; // aparece só quando a tela já está preta
        var circ = Circulo();
        Img(Rect("Aro", rel, new Vector2(300f, 300f)), circ, Latao);
        Img(Rect("Aro Escuro", rel, new Vector2(282f, 282f)), circ, new Color(0.35f, 0.25f, 0.12f));
        Img(Rect("Mostrador", rel, new Vector2(268f, 268f)), circ, Mostrador);
        for (int i = 0; i < 60; i++)
        {
            bool hora = i % 5 == 0;
            var marca = Rect("Marca", rel, new Vector2(hora ? 6f : 2f, hora ? 22f : 9f));
            marca.pivot = new Vector2(0.5f, 0f);
            float a = -i * 6f * Mathf.Deg2Rad;
            float r = hora ? 104f : 116f;
            marca.anchoredPosition = new Vector2(-Mathf.Sin(a) * r, Mathf.Cos(a) * r);
            marca.localEulerAngles = new Vector3(0f, 0f, -i * 6f);
            Img(marca, null, Tinta);
        }
        var fonte = TelaMochila.Instance != null ? TelaMochila.Instance.fonte : null;
        var nome = Rotulo("Nome", rel, "FERROVIA", 15f, Tinta, fonte);
        nome.rectTransform.anchoredPosition = new Vector2(0f, 48f);
        tela.horas = Rect("Horas", rel, new Vector2(9f, 70f));
        tela.horas.pivot = new Vector2(0.5f, 0.1f);
        tela.horas.anchoredPosition = Vector2.zero;
        Img(tela.horas, null, Tinta);
        tela.minutos = Rect("Minutos", rel, new Vector2(5f, 104f));
        tela.minutos.pivot = new Vector2(0.5f, 0.08f);
        tela.minutos.anchoredPosition = Vector2.zero;
        Img(tela.minutos, null, Tinta);
        Img(Rect("Eixo", rel, new Vector2(16f, 16f)), circ, Latao);

        tela.digital = Rotulo("Digital", rel, "", 40f, Latao, fonte);
        tela.digital.rectTransform.anchoredPosition = new Vector2(0f, -200f);
        var sub = Rotulo("Sub", rel, "Algumas horas depois...", 26f, new Color(0.85f, 0.82f, 0.75f), fonte);
        sub.rectTransform.anchoredPosition = new Vector2(0f, -246f);

        tela.texto = Rotulo("Texto", go.transform, "", 30f, new Color(0.88f, 0.84f, 0.76f), fonte);
        tela.texto.rectTransform.sizeDelta = new Vector2(1600f, 120f);
        tela.texto.rectTransform.anchoredPosition = new Vector2(0f, -262f); // "jogo salvo", embaixo do relógio
        return tela;
    }

    private static Image Cheia(string nome, Transform pai)
    {
        var r = Rect(nome, pai, Vector2.zero);
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        var i = r.gameObject.AddComponent<Image>();
        i.raycastTarget = false;
        return i;
    }

    private static RectTransform Rect(string nome, Transform pai, Vector2 tam)
    {
        var r = new GameObject(nome, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(pai, false);
        r.sizeDelta = tam;
        return r;
    }

    private static Image Img(RectTransform r, Sprite s, Color c)
    {
        var i = r.gameObject.AddComponent<Image>();
        i.sprite = s; i.color = c; i.raycastTarget = false;
        return i;
    }

    private static TMP_Text Rotulo(string nome, Transform pai, string t, float tam, Color cor, TMP_FontAsset fonte)
    {
        var r = Rect(nome, pai, new Vector2(600f, 60f));
        var txt = r.gameObject.AddComponent<TextMeshProUGUI>();
        if (fonte != null) txt.font = fonte;
        txt.text = t; txt.fontSize = tam; txt.color = cor;
        txt.alignment = TextAlignmentOptions.Center;
        txt.raycastTarget = false;
        txt.textWrappingMode = TextWrappingModes.NoWrap;
        return txt;
    }

    private static Sprite circulo, vinheta;

    private static Sprite Circulo()
    {
        if (circulo != null) return circulo;
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(n / 2f - d) * 255));
            }
        tex.SetPixels32(px); tex.Apply();
        return circulo = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }

    // escuro nas bordas, claro no meio
    private static Sprite Vinheta()
    {
        if (vinheta != null) return vinheta;
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2((x + 0.5f) / n, (y + 0.5f) / n), new Vector2(0.5f, 0.5f)) / 0.7071f;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 1f, d));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px); tex.Apply();
        return vinheta = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }
}
