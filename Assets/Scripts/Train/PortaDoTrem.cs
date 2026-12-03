using UnityEngine;

/// <summary>
/// A porta da cabine, do lado esquerdo, colada no vagão: o único lugar onde aparece "SUBIR NO TREM".
/// Criada por TremInteragivel quando o jogo começa.
/// </summary>
public class PortaDoTrem : Interagivel
{
    public TrainInteraction trem;

    public override string Texto => "SUBIR NO TREM";
    public override bool Disponivel => base.Disponivel && trem != null && !trem.IsInsideTrain && !trem.Descendo && !trem.Subindo;

    public override void Interagir()
    {
        if (trem != null && !trem.IsInsideTrain) trem.ToggleTrain();
    }
}
