using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// GPU Instancing por chunk para a vegetação gerada pelo ProceduralVegetationSpawner (a grama).
///
/// Por quê: cada moita é um GameObject com o seu MeshRenderer; perto da estação ficam ~600 visíveis e,
/// como o SSAO desenha tudo duas vezes (profundidade/normais + cor), viram mais de 1.100 draw calls.
/// Aqui os objetos continuam existindo (o spawner cria, destrói e controla tudo como antes); só o desenho
/// muda: o MeshRenderer de cada moita é desligado e as moitas de cada célula (do tamanho do chunk do spawner)
/// são desenhadas juntas com Graphics.RenderMeshInstanced. O Unity descarta por câmera as células fora da
/// tela pelo worldBounds de cada uma, então uma célula visível = 1 draw call por passe, em vez de 1 por moita.
///
/// Só entra quem é "só malha": filho direto com Transform + MeshFilter + MeshRenderer, sem colisor, script
/// ou filhos (assim nada que o jogo usa deixa de existir). Desligar este componente (ou "ligado") devolve
/// os MeshRenderers normais na hora.
/// </summary>
[DisallowMultipleComponent]
public class InstanciaDeVegetacao : MonoBehaviour
{
    [Tooltip("Desenha a vegetação por instancing. Desligado = volta aos MeshRenderers de cada objeto.")]
    public bool ligado = true;
    [Tooltip("Tamanho (m) de cada célula desenhada de uma vez. Igual ao chunk do spawner funciona bem.")]
    public float celula = 20f;
    [Tooltip("De quanto em quanto tempo (s) procura moitas novas e tira as destruídas.")]
    public float intervaloBusca = 0.2f;

    /// <summary>Quantos objetos estão sendo desenhados por instancing agora (para testes).</summary>
    public int Instancias { get; private set; }
    /// <summary>Quantas células (chamadas de desenho por passe, antes do descarte da câmera) existem agora.</summary>
    public int Celulas => celulas.Count;

    private const int MaxPorChamada = 1023;

    private struct Chave : System.IEquatable<Chave>
    {
        public Mesh mesh; public int sub; public Material mat; public Vector2Int cel; public int layer; public ShadowCastingMode sombra; public bool recebe;
        public bool Equals(Chave o) => mesh == o.mesh && sub == o.sub && mat == o.mat && cel == o.cel && layer == o.layer && sombra == o.sombra && recebe == o.recebe;
        public override int GetHashCode() => (mesh.GetInstanceID() * 397 ^ mat.GetInstanceID() * 31 ^ sub) ^ cel.GetHashCode() ^ layer * 7;
    }

    private class Celula
    {
        public readonly List<Transform> objetos = new List<Transform>();
        public readonly List<MeshRenderer> renderers = new List<MeshRenderer>();
        public Matrix4x4[] matrizes = new Matrix4x4[0];
        public Bounds limites;
        public bool sujo = true;
        public RenderParams parametros;
    }

    private readonly Dictionary<Chave, Celula> celulas = new Dictionary<Chave, Celula>();
    private readonly HashSet<int> registrados = new HashSet<int>();
    private readonly HashSet<int> recusados = new HashSet<int>();
    private readonly Dictionary<Material, Material> copias = new Dictionary<Material, Material>();
    private readonly List<Component> comps = new List<Component>();
    private readonly List<Chave> vazias = new List<Chave>();
    private float proximaBusca;
    private Camera[] cameras = new Camera[4];
    private readonly List<Plane[]> planos = new List<Plane[]>();

    /// <summary>Células mandadas para desenho no último quadro (as que alguma câmera vê).</summary>
    public int Desenhadas { get; private set; }
    private bool estavaLigado;

    private void LateUpdate()
    {
        if (ligado != estavaLigado)
        {
            if (!ligado) Devolver();
            estavaLigado = ligado;
        }
        if (!ligado) return;

        if (Time.unscaledTime >= proximaBusca)
        {
            proximaBusca = Time.unscaledTime + intervaloBusca;
            Buscar();
        }

        // planos de todas as câmeras ativas (a do jogo, a de fora do trem, a do editor...): só manda
        // as células que alguma delas vê; as outras nem chegam ao Unity
        int nCams = Camera.GetAllCameras(cameras.Length >= Camera.allCamerasCount ? cameras : (cameras = new Camera[Camera.allCamerasCount + 2]));
        for (int k = 0; k < nCams; k++)
        {
            if (planos.Count <= k) planos.Add(new Plane[6]);
            GeometryUtility.CalculateFrustumPlanes(cameras[k], planos[k]);
        }
        Desenhadas = 0;
        foreach (var kv in celulas)
        {
            var c = kv.Value;
            if (c.sujo) Reconstruir(kv.Key, c);
            if (nCams > 0)
            {
                bool vista = false;
                for (int k = 0; k < nCams && !vista; k++)
                    if ((cameras[k].cullingMask & (1 << kv.Key.layer)) != 0 && GeometryUtility.TestPlanesAABB(planos[k], c.limites)) vista = true;
                if (!vista) continue;
            }
            Desenhadas++;
            int n = c.matrizes.Length;
            for (int i = 0; i < n; i += MaxPorChamada)
                Graphics.RenderMeshInstanced(c.parametros, kv.Key.mesh, kv.Key.sub, c.matrizes, Mathf.Min(MaxPorChamada, n - i), i);
        }
    }

