using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Contorno fino (QuickOutline) em tudo que dá para usar (itens, jornais, carvão, tênder, porta do trem,
/// fogueira, móveis de vasculhar...), mas só no que está debaixo do mouse: a mesma coisa que o E usaria
/// (PlayerInteractor.SobMouse). Andar perto das coisas não acende nada. Zonas sem modelo (a porta do
/// trem, o tênder) ganham uma caixa invisível só para desenhar o contorno.
/// Não atravessa paredes (só desenha a parte visível). É colocado sozinho ao carregar a cena.
/// </summary>
[DisallowMultipleComponent]
public class DestaqueItem : MonoBehaviour
{
    public Color cor = new Color(1f, 0.9f, 0.68f, 0.85f);
    [Tooltip("Cor quando o mouse está em cima mas o Cândido está longe demais para usar.")]
    public Color corLonge = new Color(0.75f, 0.72f, 0.66f, 0.5f);
    [Tooltip("Largura do contorno (QuickOutline). Fina e discreta.")]
    [Range(0.3f, 3f)] public float largura = 0.9f;

    private Outline outline;
    private float alfa;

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
        // contornos esquecidos nos modelos (ex.: as latas do mercadinho vinham com um contorno branco sempre
        // aceso): o único contorno do jogo é o deste componente, e só com o mouse em cima
        foreach (var o in FindObjectsByType<Outline>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Destroy(o);
        foreach (var i in FindObjectsByType<Interagivel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (i is TremInteragivel || i.GetComponent<DestaqueItem>() != null) continue;
            // portas: o contorno de uma folha fina (ou de vidro) vira um retângulo solto no ar; basta o "[E] ABRIR"
            if (i is PortaAutomatica || i is PortaTrancada || i is PortaInteragivel) continue;
            i.gameObject.AddComponent<DestaqueItem>();
        }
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

    private void Awake()
    {
        // porta não ganha contorno (mesmo se o componente ficou salvo nela)
        if (GetComponent<PortaAutomatica>() != null || GetComponent<PortaTrancada>() != null || GetComponent<PortaInteragivel>() != null) { enabled = false; return; }
        if (GetComponentInChildren<Renderer>() == null && !CriarGuia()) { enabled = false; return; }
        // sem o mouse em cima, o objeto não tem componente de contorno nenhum
        // (o QuickOutline desenha o objeto mais duas vezes e troca os materiais ao ligar e desligar)
        outline = GetComponent<Outline>();
        if (outline != null) { Destroy(outline); outline = null; }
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

    /// <summary>Se este objeto é o que está debaixo do mouse agora (a mesma escolha do E).</summary>
    public bool Mirado
    {
        get
        {
            var sob = PlayerInteractor.SobMouse;
            return sob != null && sob.gameObject == gameObject;
        }
    }

    private void Update()
    {
        bool mirado = Mirado;
        bool perto = mirado && PlayerInteractor.Longe == null;
        if (outline == null)
        {
            if (!mirado) return;
            if (!CriarContorno()) { enabled = false; return; }
            alfa = 0f;
        }
        // aparece rápido e some na hora (tirar o mouse, pegar, abrir um menu, mirar outra coisa)
        if (!mirado)
        {
            Destroy(outline);
            outline = null;
            return;
        }
        alfa = Mathf.MoveTowards(alfa, 1f, Time.unscaledDeltaTime * 12f);
        var c = perto ? cor : corLonge;
        c.a *= alfa;
        if (outline.OutlineColor != c) outline.OutlineColor = c;
        if (!Mathf.Approximately(outline.OutlineWidth, largura)) outline.OutlineWidth = largura;
    }

    private void OnDisable()
    {
        if (outline != null) { Destroy(outline); outline = null; }
    }
}
