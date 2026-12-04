using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Colisão dos móveis no próprio modelo. Os builders antigos punham a caixa de colisão no objeto vazio do
/// móvel (Moveis/Pia, Moveis/Criado-mudo...) e o modelo como filho: quando o modelo é arrumado na casa,
/// a caixa ficava no lugar antigo (dava para atravessar o móvel e bater no vazio). Ao carregar a cena,
/// a caixa sai do objeto vazio e cada modelo ganha a sua, do tamanho dele, que anda junto com ele.
/// Os componentes do móvel (Recipiente, Lavatorio...) ficam no objeto de cima e continuam funcionando
/// (o E acha o componente pelo colisor do filho). Não mexe na cena salva. Os prefabs dos móveis
/// (Assets/Prefabs/Moveis, ver MoveisBuilder) já vêm assim.
/// </summary>
public static class ColisoresDosMoveis
{
    private static readonly string[] pastas = { "Moveis", "Do Lado de Fora" };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AoIniciar()
    {
        Instalar();
        SceneManager.sceneLoaded -= AoCarregar;
        SceneManager.sceneLoaded += AoCarregar;
    }

    private static void AoCarregar(Scene s, LoadSceneMode m) => Instalar();

    /// <summary>Quantos móveis tiveram a colisão passada para o modelo (para testes).</summary>
    public static int Arrumados { get; private set; }

    private static void Instalar() => ArrumarTodos();

    /// <summary>Passa a colisão para o modelo em todos os móveis das casas abertas. Retorna quantos mudaram.</summary>
    public static int ArrumarTodos()
    {
        Arrumados = 0;
        foreach (var est in Object.FindObjectsByType<Estrutura>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            // o vagão do trem tem as suas zonas de uso (porta, carvão): fica como está
            if (est.GetComponentInParent<TrainInteraction>() != null || est.transform.root.GetComponentInChildren<TrainInteraction>(true) != null) continue;
            foreach (Transform pasta in est.transform)
            {
                if (System.Array.IndexOf(pastas, pasta.name) < 0) continue;
                foreach (Transform movel in pasta)
                    if (PassarParaOModelo(movel)) Arrumados++;
            }
        }
        return Arrumados;
    }

    /// <summary>
    /// Tira a caixa sólida do objeto de cima do móvel (sem modelo próprio) e põe uma em cada modelo filho,
    /// ajustada a ele. Retorna se mudou alguma coisa.
    /// </summary>
    public static bool PassarParaOModelo(Transform movel)
    {
        if (movel == null || movel.GetComponent<Renderer>() != null) return false;
        var caixas = new List<BoxCollider>();
        foreach (var bc in movel.GetComponents<BoxCollider>()) if (!bc.isTrigger) caixas.Add(bc);
        if (caixas.Count == 0) return false;
        bool algum = false;
        foreach (Transform modelo in movel)
        {
            if (modelo.GetComponentInChildren<Renderer>(true) == null) continue;
            // o modelo já tem colisão sólida própria (ou dentro dele): fica, se ela bate com o modelo;
            // caixa errada (do tamanho padrão, fora do lugar) é refeita
            var solidos = new List<Collider>();
            foreach (var c in modelo.GetComponentsInChildren<Collider>(true)) if (!c.isTrigger) solidos.Add(c);
            if (solidos.Count > 0)
            {
                bool soCaixas = solidos.TrueForAll(c => c is BoxCollider);
                if (!soCaixas || Bate(solidos, modelo)) { algum = true; continue; }
                foreach (var c in solidos) { if (Application.isPlaying) Object.Destroy(c); else Object.DestroyImmediate(c, true); }
            }
            if (Ajustar(modelo) != null) algum = true;
        }
        if (!algum) return false;
        foreach (var bc in caixas)
        {
            if (Application.isPlaying) Object.Destroy(bc);
            else Object.DestroyImmediate(bc, true);
        }
        return true;
    }