    // procura filhos novos (o spawner cria como filhos diretos) e tira os que foram destruídos
    private void Buscar()
    {
        // destruídos
        vazias.Clear();
        foreach (var kv in celulas)
        {
            var c = kv.Value;
            for (int i = c.objetos.Count - 1; i >= 0; i--)
            {
                if (c.objetos[i] != null && c.renderers[i] != null) continue;
                c.objetos.RemoveAt(i); c.renderers.RemoveAt(i); c.sujo = true;
            }
            if (c.objetos.Count == 0) vazias.Add(kv.Key);
        }
        foreach (var k in vazias) celulas.Remove(k);

        // novos
        int filhos = transform.childCount;
        for (int i = 0; i < filhos; i++)
        {
            var t = transform.GetChild(i);
            int id = t.GetInstanceID();
            if (registrados.Contains(id) || recusados.Contains(id)) continue;
            if (!Registrar(t)) recusados.Add(id);
        }
        // ids de objetos destruídos não voltam: limpa de vez em quando para não crescer sem fim
        if (registrados.Count > 4 * Mathf.Max(1, Instancias) + 4096) RefazerIds();
        Instancias = 0; foreach (var c in celulas.Values) Instancias += c.objetos.Count;
    }

    private bool Registrar(Transform t)
    {
        if (!t.gameObject.activeInHierarchy || t.childCount > 0) return false;
        t.GetComponents(comps);
        if (comps.Count != 3) return false; // só Transform + MeshFilter + MeshRenderer
        var mf = t.GetComponent<MeshFilter>();
        var mr = t.GetComponent<MeshRenderer>();
        if (mf == null || mr == null || mf.sharedMesh == null || !mr.enabled) return false;
        var mats = mr.sharedMaterials;
        if (mats.Length == 0 || mats.Length > mf.sharedMesh.subMeshCount) return false;
        foreach (var m in mats) if (m == null || !m.shader.isSupported) return false;
        if (mr.HasPropertyBlock()) return false;

        var cel = new Vector2Int(Mathf.FloorToInt(t.position.x / celula), Mathf.FloorToInt(t.position.z / celula));
        for (int s = 0; s < mats.Length; s++)
        {
            var chave = new Chave { mesh = mf.sharedMesh, sub = s, mat = Copia(mats[s]), cel = cel, layer = t.gameObject.layer, sombra = mr.shadowCastingMode, recebe = mr.receiveShadows };
            if (!celulas.TryGetValue(chave, out var c)) celulas[chave] = c = new Celula();
            c.objetos.Add(t); c.renderers.Add(mr); c.sujo = true;
        }
        mr.enabled = false;
        registrados.Add(t.GetInstanceID());
        return true;
    }

    // a vegetação não se mexe depois de criada: as matrizes só mudam quando entra ou sai alguém
    private void Reconstruir(Chave k, Celula c)
    {
        c.sujo = false;
        if (c.matrizes.Length != c.objetos.Count) c.matrizes = new Matrix4x4[c.objetos.Count];
        var b = new Bounds();
        for (int i = 0; i < c.objetos.Count; i++)
        {
            c.matrizes[i] = c.objetos[i].localToWorldMatrix;
            var rb = Caixa(k.mesh.bounds, c.matrizes[i]);
            if (i == 0) b = rb; else b.Encapsulate(rb);
        }
        c.limites = b;
        c.parametros = new RenderParams(k.mat)
        {
            worldBounds = b,
            layer = k.layer,
            shadowCastingMode = k.sombra,
            receiveShadows = k.recebe,
            // sem light probes na cena: a luz ambiente vem da sonda ambiente, como nos MeshRenderers
            lightProbeUsage = LightProbeUsage.BlendProbes,
            reflectionProbeUsage = ReflectionProbeUsage.BlendProbes,
        };
    }

    // caixa da malha levada para o mundo (os 8 cantos)
    private static Bounds Caixa(Bounds local, Matrix4x4 m)
    {
        Vector3 c = local.center, e = local.extents;
        var b = new Bounds(m.MultiplyPoint3x4(c), Vector3.zero);
        for (int i = 0; i < 8; i++)
            b.Encapsulate(m.MultiplyPoint3x4(c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z)));
        return b;
    }

    // cópia do material com instancing ligado (o material do projeto não é alterado)
    private Material Copia(Material m)
    {
        if (copias.TryGetValue(m, out var c) && c != null) return c;
        c = m.enableInstancing ? m : new Material(m) { name = m.name + " (instancing)", enableInstancing = true };
        copias[m] = c;
        return c;
    }

    private void RefazerIds()
    {
        registrados.Clear();
        foreach (var c in celulas.Values) foreach (var t in c.objetos) if (t != null) registrados.Add(t.GetInstanceID());
        recusados.Clear();
    }

    // devolve os MeshRenderers de cada objeto (desligar o componente, ou "ligado" falso)
    private void Devolver()
    {
        foreach (var c in celulas.Values)
            foreach (var r in c.renderers)
                if (r != null) r.enabled = true;
        celulas.Clear(); registrados.Clear(); recusados.Clear();
        Instancias = 0;
    }

    private void OnDisable() { Devolver(); estavaLigado = false; }

    private void OnDestroy()
    {
        foreach (var kv in copias) if (kv.Value != null && kv.Value != kv.Key) Destroy(kv.Value);
        copias.Clear();
    }
}
