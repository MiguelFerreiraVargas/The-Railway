using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Correções salvas na CenaPrincipal (comando "jogoarrumar"):
///  - eventos da ferrovia: eram 12, um a cada ~7% da linha (o trem parava a cada meio minuto e parecia bug).
///    Ficam 5, bem espaçados e de tipos variados; os outros 7 ficam desligados (não apagados: é só religar
///    o objeto no Inspector). Saem os de cervos, que andavam para fora da linha antes do trem chegar e o
///    trem parava "por nada";
///  - contornos (QuickOutline) esquecidos nos modelos: as latas do mercadinho tinham um contorno branco sempre
///    aceso. O único contorno do jogo é o do DestaqueItem, só com o mouse em cima.
/// </summary>
public static class JogoArrumar
{
    /// <summary>Marcas dos eventos que continuam: árvore (12%), lobos (27%), pedras (47%), árvore (62%), pedras (80%).</summary>
    public static readonly string[] EventosAtivos = { "ferrovia.evento2", "ferrovia.evento4", "ferrovia.evento7", "ferrovia.evento9", "ferrovia.evento11" };

    /// <summary>
    /// HUD (prefab do Sistema do Jogador): o painel de necessidades sobe 40 px (o "ESTAMINA" saía da tela).
    /// O SistemaJogadorBuilder já monta assim; isto acerta o prefab que existe sem reconstruir tudo.
    /// </summary>
    public static void Hud(StringBuilder log)
    {
        var raiz = UnityEditor.PrefabUtility.LoadPrefabContents(SistemaJogadorBuilder.PrefabPath);
        try
        {
            var painel = raiz.transform.Find("Tela/HUD/Painel") as RectTransform;
            var dicas = raiz.transform.Find("Tela/HUD/Dicas Consumo") as RectTransform;
            if (painel == null) { log.AppendLine("  AVISO: Tela/HUD/Painel não encontrado"); return; }
            if (painel.offsetMin.y >= 39f) { log.AppendLine("  HUD: painel já está no lugar"); return; }
            painel.offsetMin += new Vector2(0f, 40f); painel.offsetMax += new Vector2(0f, 40f);
            if (dicas != null) dicas.anchoredPosition += new Vector2(0f, 40f);
            UnityEditor.PrefabUtility.SaveAsPrefabAsset(raiz, SistemaJogadorBuilder.PrefabPath);
            log.AppendLine("  HUD: painel de necessidades 40 px acima");
        }
        finally { UnityEditor.PrefabUtility.UnloadPrefabContents(raiz); }
    }

    /// <summary>
    /// Gira o modelo de dentro de um prefab (os filhos da raiz) em volta de um eixo e o põe de volta em pé no chão,
    /// centrado na raiz (comando "girarprefab:caminho:x|y|z:graus"). Para prefabs que vieram deitados do modelo.
    /// </summary>
    public static void GirarPrefab(string caminho, char eixo, float graus, StringBuilder log)
    {
        var raiz = PrefabUtility.LoadPrefabContents(caminho);
        try
        {
            if (eixo == 'e')
            {
                // "e" = escala: o modelo inteiro fica "graus" vezes maior (0,75 = 75%)
                foreach (Transform f in raiz.transform) { f.localPosition *= graus; f.localScale *= graus; }
            }
            else
            {
                var giro = Quaternion.AngleAxis(graus, eixo == 'x' ? Vector3.right : eixo == 'y' ? Vector3.up : Vector3.forward);
                foreach (Transform f in raiz.transform)
                {
                    f.localPosition = giro * f.localPosition;
                    f.localRotation = giro * f.localRotation;
                }
            }
            var b = ArrumarCasas.Limites(raiz);
            var desl = new Vector3(raiz.transform.position.x - b.center.x, raiz.transform.position.y - b.min.y, raiz.transform.position.z - b.center.z);
            foreach (Transform f in raiz.transform) f.position += desl;
            foreach (var bc in raiz.GetComponentsInChildren<BoxCollider>(true))
                if (bc.GetComponent<MeshFilter>() != null) ColisoresDosMoveis.Ajustar(bc.transform);
            PrefabUtility.SaveAsPrefabAsset(raiz, caminho);
            b = ArrumarCasas.Limites(raiz);
            log.AppendLine($"  {caminho}: girado {graus}° em {eixo}; agora {b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00} m");
        }
        finally { PrefabUtility.UnloadPrefabContents(raiz); }
    }

