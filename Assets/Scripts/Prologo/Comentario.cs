using System.Collections;
using UnityEngine;

/// <summary>Só fala algo ao olhar/usar (pistas, comentários do Cândido).</summary>
public class Comentario : Interagivel
{
    [SerializeField] [TextArea] private string fala = "";
    [SerializeField] private string flag = "";

    /// <summary>Configura em tempo de jogo (texto do aviso e a fala).</summary>
    public void Configurar(string textoAcao, string falaComentario, string marca = "")
    {
        acao = textoAcao; fala = falaComentario ?? ""; flag = marca ?? "";
    }

    public override void Interagir()
    {
        Narrador.Falar(fala);
        if (!string.IsNullOrEmpty(flag)) GameFlags.Set(flag);
    }
}