    // as caixas (no mundo) cobrem o modelo sem sobrar muito?
    private static bool Bate(List<Collider> caixas, Transform modelo)
    {
        Bounds? bc = null;
        foreach (var c in caixas)
        {
            var bx = (BoxCollider)c;
            for (int i = 0; i < 8; i++)
            {
                var canto = bx.transform.TransformPoint(bx.center + Vector3.Scale(bx.size * 0.5f, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                if (bc == null) bc = new Bounds(canto, Vector3.zero); else { var x = bc.Value; x.Encapsulate(canto); bc = x; }
            }
        }
        Bounds? br = null;
        foreach (var r in modelo.GetComponentsInChildren<Renderer>(true))
            if (br == null) br = r.bounds; else { var x = br.Value; x.Encapsulate(r.bounds); br = x; }
        if (bc == null || br == null) return true;
        float tc = bc.Value.size.magnitude, tr = br.Value.size.magnitude;
        return Vector3.Distance(bc.Value.center, br.Value.center) < 0.25f + 0.15f * tr && tc < tr * 1.4f + 0.05f && tc > tr * 0.5f;
    }

    /// <summary>Caixa de colisão no próprio objeto, do tamanho das malhas dele (no espaço dele, girado junto).</summary>
    public static BoxCollider Ajustar(Transform modelo)
    {
        bool tem = false;
        var b = new Bounds();
        void Somar(Mesh malha, Transform t)
        {
            if (malha == null) return;
            var mb = malha.bounds;
            for (int i = 0; i < 8; i++)
            {
                var canto = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var local = modelo.InverseTransformPoint(t.TransformPoint(canto));
                if (!tem) { b = new Bounds(local, Vector3.zero); tem = true; } else b.Encapsulate(local);
            }
        }
        foreach (var mf in modelo.GetComponentsInChildren<MeshFilter>(true))
            if (mf.GetComponent<MeshRenderer>() != null) Somar(mf.sharedMesh, mf.transform);
        // malha com pele: a caixa da malha não vale (vem zerada em alguns modelos); usa a caixa do renderizador
        foreach (var sk in modelo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var wb = sk.bounds;
            for (int i = 0; i < 8; i++)
            {
                var canto = wb.center + Vector3.Scale(wb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var local = modelo.InverseTransformPoint(canto);
                if (!tem) { b = new Bounds(local, Vector3.zero); tem = true; } else b.Encapsulate(local);
            }
        }
        // caixa pelo renderizador (no mundo), para conferir a da malha
        bool temR = false; var br = new Bounds();
        foreach (var r in modelo.GetComponentsInChildren<Renderer>(true))
        {
            var wb = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                var canto = wb.center + Vector3.Scale(wb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var local = modelo.InverseTransformPoint(canto);
                if (!temR) { br = new Bounds(local, Vector3.zero); temR = true; } else br.Encapsulate(local);
            }
        }
        // malha com a caixa zerada ou errada (gerada sem calcular os limites): vale a do renderizador
        bool errada = tem && temR && (b.size.magnitude > br.size.magnitude * 1.15f + 0.02f || b.size.magnitude < br.size.magnitude * 0.5f || Vector3.Distance(b.center, br.center) > 0.1f + 0.2f * br.size.magnitude);
        if (temR && (errada || !tem)) { b = br; tem = true; }
        if (tem && b.size.sqrMagnitude < 1e-4f)
        {
            tem = false;
            foreach (var r in modelo.GetComponentsInChildren<Renderer>(true))
            {
                var wb = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var canto = wb.center + Vector3.Scale(wb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var local = modelo.InverseTransformPoint(canto);
                    if (!tem) { b = new Bounds(local, Vector3.zero); tem = true; } else b.Encapsulate(local);
                }
            }
        }
        if (!tem) return null;
        var bc = modelo.gameObject.AddComponent<BoxCollider>();
        bc.center = b.center;
        // espessura mínima de 2 cm no mundo (o modelo pode ter escala 100 e medir centímetros por dentro)
        var e = modelo.lossyScale;
        float Min(float esc) => 0.02f / Mathf.Max(1e-6f, Mathf.Abs(esc));
        bc.size = new Vector3(Mathf.Max(Min(e.x), b.size.x), Mathf.Max(Min(e.y), b.size.y), Mathf.Max(Min(e.z), b.size.z));
        return bc;
    }
}
