using TMPro;
using UnityEngine;

/// <summary>
/// Fogueira do acampamento: acende com fósforos e assa a carne num espeto.
/// A carne vai de crua a mal passada, passada e queimada conforme o tempo no fogo.
/// Crua faz mal ao comer; mal passada e passada são boas; queimada não se come.
/// </summary>
public class Fogueira : Interagivel, ISaveState
{
    public const string FlagAcesa = "fogueira.acesa";

    /// <summary>Segundos no fogo até mal passada, passada e queimada.</summary>
    public const float MalPassada = 18f, Passada = 34f, Queimada = 52f;

    public enum Ponto { Cru, MalPassada, Passada, Queimada }

    // ligados pelo SistemasBuilder
    public Renderer carne;
    public GameObject espeto;
    public Light luz;
    public TMP_Text rotulo;

    private bool temCarne;
    private float segundos;

    public bool Acesa => GameFlags.Has(FlagAcesa);
    public bool TemCarne => temCarne;

    public static Ponto PontoDe(float s) =>
        s < MalPassada ? Ponto.Cru : s < Passada ? Ponto.MalPassada : s < Queimada ? Ponto.Passada : Ponto.Queimada;

    public static string NomeDe(Ponto p) =>
        p == Ponto.Cru ? "crua" : p == Ponto.MalPassada ? "mal passada" : p == Ponto.Passada ? "passada" : "queimada";

    public static string IdDe(Ponto p) =>
        p == Ponto.Cru ? "carne_crua" : p == Ponto.MalPassada ? "carne_mal" : p == Ponto.Passada ? "carne_passada" : "carne_queimada";

    private static int Inv(string id) => PlayerInventory.Instance != null ? PlayerInventory.Instance.GetQuantity(id) : 0;

    public override string Texto
    {
        get
        {
            if (!Acesa) return Inv("fosforos") > 0 ? "ACENDER A FOGUEIRA" : "FOGUEIRA APAGADA (falta fósforo)";
            if (temCarne) return "TIRAR A CARNE (" + NomeDe(PontoDe(segundos)) + ")";
            if (Inv("carne_crua") > 0) return "PÔR A CARNE NO ESPETO";
            return "FOGUEIRA ACESA";
        }
    }

    public override void Interagir()
    {
        if (!Acesa)
        {
            if (Inv("fosforos") <= 0) { Narrador.Falar("Sem fogo. Preciso de fósforos."); return; }
            PlayerInventory.Instance.RemoveItem("fosforos", 1);
            GameFlags.Set(FlagAcesa);
            Narrador.Falar("Pegou! Agora dá pra assar alguma coisa.");
            return;
        }

        if (temCarne)
        {
            var p = PontoDe(segundos);
            if (!PlayerInventory.Instance.AddItem(IdDe(p), 1)) { Narrador.Falar("Não cabe mais nada nos bolsos."); return; }
            temCarne = false;
            segundos = 0f;
            Narrador.Falar(p == Ponto.Cru ? "Tirei crua. Melhor esperar um pouco." :
                           p == Ponto.Queimada ? "Ficou queimada... parece carvão." :
                           "Carne " + NomeDe(p) + ".");
            AtualizarVisual();
            return;
        }

        if (Inv("carne_crua") <= 0) { Narrador.Falar("Fogo aceso. Falta carne."); return; }
        PlayerInventory.Instance.RemoveItem("carne_crua", 1);
        temCarne = true;
        segundos = 0f;
        Narrador.Falar("Pôs a carne no espeto. Agora é esperar o ponto.");
        AtualizarVisual();
    }

    private void Awake()
    {
        // o rótulo da carne sai de dentro da fogueira: o contorno da fogueira não pode pegar o texto
        if (rotulo != null) rotulo.transform.SetParent(transform.parent, true);
    }

    private void Start()
    {
        AtualizarVisual();
    }

    private void Update()
    {
        if (luz != null)
        {
            luz.enabled = Acesa;
            if (Acesa) luz.intensity = 2.2f + (Mathf.PerlinNoise(Time.time * 6f, 0.5f) - 0.5f) * 0.9f;
        }

        if (temCarne)
        {
            segundos += Time.deltaTime;
            if (carne != null) carne.transform.Rotate(0f, 0f, 40f * Time.deltaTime);
            AtualizarVisual();
        }

        if (rotulo != null)
        {
            rotulo.gameObject.SetActive(temCarne);
            if (temCarne) rotulo.text = RotuloDe();
        }
    }

    private void LateUpdate()
    {
        // o rótulo sempre de frente para a câmera
        if (rotulo != null && rotulo.gameObject.activeSelf && Camera.main != null)
            rotulo.transform.rotation = Camera.main.transform.rotation;
    }

    /// <summary>Texto acima do espeto: o ponto atual e quanto falta para o próximo.</summary>
    private string RotuloDe()
    {
        var p = PontoDe(segundos);
        if (p == Ponto.Queimada) return "CARNE QUEIMADA";
        float prox = p == Ponto.Cru ? MalPassada : p == Ponto.MalPassada ? Passada : Queimada;
        string proximo = p == Ponto.Cru ? "mal passada" : p == Ponto.MalPassada ? "passada" : "queimada";
        int falta = Mathf.Max(0, Mathf.CeilToInt(prox - segundos));
        return $"CARNE {NomeDe(p).ToUpperInvariant()}\n{proximo} em {falta / 60}:{falta % 60:00}";
    }

    private void AtualizarVisual()
    {
        if (carne == null) return;
        carne.gameObject.SetActive(temCarne);
        if (!temCarne) return;
        Color cor;
        switch (PontoDe(segundos))
        {
            case Ponto.Cru: cor = new Color(0.72f, 0.18f, 0.16f); break;
            case Ponto.MalPassada: cor = new Color(0.78f, 0.45f, 0.36f); break;
            case Ponto.Passada: cor = new Color(0.45f, 0.26f, 0.12f); break;
            default: cor = new Color(0.06f, 0.05f, 0.045f); break;
        }
        carne.material.SetColor("_BaseColor", cor);
    }

    // ---------------------------------------------------------- save
    public string ChaveSave => "fogueira.espeto";

    public string CapturarEstado() => JsonUtility.ToJson(new EspetoSalvo { temCarne = temCarne, segundos = segundos });

    public void RestaurarEstado(string json)
    {
        var d = JsonUtility.FromJson<EspetoSalvo>(json);
        temCarne = d.temCarne;
        segundos = d.segundos;
        AtualizarVisual();
    }

    [System.Serializable]
    private class EspetoSalvo
    {
        public bool temCarne;
        public float segundos;
    }
}
