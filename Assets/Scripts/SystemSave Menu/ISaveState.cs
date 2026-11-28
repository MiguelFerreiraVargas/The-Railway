using UnityEngine;

/// <summary>
/// Estado próprio de um sistema que não cabe em flag nem no inventário (carvão no tender,
/// posição do trem, lanterna guardada...). A chave tem que ser única e fixa: é ela que liga
/// o dado salvo ao componente certo quando o jogo carrega.
/// </summary>
public interface ISaveState
{
    string ChaveSave { get; }
    string CapturarEstado();
    void RestaurarEstado(string json);
}

[System.Serializable]
public class EstadoSalvo
{
    public string chave;
    public string json;
}

/// <summary>Item que estava largado no chão quando o jogo foi salvo.</summary>
[System.Serializable]
public class LargadoSalvo
{
    public string id;
    public int qtd = 1;
    public Vector3 pos;
    public Quaternion rot;
}
