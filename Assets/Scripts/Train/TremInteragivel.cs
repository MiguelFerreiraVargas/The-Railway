using System.Linq;
using UnityEngine;

/// <summary>
/// Liga o trem ao sistema de interação (E). De fora, só dá para subir pela porta da cabine do lado
/// esquerdo, colada no vagão (PortaDoTrem); da porta para a frente, ao longo da locomotiva, fica o
/// ponto de colocar carvão (CombustivelTrem). Sentado, E desce do trem.
/// As duas zonas são montadas aqui quando o jogo começa, pelo tamanho da locomotiva.
/// </summary>
public class TremInteragivel : Interagivel
{
    [SerializeField] private TrainInteraction trem;
    // tamanhos das zonas, em metros (nomes novos: os antigos ficaram salvos na cena com zonas grandes demais)
    [Tooltip("Largura da porta da cabine, colada no vagão (m).")]
    [SerializeField] private float larguraDaPorta = 0.6f;
    [Tooltip("Comprimento do ponto do carvão, logo à frente da porta (m).")]
    [SerializeField] private float larguraDoCarvao = 0.7f;


    /// <summary>O trem em que o jogador está sentado (null se não estiver em nenhum).</summary>
    public static TremInteragivel ComJogador
    {
        get
        {
            foreach (var t in FindObjectsByType<TremInteragivel>(FindObjectsSortMode.None))
                if (t.trem != null && t.trem.IsInsideTrain) return t;
            return null;
        }
    }

    public PortaDoTrem Porta { get; private set; }

    public override string Texto => "DESCER DO TREM";

    // de fora, o trem em si não é clicável: só a porta e o ponto do carvão. Sentado, descer ganha de tudo
    public override bool Disponivel => base.Disponivel && trem != null && trem.IsInsideTrain;
    public override float Prioridade => 10f;

    private void Awake()
    {
        if (trem == null) trem = GetComponent<TrainInteraction>();
    }

    private void Start() => MontarZonas();

    // em coordenadas do trem: +x é a frente da locomotiva (o vagão fica em -x) e +z é o lado esquerdo
    private void MontarZonas()
    {
        // só a locomotiva ("Steam Train"), sem o vagão
        var raizLoco = transform.Find("Steam Train");
        var loco = (raizLoco != null ? raizLoco : transform).GetComponentsInChildren<Renderer>(true)
            .Where(r => r.GetComponentInParent<CombustivelTrem>() == null)
            .ToList();
        if (loco.Count == 0) return;
        Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
        foreach (var r in loco)
        {
            var b = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                var canto = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                var l = transform.InverseTransformPoint(canto);
                min = Vector3.Min(min, l); max = Vector3.Max(max, l);
            }
        }
        // a locomotiva só vai de x >= 0 (atrás dela é o vagão)
        float traseira = Mathf.Max(min.x, -300f);
        float metro = 1f / Mathf.Max(1e-6f, transform.lossyScale.x);
        // mede a cabine com raios (o modelo não tem peças separadas): a parede do lado esquerdo,
        // o teto da cabine e a altura em que a lateral começa (embaixo são as rodas)
        float porta = larguraDaPorta * metro;
        float xPorta = traseira + porta / 2f;
        float parede = Parede(xPorta, 1.8f * metro, max.z, metro) ?? max.z;
        float teto = Teto(xPorta, parede - 0.3f * metro, max.y, metro) ?? 2.8f * metro;
        float baseLateral = BaseLateral(xPorta, parede, teto, max.z, metro) ?? 1.0f * metro;
        // zonas finas, coladas na parede (um pouco para fora, para o contorno aparecer por cima dela)
        float espessura = 0.12f * metro;
        float lado = parede + 0.03f * metro;

        // a porta: faixa estreita colada no vagão, do começo da lateral até o teto da cabine
        Porta = Zona<PortaDoTrem>("Porta do Trem (esquerda)", new Vector3(xPorta, (baseLateral + teto) / 2f, lado), new Vector3(porta, teto - baseLateral, espessura));
        Porta.trem = trem;

        // o carvão: na parede da cabine logo à frente da porta, na metade de cima
        float carvao = larguraDoCarvao * metro;
        float inicioCarvao = traseira + porta + 0.05f * metro;
        float baixoCarvao = baseLateral + (teto - baseLateral) * 0.4f, altoCarvao = teto - 0.08f * metro;
        var comb = GetComponentInChildren<CombustivelTrem>(true);
        if (comb != null)
        {
            var t = comb.transform;
            t.SetParent(transform, false);
            t.localPosition = new Vector3(inicioCarvao + carvao / 2f, (baixoCarvao + altoCarvao) / 2f, lado);
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one;
            var bc = comb.GetComponent<BoxCollider>() ?? comb.gameObject.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.center = Vector3.zero;
            bc.size = new Vector3(carvao, altoCarvao - baixoCarvao, espessura);
            // o contorno-guia foi criado com o tamanho antigo: acompanha a zona nova
            var guia = t.Find("Guia do Contorno");
            if (guia != null) { guia.localPosition = bc.center; guia.localRotation = Quaternion.identity; guia.localScale = bc.size; }
            else if (comb.GetComponent<DestaqueItem>() == null) comb.gameObject.AddComponent<DestaqueItem>();
        }
    }

    // primeiro ponto da própria locomotiva que um raio acerta (em coordenadas do trem)
    private Vector3? Acerto(Vector3 deLocal, Vector3 direcaoLocal, float alcanceLocal)
    {
        var de = transform.TransformPoint(deLocal);
        var dir = transform.TransformDirection(direcaoLocal).normalized;
        float alcance = alcanceLocal * transform.lossyScale.x;
        var hits = Physics.RaycastAll(de, dir, alcance, ~0, QueryTriggerInteraction.Ignore);
        float melhor = float.MaxValue; Vector3? ponto = null;
        foreach (var h in hits)
            if (h.collider.transform.IsChildOf(transform) && h.distance < melhor) { melhor = h.distance; ponto = transform.InverseTransformPoint(h.point); }
        return ponto;
    }

    // a parede esquerda da cabine (z), vindo de fora
    private float? Parede(float x, float y, float maxZ, float metro) => Acerto(new Vector3(x, y, maxZ + 2f * metro), Vector3.back, 4f * metro)?.z;

    // o teto da cabine (y), vindo de cima, um pouco para dentro da parede
    private float? Teto(float x, float z, float maxY, float metro) => Acerto(new Vector3(x, maxY + metro, z), Vector3.down, maxY + 2f * metro)?.y;

    // a altura em que a lateral começa: sobe de baixo até um raio de fora bater na parede
    private float? BaseLateral(float x, float parede, float teto, float maxZ, float metro)
    {
        for (float y = 0.2f * metro; y < teto; y += 0.1f * metro)
        {
            var p = Acerto(new Vector3(x, y, maxZ + 2f * metro), Vector3.back, 4f * metro);
            if (p != null && Mathf.Abs(p.Value.z - parede) < 0.25f * metro) return y;
        }
        return null;
    }

    private T Zona<T>(string nome, Vector3 centro, Vector3 tamanho) where T : Interagivel
    {
        var velho = transform.Find(nome);
        if (velho != null) Destroy(velho.gameObject);
        var go = new GameObject(nome);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = centro;
        var bc = go.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = tamanho;
        var z = go.AddComponent<T>();
        go.AddComponent<DestaqueItem>();
        return z;
    }

    public override void Interagir()
    {
        if (trem != null && trem.IsInsideTrain) trem.ToggleTrain();
    }
}
