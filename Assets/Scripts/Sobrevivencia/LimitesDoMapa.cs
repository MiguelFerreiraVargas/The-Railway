using StarterAssets;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Paredes invisíveis em volta do terreno, para o Cândido não sair do mapa e cair no vazio.
/// Se mesmo assim ele cair (buraco, bug de colisão), volta para o último lugar firme em que pisou.
/// Instala-se sozinho nas cenas que têm terreno e jogador.
/// </summary>
public class LimitesDoMapa : MonoBehaviour
{
    [Tooltip("Altura das paredes acima do ponto mais alto do terreno (m).")]
    public float alturaExtra = 60f;
    [Tooltip("Espessura das paredes (m).")]
    public float espessura = 4f;
    [Tooltip("Quantos metros abaixo do terreno contam como \"caiu no vazio\".")]
    public float limiteQueda = 25f;

    public static LimitesDoMapa Instance { get; private set; }
    public Bounds Area { get; private set; }
    public int Resgates { get; private set; }

    private CharacterController cc;
    private Vector3 ultimoFirme;
    private bool temFirme;
    private float pisoMinimo;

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
        if (FindFirstObjectByType<LimitesDoMapa>() != null) return;
        if (Terrain.activeTerrains.Length == 0) return;
        if (FindFirstObjectByType<FirstPersonController>(FindObjectsInactive.Include) == null) return;
        new GameObject("Limites do Mapa").AddComponent<LimitesDoMapa>();
    }

    private void Awake()
    {
        Instance = this;
        // área de todos os terrenos juntos
        var ts = Terrain.activeTerrains;
        var b = new Bounds(ts[0].transform.position + ts[0].terrainData.size / 2f, ts[0].terrainData.size);
        foreach (var t in ts) b.Encapsulate(new Bounds(t.transform.position + t.terrainData.size / 2f, t.terrainData.size));
        Area = b;
        pisoMinimo = b.min.y;

        float alto = b.size.y + alturaExtra * 2f;
        float meioY = b.min.y + alto / 2f - alturaExtra;
        // norte, sul, leste, oeste: do lado de fora da borda, um pouco mais compridas para fechar os cantos
        Parede("Parede Norte", new Vector3(b.center.x, meioY, b.max.z + espessura / 2f), new Vector3(b.size.x + espessura * 2f, alto, espessura));
        Parede("Parede Sul", new Vector3(b.center.x, meioY, b.min.z - espessura / 2f), new Vector3(b.size.x + espessura * 2f, alto, espessura));
        Parede("Parede Leste", new Vector3(b.max.x + espessura / 2f, meioY, b.center.z), new Vector3(espessura, alto, b.size.z + espessura * 2f));
        Parede("Parede Oeste", new Vector3(b.min.x - espessura / 2f, meioY, b.center.z), new Vector3(espessura, alto, b.size.z + espessura * 2f));
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Parede(string nome, Vector3 centro, Vector3 tamanho)
    {
        var go = new GameObject(nome);
        go.transform.SetParent(transform, false);
        go.transform.position = centro;
        go.layer = 2; // Ignore Raycast: não atrapalha mira, interação nem câmera
        var bc = go.AddComponent<BoxCollider>();
        bc.size = tamanho;
    }

    private void Start()
    {
        var fpc = FindFirstObjectByType<FirstPersonController>();
        cc = fpc != null ? fpc.GetComponent<CharacterController>() : null;
    }

    private void LateUpdate()
    {
        if (cc == null) return;
        var t = cc.transform;
        var p = t.position;

        // lembra o último lugar firme: no chão, dentro do mapa e fora de veículos
        if (cc.enabled && cc.isGrounded && Area.Contains(new Vector3(p.x, Area.center.y, p.z)))
        {
            ultimoFirme = p;
            temFirme = true;
        }

        // caiu para fora do mundo: volta
        bool fora = p.x < Area.min.x - 1f || p.x > Area.max.x + 1f || p.z < Area.min.z - 1f || p.z > Area.max.z + 1f;
        if (p.y < pisoMinimo - limiteQueda || (fora && p.y < pisoMinimo))
            Resgatar();
    }

    /// <summary>Põe o Cândido de volta no último lugar firme (ou no chão do meio do mapa).</summary>
    public void Resgatar()
    {
        Vector3 destino;
        if (temFirme) destino = ultimoFirme + Vector3.up * 0.5f;
        else
        {
            var c = Area.center;
            var ter = Terrain.activeTerrain;
            float y = ter != null ? ter.SampleHeight(c) + ter.transform.position.y : Area.max.y;
            destino = new Vector3(c.x, y + 1f, c.z);
        }
        bool estava = cc.enabled;
        cc.enabled = false;
        cc.transform.position = destino;
        cc.enabled = estava;
        Physics.SyncTransforms();
        Resgates++;
        Narrador.Falar("...onde eu estava? Melhor não ir para aquele lado.");
    }
}