    /// <summary>Lista os colisores dos móveis postos pelo MobiliarCasas (tamanho e onde), para achar algum fora do lugar.</summary>
    public static void DiagMoveis(StringBuilder log)
    {
        var ativa = EditorSceneManager.GetActiveScene();
        if (ativa.isDirty) { log.AppendLine("PARADO: cena com mudanças"); return; }
        string voltar = ativa.path;
        EditorSceneManager.OpenScene(IsometricoBuilder.ScenePath, OpenSceneMode.Single);
        foreach (var grupo in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == "Moveis da Casa"))
        {
            log.AppendLine("== " + grupo.parent.name);
            foreach (var c in grupo.GetComponentsInChildren<Collider>(true))
            {
                var b = c.bounds;
                var rs = c.GetComponentsInChildren<Renderer>();
                var rb = ArrumarCasas.Limites(c.transform.root == c.transform ? c.gameObject : c.gameObject);
                log.AppendLine($"  {(c.isTrigger ? "gatilho" : "SÓLIDO ")} {c.GetType().Name} {c.transform.parent?.name}/{c.name}: {b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00} em {b.center:F1} (modelo {rb.size.x:0.00} x {rb.size.y:0.00} x {rb.size.z:0.00})");
            }
        }
        if (!string.IsNullOrEmpty(voltar)) EditorSceneManager.OpenScene(voltar, OpenSceneMode.Single);
    }

    // ------------------------------------------------------------------ passagem dentro das casas

    /// <summary>
    /// Mede, em cada casa, quanto do piso o Cândido alcança andando a partir das portas de fora (grade de 25 cm,
    /// cápsula do tamanho dele), com e sem os móveis postos pelo MobiliarCasas. Móvel que fecha passagem aparece
    /// na lista. Com "tirar", desliga (não apaga) os móveis que fecham passagem. Comando "diagpassagem[:tirar]".
    /// </summary>
    public static void DiagPassagem(bool tirar, StringBuilder log)
    {
        var ativa = EditorSceneManager.GetActiveScene();
        if (ativa.isDirty) { log.AppendLine("PARADO: cena com mudanças"); return; }
        string voltar = ativa.path;
        var cena = EditorSceneManager.OpenScene(IsometricoBuilder.ScenePath, OpenSceneMode.Single);
        int tirados = 0;
        foreach (var casa in Object.FindObjectsByType<Estrutura>(FindObjectsSortMode.None).OrderBy(e => e.name))
        {
            if (casa.pisos == null || casa.pisos.Length == 0 || casa.pisos[0] == null) continue;
            var grupo = casa.transform.Find("Moveis da Casa");
            Physics.SyncTransforms();
            int com = Alcance(casa);
            if (grupo == null) { log.AppendLine($"  {casa.name}: {com} células (sem móveis novos)"); continue; }
            grupo.gameObject.SetActive(false); Physics.SyncTransforms();
            int sem = Alcance(casa);
            grupo.gameObject.SetActive(true); Physics.SyncTransforms();
            log.AppendLine($"  {casa.name}: alcança {com} células com os móveis novos, {sem} sem ({(sem > 0 ? 100f * com / sem : 0):0}%)");
            if (sem - com < 12) continue;
            // qual móvel fecha passagem: tira um por vez e vê se o alcance volta
            foreach (Transform m in grupo)
            {
                m.gameObject.SetActive(false); Physics.SyncTransforms();
                int sem1 = Alcance(casa);
                m.gameObject.SetActive(true); Physics.SyncTransforms();
                if (sem1 - com >= 12)
                {
                    log.AppendLine($"    FECHA PASSAGEM: {m.name} (sem ele: +{sem1 - com} células)");
                    if (tirar) { m.gameObject.SetActive(false); Physics.SyncTransforms(); com = Alcance(casa); tirados++; }
                }
            }
        }
        if (tirar && tirados > 0) { EditorSceneManager.MarkSceneDirty(cena); EditorSceneManager.SaveScene(cena); log.AppendLine($"{tirados} móveis desligados; cena salva"); }
        if (!string.IsNullOrEmpty(voltar) && voltar != IsometricoBuilder.ScenePath) EditorSceneManager.OpenScene(voltar, OpenSceneMode.Single);
    }

    // células de 25 cm do piso alcançáveis a pé a partir das portas de fora
    private static int Alcance(Estrutura casa)
    {
        var piso = casa.pisos[0];
        var pb = piso.bounds;
        const float passo = 0.25f, raio = 0.28f;
        int nx = Mathf.CeilToInt(pb.size.x / passo) + 1, nz = Mathf.CeilToInt(pb.size.z / passo) + 1;
        var livre = new int[nx, nz]; // 0 = não sabe, 1 = livre, 2 = bloqueado
        bool Livre(int i, int k)
        {
            if (livre[i, k] != 0) return livre[i, k] == 1;
            var p = new Vector3(pb.min.x + i * passo, pb.max.y, pb.min.z + k * passo);
            bool ok = Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out var h, 1.2f, ~0, QueryTriggerInteraction.Ignore)
                && casa.pisos.Contains(h.collider) && h.point.y > pb.max.y - 0.3f
                && !Physics.CheckCapsule(h.point + Vector3.up * (raio + 0.3f), h.point + Vector3.up * 1.6f, raio, ~0, QueryTriggerInteraction.Ignore);
            livre[i, k] = ok ? 1 : 2;
            return ok;
        }
        var fila = new Queue<Vector2Int>();
        var visto = new bool[nx, nz];
        // começa do lado de dentro de cada porta de fora (ativa)
        foreach (var porta in casa.GetComponentsInChildren<PortaAutomatica>(false))
        {
            var r = porta.GetComponent<Renderer>();
            Vector3 c = r != null ? r.bounds.center : porta.transform.position;
            for (int di = -6; di <= 6; di++)
                for (int dk = -6; dk <= 6; dk++)
                {
                    int i = Mathf.RoundToInt((c.x - pb.min.x) / passo) + di, k = Mathf.RoundToInt((c.z - pb.min.z) / passo) + dk;
                    if (i < 0 || k < 0 || i >= nx || k >= nz || visto[i, k] || !Livre(i, k)) continue;
                    visto[i, k] = true; fila.Enqueue(new Vector2Int(i, k));
                }
        }
        int n = 0;
        while (fila.Count > 0)
        {
            var c = fila.Dequeue(); n++;
            foreach (var d in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
            {
                var q = c + d;
                if (q.x < 0 || q.y < 0 || q.x >= nx || q.y >= nz || visto[q.x, q.y] || !Livre(q.x, q.y)) continue;
                visto[q.x, q.y] = true; fila.Enqueue(q);
            }
        }
        return n;
    }

    /// <summary>Folha de prévias: cada prefab visto de +Z (de frente para o eixo Z), em grade, numa imagem só.</summary>
    public static void Folha(string[] caminhos, string arquivo, StringBuilder log)
    {
        const int lado = 256; int colunas = 4, linhas = Mathf.CeilToInt(caminhos.Length / 4f);
        var folha = new Texture2D(lado * colunas, lado * linhas, TextureFormat.RGB24, false);
        var ps = EditorSceneManager.NewPreviewScene();
        try
        {
            var luz = new GameObject("luz").AddComponent<Light>(); luz.type = LightType.Directional; luz.transform.rotation = Quaternion.Euler(35f, 200f, 0f); luz.intensity = 1.6f;
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(luz.gameObject, ps);
            var camGo = new GameObject("cam"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo, ps);
            var cam = camGo.AddComponent<Camera>(); cam.scene = ps; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.35f, 0.38f, 0.42f); cam.fieldOfView = 30f;
            var rt = new RenderTexture(lado, lado, 24); cam.targetTexture = rt;
            for (int i = 0; i < caminhos.Length; i++)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>(caminhos[i]);
                if (pf == null) { log.AppendLine("  não existe: " + caminhos[i]); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, ps);
                var b = ArrumarCasas.Limites(go);
                // de +Z, um pouco de cima e de lado (dá para ver o volume)
                camGo.transform.position = b.center + new Vector3(0.35f, 0.45f, 1f).normalized * b.size.magnitude * 1.9f;
                camGo.transform.LookAt(b.center);
                cam.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(lado, lado, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, lado, lado), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                folha.SetPixels((i % colunas) * lado, (linhas - 1 - i / colunas) * lado, lado, lado, tex.GetPixels());
                Object.DestroyImmediate(tex); Object.DestroyImmediate(go);
                log.AppendLine($"  {i}: {System.IO.Path.GetFileNameWithoutExtension(caminhos[i])} {b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00} (centro {b.center.x:0.00},{b.center.z:0.00})");
            }
            cam.targetTexture = null; Object.DestroyImmediate(rt);
            System.IO.File.WriteAllBytes(arquivo, folha.EncodeToPNG());
        }
        finally { EditorSceneManager.ClosePreviewScene(ps); }
    }

    public static void Rodar(StringBuilder log)
    {
        Hud(log);
        var ativa = EditorSceneManager.GetActiveScene();
        if (ativa.isDirty) { log.AppendLine($"PARADO: a cena {ativa.name} tem mudanças não salvas."); return; }
        string voltar = ativa.path;
        var cena = EditorSceneManager.OpenScene(IsometricoBuilder.ScenePath, OpenSceneMode.Single);

        foreach (var e in Object.FindObjectsByType<EventoFerrovia>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(e => e.t))
        {
            bool fica = EventosAtivos.Contains(e.flag);
            if (e.gameObject.activeSelf != fica) e.gameObject.SetActive(fica);
            log.AppendLine($"  evento {e.flag} ({e.tipo}, t {e.t:0.00}): {(fica ? "ativo" : "desligado")}");
        }

        // minimapa: o novo (redondo, do mapa de papel) entra; o antigo (câmera de cima + imagem esticada) fica desligado
        var mapa = Object.FindFirstObjectByType<MapaDoMundo>(FindObjectsInactive.Include);
        if (mapa != null && Object.FindFirstObjectByType<Minimapa>(FindObjectsInactive.Include) == null)
        {
            var mm = new GameObject("Minimapa").AddComponent<Minimapa>();
            mm.mapa = mapa;
            log.AppendLine("  minimapa novo na cena");
        }
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if ((t.name == "Minimap" && t.GetComponent<RectTransform>() != null) || t.GetComponent<MinimapCameraFollow>() != null)
            {
                if (t.gameObject.activeSelf) { t.gameObject.SetActive(false); log.AppendLine($"  minimapa antigo desligado: {t.name}"); }
            }

        int contornos = 0;
        foreach (var o in Object.FindObjectsByType<Outline>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Object.DestroyImmediate(o, true);
            contornos++;
        }
        log.AppendLine($"  contornos esquecidos removidos: {contornos}");

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        log.AppendLine("cena salva: " + IsometricoBuilder.ScenePath);
        if (!string.IsNullOrEmpty(voltar) && voltar != IsometricoBuilder.ScenePath) EditorSceneManager.OpenScene(voltar, OpenSceneMode.Single);
    }
}
