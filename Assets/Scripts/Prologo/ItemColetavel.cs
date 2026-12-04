using System.Collections;
using UnityEngine;

/// <summary>
/// Pega um item do chão e guarda no inventário. Some depois de pego
/// (e continua sumido ao carregar um save, pela marca em GameFlags).
/// </summary>
public class ItemColetavel : Interagivel
{
    [SerializeField] private string itemId = "carvao";
    [SerializeField] private int quantidade = 1;
    [Tooltip("Marca única deste item no mundo (ex.: \"prologo.item.carvao1\").")]
    [SerializeField] private string flag = "";
    [Tooltip("Comer/beber na hora em vez de guardar.")]
    [SerializeField] private bool consumirNaHora;
    [SerializeField] [TextArea] private string fala = "";
    [SerializeField] private AudioClip som;

    /// <summary>Configura em tempo de jogo (item largado pelo Cândido: sem marca de save).</summary>
    public void Configurar(string id, int qtd, string textoAcao)
    {
        itemId = id; quantidade = qtd; acao = textoAcao; flag = ""; fala = "";
    }

    /// <summary>Configura em tempo de jogo um item do mundo (com marca de save e fala ao pegar).</summary>
    public void Configurar(string id, int qtd, string textoAcao, string marca, string falaAoPegar)
    {
        itemId = id; quantidade = qtd; acao = textoAcao; flag = marca ?? ""; fala = falaAoPegar ?? "";
    }

    public string ItemId => itemId;
    public int Quantidade => quantidade;

    private IEnumerator Start()
    {
        yield return null; // espera o save ser aplicado
        if (!string.IsNullOrEmpty(flag) && GameFlags.Has(flag)) gameObject.SetActive(false);
    }

    public override void Interagir()
    {
        if (consumirNaHora && PlayerStats.Instance != null)
        {
            PlayerStats.Instance.Aplicar(PlayerStats.Instance.GetConsumivel(itemId));
        }
        else
        {
            var inv = PlayerInventory.Instance;
            // carvão vai na mão: uma pedra por mão livre
            if (itemId == "carvao" && inv != null && inv.GetQuantity("carvao") >= CarvaoNaMao.Capacidade)
            {
                Narrador.Falar("Mãos ocupadas.");
                return;
            }
            if (inv == null || !inv.AddItem(itemId, quantidade))
            {
                Narrador.Falar("Não cabe mais nada nos bolsos.");
                return;
            }
        }

        if (som != null) AudioSource.PlayClipAtPoint(som, transform.position);
        else SonsDoMundo.Tocar(SonsDoMundo.Pegar, transform.position, 0.7f);
        CorpoAnimado.DoJogador?.Gesto(CorpoAnimado.Gestos.Pegar, transform.position);
        if (!string.IsNullOrEmpty(flag)) GameFlags.Set(flag);
        if (!string.IsNullOrEmpty(fala)) Narrador.Falar(fala);
        gameObject.SetActive(false);
    }
}
