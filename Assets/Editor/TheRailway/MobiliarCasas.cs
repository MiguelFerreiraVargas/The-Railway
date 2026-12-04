using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Mobília as casas da CenaPrincipal como casas de verdade (comando "mobiliarcasas"), no espírito do Project Zomboid:
/// sala (sofá, poltrona, estante, abajur, mesinha no meio), cozinha (geladeira, pia, fogão, bancada, lixeira,
/// mesa com cadeiras), quarto (cama, criado-mudo, guarda-roupa, cômoda) e a tralha de casa abandonada (caixas,
/// papelão, saco de lixo, livros). Cada grupo vai para um canto diferente da casa; cada móvel encosta numa parede,
/// longe das portas, sem bater em nada (ArrumarCasas.MobiliarModelo). Geladeira, guarda-roupa e cômoda viram
/// móveis de vasculhar (Recipiente). O que a casa já tem (pelo nome) não é repetido. Tudo fica salvo na cena,
/// em "Moveis da Casa" dentro de cada casa: dá para mover e apagar no editor.
/// </summary>
public static class MobiliarCasas
{
    private const string M = "Assets/Prefabs/Moveis/";
    private const string V = "Assets/CalebeAssets3D/VNB - Home Set/Prefabs/";

    private struct Peca
    {
        public string caminho; public float frente; public bool noMeio; public Recipiente.Tipo? vasculhar;
        public Peca(string c, float f = 1f, bool meio = false, Recipiente.Tipo? v = null) { caminho = c; frente = f; noMeio = meio; vasculhar = v; }
    }

    private static readonly Peca[] Sala = { new Peca(M + "Sofa de Sala.prefab"), new Peca(V + "Livingroom/Chair 2.prefab"), new Peca(M + "Estante de Sala.prefab"), new Peca(V + "Decoration/Lamp 1.prefab", 0f), new Peca(M + "Mesinha de Centro.prefab", 0f, true) };
    private static readonly Peca[] Cozinha = { new Peca(M + "Geladeira Velha.prefab", 1f, false, Recipiente.Tipo.Geladeira), new Peca(M + "Pia.prefab"), new Peca(V + "Kitchen/Oven.prefab"), new Peca(V + "Kitchen/Counter (Separated).prefab"), new Peca(V + "Kitchen/Trash Bin.prefab", 0f), new Peca(M + "Mesa Redonda.prefab", 0f, true), new Peca(M + "Cadeira de Jantar.prefab", 0f, true), new Peca(M + "Cadeira de Jantar.prefab", 0f, true) };
    private static readonly Peca[] Quarto = { new Peca(M + "Cama.prefab"), new Peca(M + "Criado-mudo.prefab"), new Peca(M + "Guarda-roupa.prefab", 1f, false, Recipiente.Tipo.Armario), new Peca(V + "Bedroom/Drawer 1.prefab", 1f, false, Recipiente.Tipo.Armario) };
    private static readonly Peca[] Tralha = { new Peca(M + "Caixa.prefab", 0f), new Peca(M + "Papelao.prefab", 0f), new Peca(M + "Saco de Lixo.prefab", 0f), new Peca(V + "Decoration/Books I.prefab", 0f), new Peca(M + "Caixote.prefab", 0f) };

    public static void Rodar(StringBuilder log) => Rodar(false, log);

