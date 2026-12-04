using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Na câmera isométrica (dentro das estruturas), esconde o telhado e as paredes da casa que tampam o
/// Cândido (o objeto vira "só sombra" e volta ao normal depois). Tudo o mais que fica entre a câmera e
/// ele (árvores, casas vistas de fora, galpões, vagões, barracas, modelos em várias partes) fica
/// semitransparente só nas partes que tampam: dá para ver a silhueta e saber onde está a parede, e
/// nada some (colisores, portas e interações continuam iguais). Entra e sai com um esmaecer curto, e
/// uma folga de tempo e de tamanho evita piscar nas quinas.
/// </summary>
public class OcultarObstaculos : MonoBehaviour
{
    public Transform alvo;
    [Tooltip("Altura do ponto do jogador que precisa ficar visível.")]
    public float alturaAlvo = 1.0f;
    public LayerMask camadas = ~0;

    private readonly Dictionary<Renderer, ShadowCastingMode> escondidos = new Dictionary<Renderer, ShadowCastingMode>();
    private readonly HashSet<Renderer> agora = new HashSet<Renderer>();
    // transparência: estado de cada renderizador que está (ou estava há pouco) tampando o Cândido
    private class Transparencia { public Material[] originais, copias; public float alfa = 1f, ultimoTampou; }
    private readonly HashSet<Renderer> transparentesAgora = new HashSet<Renderer>();
    private readonly Dictionary<Renderer, Transparencia> originais = new Dictionary<Renderer, Transparencia>();
    private static readonly Dictionary<Material, Material> copiasTransparentes = new Dictionary<Material, Material>();
    private MaterialPropertyBlock bloco;
    [Tooltip("Quanto as árvores que tampam o Cândido ficam visíveis (0 = some, 1 = normal).")]
    [Range(0f, 1f)] public float opacidade = 0.22f;
    [Tooltip("Quanto as construções (casas, galpões, vagões, barracas) que tampam o Cândido ficam visíveis.")]
    [Range(0f, 1f)] public float opacidadeEstruturas = 0.22f;
    [Tooltip("Telhado e o que fica acima das paredes, quando tampa: mais transparente (são várias camadas).")]
    [Range(0f, 1f)] public float opacidadeTelhado = 0.1f;
    [Tooltip("Tempo (s) do esmaecer, para entrar e para voltar.")]
    public float duracaoFade = 0.2f;
    [Tooltip("Depois de parar de tampar, continua transparente por este tempo (s): evita piscar nas quinas.")]
    public float segurar = 0.35f;
    // construções inteiras (a "unidade" de cada colisor) e o que é de árvore
    private readonly Dictionary<Transform, Transform> unidadeDe = new Dictionary<Transform, Transform>();
    private readonly HashSet<Renderer> deEstrutura = new HashSet<Renderer>();
    private readonly HashSet<Renderer> deTelhado = new HashSet<Renderer>();
    private Estrutura casaAtualCache;
    private readonly Collider[] candidatos = new Collider[256];
    [Tooltip("Dentro de casa, some o que estiver acima desta altura do piso (telhado, teto).")]
    public float alturaParede = 2.3f;
    private TrainInteraction[] trens;
    private Estrutura cacheCasa;
    private Renderer[] rendCasa = new Renderer[0];
    [Tooltip("Folga (m) em volta do que não é da casa (copa de árvore) para sumir quando tampa o Cândido.")]
    public float folgaFora = 1.6f;
    private Transform tremComJogador;
    [Tooltip("Distância lateral (m) da linha de visão em que os objetos são verificados.")]
    public float raioBusca = 8f;
    [Tooltip("Árvores do mato (spawner) até esta distância do Cândido entram na conta, mesmo sem colisor.")]
    public float raioArvores = 30f;

    // árvores do spawner perto do Cândido (refeito algumas vezes por segundo: são milhares no mapa)
    private ProceduralVegetationSpawner[] matos;
    private readonly List<Transform> arvoresPerto = new List<Transform>();
    private float proximaBusca;
    private readonly HashSet<Transform> vistos = new HashSet<Transform>();
    private readonly Dictionary<Transform, Renderer[]> rendPorRaiz = new Dictionary<Transform, Renderer[]>();

