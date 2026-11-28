using UnityEngine;

/// <summary>Marca de item que o Cândido largou no chão (vai para o save e volta no mesmo lugar).</summary>
public class LargadoNoChao : MonoBehaviour
{
    public string itemId;
    public int quantidade = 1;

    public void Configurar(string id, int qtd)
    {
        itemId = id;
        quantidade = qtd;
    }
}
