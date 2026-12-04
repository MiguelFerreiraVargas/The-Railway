using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Trava de cena (cutscene): enquanto ativa, o jogador só assiste. Nada de atirar, golpear, girar para o mouse,
/// usar o E, abrir mochila, mapa ou roda de armas, nem andar. Quem começa uma cena chama Entrar() e, no fim,
/// Sair(). Zera sozinha quando outra cena do jogo carrega.
/// </summary>
public static class Cutscene
{
    private static int ativas;

    /// <summary>Alguma cena está tocando: o jogador não controla nada.</summary>
    public static bool Ativa => ativas > 0;

    public static void Entrar() { ativas++; }
    public static void Sair() { ativas = Mathf.Max(0, ativas - 1); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Iniciar()
    {
        ativas = 0;
        SceneManager.sceneLoaded -= AoCarregar;
        SceneManager.sceneLoaded += AoCarregar;
    }

    private static void AoCarregar(Scene s, LoadSceneMode m) => ativas = 0;
}