    private void LateUpdate()
    {
        bool ativo = alvo != null && ModoCamera.Instance != null && ModoCamera.Instance.Isometrico;
        agora.Clear();

        tremComJogador = null;
        if (trens == null) trens = FindObjectsByType<TrainInteraction>(FindObjectsSortMode.None);
        foreach (var t in trens) if (t != null && t.IsInsideTrain) { tremComJogador = t.transform; break; }

        // casa em que o Cândido está: some o que fica acima da altura das paredes (telhado, teto)
        Estrutura casaAtual = ativo ? Estrutura.ComJogador : null;
        casaAtualCache = casaAtual;
        if (casaAtual != null)
        {
            // o andar em que o Cândido está (casa de dois andares: no térreo some o de cima)
            var piso = casaAtual.PisoAtual != null ? casaAtual.PisoAtual : casaAtual.pisos != null && casaAtual.pisos.Length > 0 ? casaAtual.pisos[0] : null;
            float pisoTopo = piso != null ? piso.bounds.max.y : alvo.position.y;
            if (casaAtual.PisoAtual != null && casaAtual.PisoAtual.bounds.size.y < 0.6f) pisoTopo = Mathf.Max(pisoTopo, casaAtual.PisoAtual.bounds.max.y);
            if (cacheCasa != casaAtual) { cacheCasa = casaAtual; rendCasa = casaAtual.GetComponentsInChildren<Renderer>(); }
            bool paredeInteiraSumiu = false;
            foreach (var r in rendCasa)
                if (r != null && (r.bounds.center.y > pisoTopo + alturaParede
                    // bloco fatiado inteiro acima da cabeça (forro, sótão, parte alta da parede) some junto com o telhado
                    || (r.bounds.min.y > pisoTopo + 1.9f && r.GetComponent<FatiaDeParede>() != null)))
                {
                    agora.Add(r);
                    if (r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("Stena")) paredeInteiraSumiu = true;
                }
            // casa de modelo com as paredes numa malha só (Dom): sem a parede, as molduras de janela
            // ficavam boiando no ar e tampando o Cândido; somem junto (as portas ficam)
            if (paredeInteiraSumiu)
                foreach (var r in rendCasa)
                    if (r != null && r.sharedMaterial != null && (r.sharedMaterial.name.StartsWith("Okno") || r.sharedMaterial.name.StartsWith("Korob1"))) agora.Add(r);

            // paredes em pedaços (casa velha): some o pedaço que fica entre a câmera e o Cândido
            if (Camera.main != null)
            {
                Vector3 de = Camera.main.transform.position;
                Vector3 ate = alvo.position + Vector3.up * alturaAlvo;
                var raio = new Ray(de, (ate - de).normalized);
                float dist = Vector3.Distance(de, ate);
                foreach (var r in rendCasa)
                {
                    if (r == null || agora.Contains(r) || r.transform.parent == null || r.transform.parent.name != "Paredes") continue;
                    var b = r.bounds;
                    b.Expand(0.4f);
                    if (b.IntersectRay(raio, out float t) && t < dist - 0.9f) agora.Add(r);
                }
            }
        }

        // Árvores e coisas de fora entre a câmera e o Cândido: ficam transparentes (tronco e copa)
        transparentesAgora.Clear();
        if (ativo && Camera.main != null)
        {
            Vector3 de = Camera.main.transform.position;
            Vector3 ate = alvo.position + Vector3.up * alturaAlvo;
            Vector3 dir = ate - de;
            float dist = dir.magnitude;
            var raioVisao = new Ray(de, dir / dist);
            vistos.Clear();
            // o que tem colisor perto da linha de visão (no chão e subindo até a câmera)
            Vector3 chaoCam = new Vector3(de.x, alvo.position.y + 1f, de.z);
            int n = Physics.OverlapCapsuleNonAlloc(alvo.position + Vector3.up, chaoCam, raioBusca, candidatos, camadas, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) Conferir(candidatos[i], raioVisao, dist);
            n = Physics.OverlapCapsuleNonAlloc(alvo.position + Vector3.up, de, raioBusca, candidatos, camadas, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) Conferir(candidatos[i], raioVisao, dist);

            // árvores do mato perto do Cândido, mesmo as que não têm colisor (antes nunca entravam na conta)
            if (Time.time >= proximaBusca)
            {
                proximaBusca = Time.time + 0.3f;
                arvoresPerto.Clear();
                // pode ter mais de um spawner (árvores, moitas, grama)
                if (matos == null || matos.Length == 0) matos = FindObjectsByType<ProceduralVegetationSpawner>(FindObjectsSortMode.None);
                float r2 = raioArvores * raioArvores;
                Vector3 p = alvo.position;
                foreach (var mato in matos)
                {
                    if (mato == null) continue;
                    foreach (Transform a in mato.transform)
                    {
                        var d = a.position - p; d.y = 0f;
                        if (d.sqrMagnitude < r2) arvoresPerto.Add(a);
                    }
                }
            }
            foreach (var a in arvoresPerto) if (a != null) ConferirRaiz(a, raioVisao, dist);
        }

        AplicarTransparencia();
        if (rendPorRaiz.Count > 4000) rendPorRaiz.Clear(); // chunks do mato vão e vêm

        // esconde os novos
        foreach (var r in agora)
            if (r != null && !escondidos.ContainsKey(r))
            {
                escondidos[r] = r.shadowCastingMode;
                r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }

        // devolve os que não tampam mais
        if (escondidos.Count > 0) // sempre confere: trocar uma copa por outra mantém a contagem igual
        {
            var volta = new List<Renderer>();
            foreach (var kv in escondidos) if (!agora.Contains(kv.Key)) volta.Add(kv.Key);
            foreach (var r in volta)
            {
                if (r != null) r.shadowCastingMode = escondidos[r];
                escondidos.Remove(r);
            }
        }
    }

