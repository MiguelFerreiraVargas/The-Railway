using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Na câmera isométrica (dentro das estruturas), esconde o telhado e as paredes da casa que tampam o
/// Cândido (o objeto vira "só sombra" e volta ao normal depois). Árvores e outras coisas de fora que
/// ficam entre a câmera e ele ficam transparentes, tronco e copa: dá para ver através sem que nada
/// suma (antes sumia e o colisor continuava lá, dava para bater no "vazio").
/// </summary>
public class OcultarObstaculos : MonoBehaviour
{
    public Transform alvo;
    [Tooltip("Altura do ponto do jogador que precisa ficar visível.")]
    public float alturaAlvo = 1.0f;
    public LayerMask camadas = ~0;

    private readonly Dictionary<Renderer, ShadowCastingMode> escondidos = new Dictionary<Renderer, ShadowCastingMode>();
    private readonly HashSet<Renderer> agora = new HashSet<Renderer>();
    // transparência das árvores: material original de cada renderizador e a cópia transparente de cada material
    private readonly HashSet<Renderer> transparentesAgora = new HashSet<Renderer>();
    private readonly Dictionary<Renderer, Material[]> originais = new Dictionary<Renderer, Material[]>();
    private static readonly Dictionary<Material, Material> copiasTransparentes = new Dictionary<Material, Material>();
    [Tooltip("Quanto as árvores que tampam o Cândido ficam visíveis (0 = some, 1 = normal).")]
    [Range(0f, 1f)] public float opacidade = 0.22f;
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
        if (casaAtual != null)
        {
            // o andar em que o Cândido está (casa de dois andares: no térreo some o de cima)
            var piso = casaAtual.PisoAtual != null ? casaAtual.PisoAtual : casaAtual.pisos != null && casaAtual.pisos.Length > 0 ? casaAtual.pisos[0] : null;
            float pisoTopo = piso != null ? piso.bounds.max.y : alvo.position.y;
            if (casaAtual.PisoAtual != null && casaAtual.PisoAtual.bounds.size.y < 0.6f) pisoTopo = Mathf.Max(pisoTopo, casaAtual.PisoAtual.bounds.max.y);
            if (cacheCasa != casaAtual) { cacheCasa = casaAtual; rendCasa = casaAtual.GetComponentsInChildren<Renderer>(); }
            bool paredeInteiraSumiu = false;
            foreach (var r in rendCasa)
                if (r != null && r.bounds.center.y > pisoTopo + alturaParede)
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

        // transparência: os novos ganham a cópia transparente; os que não tampam mais voltam ao original
        foreach (var r in transparentesAgora)
            if (r != null && !originais.ContainsKey(r))
            {
                var mats = r.sharedMaterials;
                originais[r] = mats;
                var t = new Material[mats.Length];
                for (int i = 0; i < mats.Length; i++) t[i] = Transparente(mats[i]);
                r.sharedMaterials = t;
            }
        if (originais.Count > 0)
        {
            var volta = new List<Renderer>();
            foreach (var kv in originais) if (!transparentesAgora.Contains(kv.Key)) volta.Add(kv.Key);
            foreach (var r in volta)
            {
                if (r != null) r.sharedMaterials = originais[r];
                originais.Remove(r);
            }
        }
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
        if (col.GetComponentInParent<Estrutura>() != null) return; // casas: as paredes de fora já ficam atrás
        // a árvore inteira (o colisor é o tronco; a copa é filha dele, ou do mesmo pai)
        var raiz = col.transform;
        var mato = DoMato(raiz);
        if (mato != null) while (raiz.parent != null && raiz.parent != mato) raiz = raiz.parent;
        ConferirRaiz(raiz, raioVisao, dist);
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
        foreach (var kv in originais) if (kv.Key != null) kv.Key.sharedMaterials = kv.Value;
        originais.Clear();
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
        c.SetFloat("_ZWrite", 0f);
        c.SetOverrideTag("RenderType", "Transparent");
        c.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        c.DisableKeyword("_ALPHATEST_ON");
        c.renderQueue = (int)RenderQueue.Transparent;
        if (c.HasProperty("_BaseColor")) { var cor = c.GetColor("_BaseColor"); cor.a = opacidade; c.SetColor("_BaseColor", cor); }
        else if (c.HasProperty("_Color")) { var cor = c.color; cor.a = opacidade; c.color = cor; }
        copiasTransparentes[m] = c;
        return c;
    }

    public int QuantosTransparentes => originais.Count;

    public int QuantosEscondidos => escondidos.Count;
}
