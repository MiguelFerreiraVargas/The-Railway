using UnityEngine;

/// <summary>
/// Pia das casas: lavar o rosto e as mãos recupera a higiene (e um pouco de sanidade).
/// A água é pouca: depois de usar, a pia demora para encher de novo.
/// </summary>
public class Lavatorio : Interagivel
{
    [Tooltip("Higiene recuperada por uso.")]
    public float higiene = 45f;
    [Tooltip("Sanidade recuperada por uso (sentir-se limpo ajuda).")]
    public float sanidade = 3f;
    [Tooltip("Segundos até a pia ter água de novo.")]
    public float recarga = 180f;

    private float prontaEm;

    public override string Texto => Time.time < prontaEm ? "PIA (SEM ÁGUA AGORA)" : "LAVAR O ROSTO E AS MÃOS";

    public override void Interagir()
    {
        var st = PlayerStats.Instance;
        if (st == null) return;
        if (Time.time < prontaEm)
        {
            Narrador.Falar("Só pinga. Daqui a pouco junta mais água.");
            return;
        }
        if (st.higiene.Fracao > 0.95f)
        {
            Narrador.Falar("Já estou limpo. Melhor guardar a água.");
            return;
        }
        st.Lavar(higiene);
        st.Acalmar(sanidade);
        prontaEm = Time.time + recarga;
        Narrador.Falar(Random.value < 0.5f ? "Água gelada. Pelo menos tirei a fuligem do rosto." : "Ainda sai um pouco de água. Me sinto gente de novo.");
    }
}
