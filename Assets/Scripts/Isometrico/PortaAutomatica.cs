using UnityEngine;

/// <summary>
/// Porta das casas. Como no Project Zomboid, ela fica do jeito que o Cândido deixou: E abre (girando
/// para longe dele) e E fecha. Gira em volta de uma dobradiça na borda da folha, sem precisar mudar a
/// hierarquia (funciona dentro de prefabs de modelo). O pai deve estar "em pé" (Y para cima).
/// O colisor sólido só fica ligado com a porta fechada; aberta, um gatilho do tamanho da folha deixa
/// o mouse achar a porta para fechar. Trancada, não abre (ver PortaTrancada).
/// (O nome ficou do tempo em que ela abria sozinha; "abreSozinha" ainda liga o jeito antigo.)
/// </summary>
public class PortaAutomatica : Interagivel
{
    [Tooltip("Ponto da dobradiça, no espaço local do pai da porta.")]
    public Vector3 dobradicaLocal;
    public float angulo = 95f;
    [Tooltip("Só com \"abreSozinha\": distância em que abre.")]
    public float distanciaAbrir = 1.8f;
    public float velocidade = 240f;
    public float esperaFechar = 1.2f;
    public AudioClip somAbrir;
    [Tooltip("Trancada não abre.")]
    public bool trancada;
    [Tooltip("Jeito antigo: abre sozinha quando o Cândido chega perto e fecha quando ele se afasta.")]
    public bool abreSozinha;

    private Vector3 posFechada, centroLocal, normalLocal;
    private Quaternion rotFechada;
    private float atual, alvo, sinal = 1f, ultimoPerto = -99f;
    private Transform jogador;
    private Collider[] colisores;
    private BoxCollider pegador;

    public bool Aberta => Mathf.Abs(atual) > angulo * 0.6f;
    public bool Fechada => Mathf.Approximately(atual, 0f) && alvo == 0f;

    public override string Texto => alvo != 0f ? "FECHAR A PORTA" : "ABRIR A PORTA";
    public override bool Disponivel => base.Disponivel && !trancada && !abreSozinha;
    public override float Prioridade => 0.5f;

