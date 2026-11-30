using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Contorno (QuickOutline) em tudo que dá para usar (itens, jornais, carvão, tênder, porta do trem,
/// fogueira, móveis de vasculhar...): aparece suave quando o jogador chega perto, pulsa devagar e
/// fica mais forte com o mouse em cima. Zonas sem modelo (a porta do trem, o tênder) ganham uma
/// caixa invisível só para desenhar o contorno, para o jogador saber onde pôr o mouse.
/// Não atravessa paredes (só desenha a parte visível). É colocado sozinho ao carregar a cena.
/// </summary>
[DisallowMultipleComponent]
public class DestaqueItem : MonoBehaviour
{
    [Tooltip("A partir desta distância (m) o contorno começa a aparecer.")]
    public float distanciaMax = 9f;
    [Tooltip("Mais perto que isto o contorno fica na força máxima (sem mirar).")]
    public float distanciaCheia = 3f;
    public Color cor = new Color(1f, 0.86f, 0.55f, 1f);
    public Color corMirado = new Color(1f, 0.97f, 0.88f, 1f);
    [Range(0f, 1f)] public float forcaLonge = 0.85f;
    public float larguraLonge = 2.6f;
    public float larguraMirado = 4.5f;

    private Outline outline;
    private Interagivel interagivel;
    private float alfa, fase;
    private Transform jogador;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AoIniciar()
    {
        Instalar();
        SceneManager.sceneLoaded -= AoCarregar;
        SceneManager.sceneLoaded += AoCarregar;
    }

    private static void AoCarregar(Scene s, LoadSceneMode m) => Instalar();

    /// <summary>Coloca o destaque em tudo da cena que dá para usar (menos o trem inteiro, que só desce quem está sentado).</summary>
    public static void Instalar()
    {
        foreach (var i in FindObjectsByType<Interagivel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (!(i is TremInteragivel) && i.GetComponent<DestaqueItem>() == null)
                i.gameObject.AddComponent<DestaqueItem>();
    }

    private static Material invisivel;

    // caixa do tamanho do colisor, invisível: só o contorno dela aparece
    private bool CriarGuia()
    {
        var bc = GetComponent<BoxCollider>();
        if (bc == null) return false;
        if (invisivel == null)
        {
            invisivel = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Guia Invisivel" };
            invisivel.SetFloat("_Surface", 1f);
            invisivel.SetFloat("_Blend", 0f);
            invisivel.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            invisivel.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            invisivel.SetInt("_ZWrite", 0);
            invisivel.SetOverrideTag("RenderType", "Transparent");
            invisivel.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            invisivel.renderQueue = 3000;
            invisivel.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0f));
        }
        var guia = GameObject.CreatePrimitive(PrimitiveType.Cube);
        guia.name = "Guia do Contorno";
        Destroy(guia.GetComponent<Collider>());
        guia.transform.SetParent(transform, false);
        guia.transform.localPosition = bc.center;
        guia.transform.localRotation = Quaternion.identity;
        guia.transform.localScale = bc.size;
        var r = guia.GetComponent<Renderer>();
        r.sharedMaterial = invisivel;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return true;
    }

    private float proximaChecagem;

    private void Awake()
    {
        interagivel = GetComponent<Interagivel>();
        fase = Random.value * 10f;
        if (GetComponentInChildren<Renderer>() == null && !CriarGuia()) { enabled = false; return; }
        // o contorno só existe perto do Cândido: longe, o objeto não tem componente de contorno nenhum
        // (o QuickOutline desenha o objeto mais duas vezes e troca os materiais ao ligar e desligar)
        outline = GetComponent<Outline>();
        if (outline != null) { Destroy(outline); outline = null; }
        proximaChecagem = Random.value * 0.3f;
    }

    private bool CriarContorno()
    {
        try
        {
            outline = gameObject.AddComponent<Outline>();
            outline.OutlineMode = Outline.Mode.OutlineVisible;
            outline.OutlineWidth = 0f;
            outline.OutlineColor = new Color(cor.r, cor.g, cor.b, 0f);
            return true;
        }
        catch (System.Exception e)
        {
            // malha sem Read/Write: fica sem contorno, mas o jogo segue
            Debug.LogWarning($"[DestaqueItem] sem contorno em {name}: {e.Message}");
            return false;
        }
    }

    private void Update()
    {
        // distância até o jogador (na isométrica a câmera fica longe); sem jogador, até a câmera
        if (jogador == null) { var p = GameObject.FindWithTag("Player"); if (p != null) jogador = p.transform; }
        Transform de = jogador != null ? jogador : (Camera.main != null ? Camera.main.transform : null);
        if (de == null) return;

        bool mirado = interagivel != null && (PlayerInteractor.Atual == interagivel || PlayerInteractor.Longe == interagivel);
        // longe e sem o mouse em cima: só confere a distância de vez em quando
        if (outline == null && !mirado)
        {
            if (Time.time < proximaChecagem) return;
            proximaChecagem = Time.time + 0.3f;
        }
        Vector3 olho = jogador != null ? jogador.position + Vector3.up * 1.4f : de.position;
        float d = Vector3.Distance(olho, transform.position);
        if (outline == null)
        {
            if (!mirado && d > distanciaMax) return;
            if (!CriarContorno()) { enabled = false; return; }
            alfa = 0f;
        }

        float perto = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(distanciaCheia, distanciaMax, d));
        float pulso = 0.82f + 0.18f * Mathf.Sin((Time.time + fase) * 2.4f);
        float alvo = mirado ? 1f : perto * forcaLonge * pulso;
        if (interagivel != null && !interagivel.Disponivel) alvo = 0f;
        alfa = Mathf.MoveTowards(alfa, alvo, Time.deltaTime * 4f);

        // bem longe e apagado: tira o componente (com folga, para não ficar criando e tirando na fronteira)
        if (!mirado && alfa <= 0.002f && d > distanciaMax + 4f)
        {
            Destroy(outline);
            outline = null;
            return;
        }
        Aplicar(alfa, mirado ? larguraMirado : larguraLonge, mirado ? corMirado : cor);
    }

    private void Aplicar(float a, float largura, Color c)
    {
        c.a = a;
        if (outline.OutlineColor != c) outline.OutlineColor = c;
        float w = a > 0.002f ? largura : 0f;
        if (!Mathf.Approximately(outline.OutlineWidth, w)) outline.OutlineWidth = w;
    }
}