    private void Conferir(Collider col, Ray raioVisao, float dist)
    {
        if (col == null || col.transform.IsChildOf(alvo) || col is TerrainCollider) return;
        if (tremComJogador != null && col.transform.IsChildOf(tremComJogador)) return;
        // a árvore inteira (o colisor é o tronco; a copa é filha dele, ou do mesmo pai)
        var raiz = col.transform;
        var mato = DoMato(raiz);
        if (mato != null)
        {
            while (raiz.parent != null && raiz.parent != mato) raiz = raiz.parent;
            ConferirRaiz(raiz, raioVisao, dist);
            return;
        }
        // construção (casa vista de fora, galpão, vagão, barraca...): só as partes que tampam
        var unidade = Unidade(col.transform);
        if (unidade == null) return;
        // a casa em que ele está também entra: o telhado e o forro já somem pelo corte (ficam fora daqui),
        // e a parede ou porta que fica entre a câmera e ele fica semitransparente, como vista de fora
        ConferirEstrutura(unidade);
    }

    private void ConferirRaiz(Transform raiz, Ray raioVisao, float dist)
    {
        if (!vistos.Add(raiz)) return;
        if (raiz.IsChildOf(alvo) || (tremComJogador != null && raiz.IsChildOf(tremComJogador))) return;
        // renderizadores de cada coisa guardados (sem GetComponents a cada quadro); grama e moita (< 2 m) ficam de fora
        if (!rendPorRaiz.TryGetValue(raiz, out var rs))
        {
            rs = raiz.GetComponentsInChildren<Renderer>();
            if (DoMato(raiz) != null && rs.Length > 0)
            {
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                if (b.size.y < 2f) rs = new Renderer[0];
            }
            rendPorRaiz[raiz] = rs;
        }
        bool tampa = false;
        foreach (var r in rs)
        {
            if (r is ParticleSystemRenderer || !r.enabled) continue;
            if (Tampa(r, raioVisao, dist - 0.6f)) { tampa = true; break; }
        }
        if (tampa) foreach (var r in rs) if (!(r is ParticleSystemRenderer) && !agora.Contains(r)) transparentesAgora.Add(r);
    }