    private void Awake()
    {
        posFechada = transform.localPosition;
        rotFechada = transform.localRotation;
        var r = GetComponent<Renderer>();
        var pai = transform.parent;
        Vector3 centroMundo = r != null ? r.bounds.center : transform.position;
        centroLocal = pai != null ? pai.InverseTransformPoint(centroMundo) : centroMundo;
        Vector3 aoLongo = centroLocal - dobradicaLocal; aoLongo.y = 0f;
        normalLocal = Vector3.Cross(Vector3.up, aoLongo.normalized); // perpendicular à folha fechada
        colisores = GetComponents<Collider>();

        // gatilho para o mouse e o E acharem a porta também aberta (o colisor sólido desliga)
        var mf = GetComponent<MeshFilter>();
        Bounds b;
        if (mf != null && mf.sharedMesh != null) b = mf.sharedMesh.bounds;
        else if (r != null)
        {
            // sem malha própria: a caixa do renderer, trazida para o espaço local da porta
            b = new Bounds(transform.InverseTransformPoint(r.bounds.center), Vector3.zero);
            var e = r.bounds.extents;
            for (int i = 0; i < 8; i++)
                b.Encapsulate(transform.InverseTransformPoint(r.bounds.center + Vector3.Scale(e, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
        }
        else b = new Bounds(Vector3.zero, Vector3.zero);
        if (b.size.sqrMagnitude > 0.0001f)
        {
            pegador = gameObject.AddComponent<BoxCollider>();
            pegador.isTrigger = true;
            pegador.center = b.center;
            Vector3 esc = transform.lossyScale;
            Vector3 minimo = new Vector3(0.12f / Mathf.Max(0.0001f, Mathf.Abs(esc.x)), 0.12f / Mathf.Max(0.0001f, Mathf.Abs(esc.y)), 0.12f / Mathf.Max(0.0001f, Mathf.Abs(esc.z)));
            pegador.size = Vector3.Max(b.size, minimo);
        }
    }

    private void Update()
    {
        if (jogador == null)
        {
            var p = GameObject.FindWithTag("Player");
            if (p != null) jogador = p.transform;
        }

        if (abreSozinha && jogador != null) AbrirSozinha();

        float meta = alvo * sinal;
        if (!Mathf.Approximately(atual, meta))
        {
            atual = Mathf.MoveTowards(atual, meta, velocidade * Time.deltaTime);
            Girar(atual);
        }

        // só bloqueia fechada
        bool solida = Fechada;
        foreach (var c in colisores) if (c != null && c.enabled != solida) c.enabled = solida;
    }

    private void AbrirSozinha()
    {
        bool perto = DistanciaDoJogador() < distanciaAbrir;
        if (perto) ultimoPerto = Time.time;
        if (perto && alvo == 0f && !trancada) Abrir();
        else if (!perto && alvo != 0f && Time.time - ultimoPerto > esperaFechar)
        {
            alvo = 0f;
            if (somAbrir == null) SonsDoMundo.Tocar(SonsDoMundo.PortaFechar, transform.position, 0.5f);
        }
    }

    // o Cândido no espaço local do pai, a partir do centro da folha fechada
    private Vector3 DoJogador()
    {
        if (jogador == null) return Vector3.one * 99f;
        var pai = transform.parent;
        Vector3 jogadorLocal = pai != null ? pai.InverseTransformPoint(jogador.position) : jogador.position;
        Vector3 d = jogadorLocal - centroLocal; d.y = 0f;
        return d;
    }

    // em metros de verdade (o pai pode estar em escala de modelo, 100x ou 0,01x)
    private float DistanciaDoJogador()
    {
        if (jogador == null) return 99f;
        var pai = transform.parent;
        Vector3 c = pai != null ? pai.TransformPoint(centroLocal) : centroLocal;
        Vector3 d = jogador.position - c; d.y = 0f;
        return d.magnitude;
    }

    private void Abrir()
    {
        // gira para o lado oposto ao do jogador (a folha "foge" dele)
        sinal = Vector3.Dot(DoJogador(), normalLocal) > 0f ? -1f : 1f;
        alvo = angulo;
        if (somAbrir != null) AudioSource.PlayClipAtPoint(somAbrir, transform.position, 0.6f);
        else SonsDoMundo.Tocar(SonsDoMundo.PortaAbrir, transform.position, 0.55f);
    }

    public override void Interagir()
    {
        if (trancada) return;
        var pai = transform.parent;
        CorpoAnimado.DoJogador?.Gesto(CorpoAnimado.Gestos.Abrir, (pai != null ? pai.TransformPoint(centroLocal) : centroLocal) + Vector3.up * 0.9f);
        if (alvo == 0f) { Abrir(); return; }
        // fechando: não fecha em cima do Cândido parado no vão
        if (DistanciaDoJogador() < 0.55f) { Narrador.Falar("Estou no caminho."); return; }
        alvo = 0f;
        if (somAbrir != null) AudioSource.PlayClipAtPoint(somAbrir, transform.position, 0.45f);
        else SonsDoMundo.Tocar(SonsDoMundo.PortaFechar, transform.position, 0.6f);
    }

    private void Girar(float graus)
    {
        var giro = Quaternion.AngleAxis(graus, Vector3.up);
        transform.localPosition = dobradicaLocal + giro * (posFechada - dobradicaLocal);
        transform.localRotation = giro * rotFechada;
    }

    /// <summary>Tranco: a porta balança um pouco no lugar (forçando a fechadura).</summary>
    public void Sacudir(float graus) => Girar(graus);

    /// <summary>Destranca e abre na hora, para longe de quem forçou.</summary>
    public void Destrancar()
    {
        trancada = false;
        Girar(0f);
        atual = 0f;
        Abrir();
    }
}
