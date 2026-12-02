using UnityEngine;

/// <summary>
/// Onde achar os modelos do kit de sobrevivência (água, latas, munição, pilha, fósforos...) que viram
/// suprimentos nas casas e itens largados no chão. Procura primeiro no kit "Survival" da cena e, se a peça
/// não estiver lá, no objeto escondido "Modelos do Kit" (cópias guardadas pelo montador da cena).
/// </summary>
public static class ModelosDoKit
{
    public const string NomeGuardados = "Modelos do Kit";

    public static Transform Achar(string nome)
    {
        if (string.IsNullOrEmpty(nome)) return null;
        var kit = GameObject.Find("Survival");
        var t = kit != null ? kit.transform.Find(nome) : null;
        if (t != null) return t;
        var guardados = GameObject.Find(NomeGuardados);
        return guardados != null ? guardados.transform.Find(nome) : null;
    }
}