    // a construção inteira de um colisor: a Estrutura (casa), o trem, ou o pai mais alto que ainda não é um
    // "contêiner" da cena (muitos filhos). Guardado: só calcula uma vez por colisor.
    private Transform Unidade(Transform t)
    {
        if (unidadeDe.TryGetValue(t, out var u)) return u;
        var e = t.GetComponentInParent<Estrutura>();
        if (e != null) u = e.transform;
        else
        {
            var tr = t.GetComponentInParent<TrainInteraction>();
            if (tr != null) u = tr.transform.root;
            else
            {
                // sobe no máximo 4 níveis (um modelo em partes), sem pegar a pasta que junta tudo
                u = t;
                for (int i = 0; i < 4 && u.parent != null && u.parent.childCount <= 12 && u.parent.name != "Estruturas"; i++) u = u.parent;
            }
        }
        unidadeDe[t] = u;
        return u;
    }

    private readonly Vector3[] pontosAlvo = new Vector3[3];
    private readonly Dictionary<Renderer, bool> fatias = new Dictionary<Renderer, bool>();

    // partes da construção entre a câmera e o Cândido (pés, peito, cabeça); o que já está transparente
    // usa uma caixa um pouco maior (não volta e some de novo andando rente à quina)
    private void ConferirEstrutura(Transform unidade)
    {
        if (!vistos.Add(unidade)) return;
        if (unidade.IsChildOf(alvo)) return;
        if (tremComJogador != null && (unidade.IsChildOf(tremComJogador) || tremComJogador.IsChildOf(unidade))) return;
        if (!rendPorRaiz.TryGetValue(unidade, out var rs))
        {
            rs = unidade.GetComponentsInChildren<Renderer>();
            rendPorRaiz[unidade] = rs;
        }
        var cam = Camera.main;
        Vector3 de = cam.transform.position;
        float pe = alvo.position.y;
        pontosAlvo[0] = alvo.position + Vector3.up * 0.55f;
        pontosAlvo[1] = alvo.position + Vector3.up * 1.1f;
        pontosAlvo[2] = alvo.position + Vector3.up * 1.7f;
        foreach (var r in rs)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer || agora.Contains(r)) continue;
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
            var b = r.bounds;
            // chão, piso, plataforma em que ele pisa: não tampa (fica embaixo dos joelhos)
            if (b.max.y < pe + 0.6f) continue;
            // coisa miúda (item, caneca) não vale a pena
            if (b.size.x < 0.5f && b.size.y < 0.5f && b.size.z < 0.5f) continue;
            // bloco de parede fatiada: só o que está mesmo na frente (folga pequena, com um pouco mais para não piscar)
            bool fatia = fatias.TryGetValue(r, out var ehFatia) ? ehFatia : (fatias[r] = r.GetComponent<FatiaDeParede>() != null);
            b.Expand(fatia ? (originais.ContainsKey(r) ? 0.9f : 0.45f) : originais.ContainsKey(r) ? 0.7f : 0.2f);
            foreach (var p in pontosAlvo)
            {
                Vector3 d = p - de;
                float dist = d.magnitude;
                if (b.IntersectRay(new Ray(de, d / dist), out float t) && t < dist - 0.35f)
                {
                    transparentesAgora.Add(r);
                    deEstrutura.Add(r);
                    if (r.bounds.min.y > pe + 2.0f) deTelhado.Add(r);
                    break;
                }
            }
        }
    }

    // troca para a cópia transparente, esmaece até a opacidade e, quando para de tampar (com folga),
    // volta até 1 e devolve os materiais originais
    private void AplicarTransparencia()
    {
        if (bloco == null) bloco = new MaterialPropertyBlock();
        float agoraT = Time.time;
        foreach (var r in transparentesAgora)
        {
            if (r == null) continue;
            if (!originais.TryGetValue(r, out var e))
            {
                var mats = r.sharedMaterials;
                var copias = new Material[mats.Length];
                for (int i = 0; i < mats.Length; i++) copias[i] = Transparente(mats[i]);
                e = new Transparencia { originais = mats, copias = copias, alfa = 1f };
                originais[r] = e;
                r.sharedMaterials = copias;
            }
            e.ultimoTampou = agoraT;
        }
        if (originais.Count == 0) return;
        List<Renderer> volta = null;
        float passo = Time.deltaTime / Mathf.Max(0.01f, duracaoFade);
        foreach (var kv in originais)
        {
            var r = kv.Key; var e = kv.Value;
            if (r == null) { (volta ??= new List<Renderer>()).Add(r); continue; }
            // bloco de parede fatiada: fica bem clarinho (dá para ver o Cândido e ainda se vê onde a parede está)
            float minimo = deTelhado.Contains(r) ? opacidadeTelhado : fatias.TryGetValue(r, out var f) && f ? 0.25f : deEstrutura.Contains(r) ? opacidadeEstruturas : opacidade;
            bool tampando = agoraT - e.ultimoTampou < segurar;
            float alvoA = tampando ? minimo : 1f;
            e.alfa = Mathf.MoveTowards(e.alfa, alvoA, passo * (1f - minimo));
            if (!tampando && e.alfa >= 0.999f) { (volta ??= new List<Renderer>()).Add(r); continue; }
            Alfa(r, e, e.alfa);
        }
        if (volta != null)
            foreach (var r in volta)
            {
                if (r != null)
                {
                    r.SetPropertyBlock(null);
                    for (int i = 0; i < r.sharedMaterials.Length; i++) r.SetPropertyBlock(null, i);
                    r.sharedMaterials = originais[r].originais;
                }
                originais.Remove(r);
                deEstrutura.Remove(r);
                deTelhado.Remove(r);
            }
    }

    // a cor base de cada material com o alfa do momento (por material, sem criar cópias)
    private void Alfa(Renderer r, Transparencia e, float a)
    {
        for (int i = 0; i < e.copias.Length; i++)
        {
            var c = e.copias[i];
            if (c == null || c.renderQueue < (int)RenderQueue.Transparent || c.name.Contains("Outline")) continue;
            string prop = c.HasProperty("_BaseColor") ? "_BaseColor" : c.HasProperty("_Color") ? "_Color" : null;
            if (prop == null) continue;
            var cor = c.GetColor(prop); cor.a = a;
            r.GetPropertyBlock(bloco, i);
            bloco.SetColor(prop, cor);
            r.SetPropertyBlock(bloco, i);
        }
    }

    // o spawner (transform) de que esta coisa faz parte, ou null
    private Transform DoMato(Transform t)
    {
        if (matos == null) return null;
        foreach (var m in matos) if (m != null && t != m.transform && t.IsChildOf(m.transform)) return m.transform;
        return null;
    }

    private void OnDisable()
    {
        foreach (var kv in escondidos) if (kv.Key != null) kv.Key.shadowCastingMode = kv.Value;
        escondidos.Clear();
        foreach (var kv in originais)
            if (kv.Key != null)
            {
                for (int i = 0; i < kv.Value.copias.Length; i++) kv.Key.SetPropertyBlock(null, i);
                kv.Key.sharedMaterials = kv.Value.originais;
            }
        originais.Clear();
        deEstrutura.Clear();
        deTelhado.Clear();
    }

    // o objeto fica entre a câmera e o Cândido? O que tem colisor (tronco, parede) usa a caixa, que é justa;
    // a copa (sem colisor, redonda) usa uma esfera: a caixa dela é bem maior que as folhas e pegava o vazio do lado
    private static bool Tampa(Renderer r, Ray raio, float ate)
    {
        var b = r.bounds;
        if (r.TryGetComponent<Collider>(out var c) && !c.isTrigger)
        {
            b.Expand(0.3f);
            return b.IntersectRay(raio, out float t) && t < ate;
        }
        // elipsoide dentro da caixa (copa alta ou achatada também conta, não só a bola do meio)
        Vector3 e = b.extents * 0.85f;
        if (e.x < 0.01f || e.y < 0.01f || e.z < 0.01f) return false;
        Vector3 o = new Vector3((raio.origin.x - b.center.x) / e.x, (raio.origin.y - b.center.y) / e.y, (raio.origin.z - b.center.z) / e.z);
        Vector3 d = new Vector3(raio.direction.x / e.x, raio.direction.y / e.y, raio.direction.z / e.z);
        float A = Vector3.Dot(d, d), B = 2f * Vector3.Dot(o, d), C = Vector3.Dot(o, o) - 1f;
        float disc = B * B - 4f * A * C;
        if (disc < 0f) return false;
        float raiz = Mathf.Sqrt(disc);
        float entra = (-B - raiz) / (2f * A), sai = (-B + raiz) / (2f * A);
        return entra < ate && sai > 0f;
    }

    // cópia transparente de um material (URP Lit/Simple Lit), feita uma vez e reaproveitada
    private Material Transparente(Material m)
    {
        if (m == null) return null;
        // contorno do QuickOutline, guia invisível e o que já é transparente ficam como estão
        if (m.renderQueue >= (int)RenderQueue.Transparent || m.name.Contains("Outline") || m.name.StartsWith("Guia")) return m;
        if (copiasTransparentes.TryGetValue(m, out var c) && c != null) return c;
        string sh = m.shader != null ? m.shader.name : "";
        bool lit = sh.StartsWith("Universal Render Pipeline/Lit") || sh.StartsWith("Universal Render Pipeline/Simple Lit") || sh.StartsWith("Universal Render Pipeline/Complex Lit");
        if (lit) c = new Material(m) { name = m.name + " (transparente)" };
        else
        {
            // shader próprio (a copa usa o "Shader Graphs/Grass", com vento): não aceita ficar transparente;
            // vira um URP Lit transparente com a mesma textura e cor (o vento para só enquanto tampa)
            var refMat = Resources.Load<Material>("Shaders/Referencia URP Lit Transparente");
            c = refMat != null ? new Material(refMat) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            c.name = m.name + " (transparente)";
            Texture tex = null;
            foreach (var nome in new[] { "_BaseMap", "_MainTex", "_Albedo", "_Texture" })
                if (m.HasProperty(nome) && m.GetTexture(nome) != null) { tex = m.GetTexture(nome); break; }
            if (tex == null)
                foreach (var nome in m.GetTexturePropertyNames()) if (m.GetTexture(nome) != null) { tex = m.GetTexture(nome); break; }
            Color cor = Color.white;
            foreach (var nome in new[] { "_BaseColor", "_Albedo", "_Color" })
                if (m.HasProperty(nome)) { cor = m.GetColor(nome); break; }
            c.SetTexture("_BaseMap", tex);
            c.SetColor("_BaseColor", cor);
            if (c.HasProperty("_Smoothness")) c.SetFloat("_Smoothness", 0f);
        }
        c.SetFloat("_Surface", 1f);
        c.SetFloat("_Blend", 0f);
        c.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        c.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        c.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        c.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        // escreve profundidade: a peça transparente não mostra o lado de dentro dela mesma (fica uma
        // silhueta limpa, sem o "fantasma" das faces de trás); o que está atrás continua aparecendo
        c.SetFloat("_ZWrite", 1f);
        c.SetOverrideTag("RenderType", "Transparent");
        c.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        c.DisableKeyword("_ALPHATEST_ON");
        c.renderQueue = (int)RenderQueue.Transparent;
        // o alfa de cada momento vem do MaterialPropertyBlock (esmaecer suave, por renderizador)
        if (c.HasProperty("_BaseColor")) { var cor = c.GetColor("_BaseColor"); cor.a = 1f; c.SetColor("_BaseColor", cor); }
        else if (c.HasProperty("_Color")) { var cor = c.color; cor.a = 1f; c.color = cor; }
        copiasTransparentes[m] = c;
        return c;
    }

    public int QuantosTransparentes => originais.Count;

    /// <summary>Alfa atual de um renderizador (1 = normal, sem transparência). Para testes.</summary>
    public float AlfaDe(Renderer r) => r != null && originais.TryGetValue(r, out var e) ? e.alfa : 1f;

    public int QuantosEscondidos => escondidos.Count;
}
