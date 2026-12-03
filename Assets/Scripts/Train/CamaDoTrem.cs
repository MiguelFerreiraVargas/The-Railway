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
/// e sede) e salva o jogo. Só de novo depois de um tempo. Montada quando a cena da viagem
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
        var stats = PlayerStats.Instance;
        var fpc = stats != null ? stats.Jogador : FindFirstObjectByType<FirstPersonController>();
        bool fpcAntes = fpc != null && fpc.enabled;
        if (fpc != null) fpc.enabled = false;

        var (tela, preto, texto) = MontarTela();
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.4f) { preto.color = new Color(0f, 0f, 0f, t); yield return null; }
        preto.color = Color.black;
        texto.text = "Algumas horas depois...";
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f) { texto.alpha = t; yield return null; }

        if (stats != null)
        {
            stats.Curar(vida);
            stats.Acalmar(sanidade);
            stats.Comer(-fome);
            stats.Beber(-sede);
            stats.Lavar(-higiene);
            if (stats.Jogador != null) stats.Jogador.staminaAtual = stats.Jogador.staminaMax;
        }
        proximoSono = Time.time + intervalo;

        // salva enquanto a tela está preta (como uma cama de save)
        var save = FindFirstObjectByType<GameSaveController>();
        if (save != null && save.player != null && save.playTimeTracker != null)
        {
            save.SaveGame(GameSaveController.ChooseAutoSaveSlot());
            texto.text = "Algumas horas depois...\n<size=60%>jogo salvo</size>";
        }
        yield return new WaitForSeconds(1.8f);

        for (float t = 1f; t > 0f; t -= Time.deltaTime / 1.6f) { preto.color = new Color(0f, 0f, 0f, t); texto.alpha = t; yield return null; }
        Destroy(tela);
        if (fpc != null && fpcAntes) fpc.enabled = true;
        Dormindo = false;
        Narrador.Falar(sonhos[Random.Range(0, sonhos.Length)]);
    }

    private static (GameObject, Image, TMP_Text) MontarTela()
    {
        var go = new GameObject("Dormindo (tela)");
        var cv = go.AddComponent<Canvas>();
        cv.renderMode = RenderMode.ScreenSpaceOverlay;
        cv.sortingOrder = 900;
        go.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;

        var fundo = new GameObject("Preto", typeof(RectTransform)).GetComponent<RectTransform>();
        fundo.SetParent(go.transform, false);
        fundo.anchorMin = Vector2.zero; fundo.anchorMax = Vector2.one; fundo.offsetMin = fundo.offsetMax = Vector2.zero;
        var img = fundo.gameObject.AddComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0f);

        var tr = new GameObject("Texto", typeof(RectTransform)).GetComponent<RectTransform>();
        tr.SetParent(go.transform, false);
        tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
        var txt = tr.gameObject.AddComponent<TextMeshProUGUI>();
        var fonte = TelaMochila.Instance != null ? TelaMochila.Instance.fonte : null;
        if (fonte != null) txt.font = fonte;
        txt.fontSize = 42;
        txt.alignment = TextAlignmentOptions.Center;
        txt.color = new Color(0.85f, 0.82f, 0.75f);
        txt.alpha = 0f;
        return (go, img, txt);
    }
}