    /// <summary>refazer: apaga os "Moveis da Casa" que este comando pôs antes e põe de novo.</summary>
    public static void Rodar(bool refazer, StringBuilder log)
    {
        var ativa = EditorSceneManager.GetActiveScene();
        if (ativa.isDirty) { log.AppendLine($"PARADO: a cena {ativa.name} tem mudanças não salvas."); return; }
        string voltar = ativa.path;
        var cena = EditorSceneManager.OpenScene(IsometricoBuilder.ScenePath, OpenSceneMode.Single);
        int total = 0;
        if (refazer)
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t != null && t.name == "Moveis da Casa").ToList())
                Object.DestroyImmediate(t.gameObject);
        Physics.SyncTransforms();
        foreach (var casa in Object.FindObjectsByType<Estrutura>(FindObjectsSortMode.None).OrderBy(e => e.name))
        {
            if (casa.GetComponentInParent<TrainInteraction>() != null || casa.transform.root.GetComponentInChildren<TrainInteraction>(true) != null) continue;
            if (casa.pisos == null || casa.pisos.Length == 0 || casa.pisos[0] == null) continue;
            bool loja = casa.name.ToLowerInvariant().Contains("mercad");
            total += Mobiliar(casa, loja, log);
        }
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        log.AppendLine($"{total} peças novas; cena salva");
        if (!string.IsNullOrEmpty(voltar) && voltar != IsometricoBuilder.ScenePath) EditorSceneManager.OpenScene(voltar, OpenSceneMode.Single);
    }

    private static int Mobiliar(Estrutura casa, bool loja, StringBuilder log)
    {
        var pb = casa.pisos[0].bounds;
        Luz(casa, pb, log);
        var pai = casa.transform.Find("Moveis da Casa");
        if (pai == null) { pai = new GameObject("Moveis da Casa").transform; pai.SetParent(casa.transform, false); }
        // o que a casa já tem (pelo nome do prefab), para não repetir
        var tem = new HashSet<string>(casa.GetComponentsInChildren<Transform>(true).Select(t => Limpo(t.name)));
        // um canto da casa para cada cômodo (a casa é dividida em quatro)
        Vector3 Canto(float u, float v) => new Vector3(Mathf.Lerp(pb.min.x, pb.max.x, u), pb.max.y, Mathf.Lerp(pb.min.z, pb.max.z, v));
        var grupos = loja
            ? new[] { (Tralha, Canto(0.25f, 0.25f)) }
            : new[] { (Sala, Canto(0.25f, 0.25f)), (Cozinha, Canto(0.75f, 0.25f)), (Quarto, Canto(0.75f, 0.75f)), (Tralha, Canto(0.25f, 0.75f)) };
        int n = 0;
        foreach (var (pecas, canto) in grupos)
        {
            GameObject mesa = null;
            foreach (var p in pecas)
            {
                var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(p.caminho);
                if (modelo == null) { log.AppendLine($"  AVISO: {p.caminho} não existe"); continue; }
                string nome = Limpo(modelo.name);
                bool repetivel = nome == "Cadeira de Jantar" || pecas == Tralha;
                if (!repetivel && tem.Contains(nome)) continue;
                // cadeira vai do lado da mesa (se a mesa entrou)
                Vector3 perto = nome == "Cadeira de Jantar" && mesa != null ? mesa.transform.position : canto;
                var go = ArrumarCasas.MobiliarModelo(casa, modelo, pai, perto, p.frente, null, p.noMeio);
                if (go == null) continue;
                tem.Add(nome); n++;
                if (nome == "Mesa Redonda") mesa = go;
                // colisão no próprio modelo (anda em volta, os próximos móveis não entram nele)
                if (go.GetComponentInChildren<Collider>() == null)
                    foreach (var mf in go.GetComponentsInChildren<MeshFilter>()) ColisoresDosMoveis.Ajustar(mf.transform);
                Physics.SyncTransforms();
                if (p.vasculhar.HasValue && go.GetComponentInChildren<Recipiente>() == null)
                {
                    var r = go.AddComponent<Recipiente>();
                    r.tipo = p.vasculhar.Value;
                    r.flag = $"casa.{casa.name}.{nome}".ToLowerInvariant().Replace(' ', '_');
                    r.semente = Mathf.Abs((casa.name + nome).GetHashCode()) % 100000;
                    r.minimo = 0; r.maximo = 2;
                    if (go.GetComponent<Collider>() == null)
                    {
                        var b = ArrumarCasas.Limites(go);
                        var bc = go.AddComponent<BoxCollider>(); bc.isTrigger = true;
                        bc.center = go.transform.InverseTransformPoint(b.center);
                        var e = go.transform.lossyScale;
                        bc.size = new Vector3(b.size.x / Mathf.Abs(e.x), b.size.y / Mathf.Abs(e.y), b.size.z / Mathf.Abs(e.z));
                    }
                }
            }
        }
        log.AppendLine($"  {casa.name}: {n} peças novas");
        return n;
    }

    // luz fraca e fria dentro da casa (a lua entrando pelas janelas): dá para ler o cômodo à noite, sem parecer lâmpada acesa
    private static void Luz(Estrutura casa, Bounds pb, StringBuilder log)
    {
        if (casa.transform.Find("Luz de Dentro") != null) return;
        var l = new GameObject("Luz de Dentro").AddComponent<Light>();
        l.transform.SetParent(casa.transform, true);
        l.transform.position = new Vector3(pb.center.x, pb.max.y + 2.3f, pb.center.z);
        l.type = LightType.Point;
        l.color = new Color(0.68f, 0.72f, 0.85f);
        l.intensity = 1.6f;
        l.range = Mathf.Max(pb.size.x, pb.size.z) * 0.75f + 2f;
        l.shadows = LightShadows.None;
        log.AppendLine($"  {casa.name}: luz de dentro (alcance {l.range:0.0} m)");
    }

    private static string Limpo(string n)
    {
        int i = n.IndexOf(" ("); if (i > 0) n = n.Substring(0, i);
        return n.Trim();
    }
}
