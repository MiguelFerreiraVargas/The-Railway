using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Passa o prólogo para a câmera isométrica (igual à viagem): corpo do Cândido, câmera isométrica,
/// ModoCamera; o escritório, o banheiro e o galpão viram estruturas (a câmera chega perto e some o teto);
/// e a casa da estação, que antes era só um bloco, abre: portas, interior e a chave do escritório
/// lá dentro. Comando "prologoiso". Mexe só no Prologo.unity e volta para a cena que estava aberta.
/// </summary>
public static class PrologoIso
{
    public static void Converter(StringBuilder log)
    {
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            if (EditorSceneManager.GetSceneAt(i).isDirty) { log.AppendLine("PARADO: há cena com mudanças não salvas."); return; }
        string antes = SceneManager.GetActiveScene().path;

        var scene = EditorSceneManager.OpenScene(PrologoBuilder.ScenePath, OpenSceneMode.Single);
        try
        {
            if (!IsometricoBuilder.InstalarNa(scene, log)) return;
            var raiz = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Ferrovia Abandonada");
            if (raiz == null) { log.AppendLine("ERRO: Ferrovia Abandonada não encontrada"); return; }

            // salas feitas de caixas: o piso de cada uma é o chão da estrutura
            foreach (var nome in new[] { "Escritorio da Estacao", "Banheiro", "Galpao de Carvao" })
            {
                var g = raiz.transform.Find(nome);
                if (g == null) { log.AppendLine($"(sem {nome})"); continue; }
                var pisos = g.GetComponentsInChildren<Collider>(true).Where(c => c.name == "Piso").ToArray();
                var est = g.GetComponent<Estrutura>();
                if (est == null) est = g.gameObject.AddComponent<Estrutura>();
                est.pisos = pisos;
                est.raioVerificacao = 10f;
                EditorUtility.SetDirty(est);
                log.AppendLine($"estrutura {nome}: {pisos.Length} piso(s)");
            }

            Casa(raiz.transform, log);

            // o que se mexe ou ganha contorno não pode ser "static batching" (a porta não girava na tela e o
            // contorno não consegue ler a malha combinada)
            int soltos = 0;
            foreach (var it in raiz.GetComponentsInChildren<Interagivel>(true))
                foreach (var t in it.GetComponentsInChildren<Transform>(true))
                {
                    var f = GameObjectUtility.GetStaticEditorFlags(t.gameObject);
                    if ((f & StaticEditorFlags.BatchingStatic) == 0) continue;
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, f & ~StaticEditorFlags.BatchingStatic);
                    soltos++;
                }
            foreach (var pi in raiz.GetComponentsInChildren<PortaInteragivel>(true))
            {
                var folha = new SerializedObject(pi).FindProperty("folha").objectReferenceValue as Transform;
                if (folha == null) continue;
                foreach (var t in folha.GetComponentsInChildren<Transform>(true))
                {
                    var f = GameObjectUtility.GetStaticEditorFlags(t.gameObject);
                    if ((f & StaticEditorFlags.BatchingStatic) != 0) { GameObjectUtility.SetStaticEditorFlags(t.gameObject, f & ~StaticEditorFlags.BatchingStatic); soltos++; }
                }
            }
            log.AppendLine($"tirou o static de {soltos} peça(s) que se mexem ou ganham contorno");

            // a neblina era para primeira pessoa: com a câmera a ~30 m dela, tudo ficava cinza
            RenderSettings.fogDensity = 0.008f;
            log.AppendLine("neblina do prólogo: 0,02 -> 0,008 (câmera isométrica de longe)");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine("cena salva: " + PrologoBuilder.ScenePath);
        }
        finally
        {
            if (!string.IsNullOrEmpty(antes) && antes != PrologoBuilder.ScenePath)
                EditorSceneManager.OpenScene(antes, OpenSceneMode.Single);
        }
    }

    // A casa da estação: tira o bloco que a fechava, monta como as casas da viagem e põe a chave lá dentro.
    private static void Casa(Transform raiz, StringBuilder log)
    {
        var grupo = raiz.Find("Casa da Estacao");
        var casa = grupo != null ? grupo.Find("Casa da Estacao") : null;
        if (casa == null) { log.AppendLine("(sem a casa da estação)"); return; }
        foreach (var bc in casa.GetComponents<BoxCollider>()) Object.DestroyImmediate(bc);
        // o bloco antigo que fechava a casa toda (filho "Colisor")
        foreach (var t in casa.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Colisor").ToList()) Object.DestroyImmediate(t.gameObject);
        foreach (var nome in new[] { "Mesinha", "Luz da Casa" })
        {
            var velha = grupo.Find(nome);
            if (velha != null) Object.DestroyImmediate(velha.gameObject);
        }
        IsometricoBuilder.ConfigurarCasa(casa, log);
        Physics.SyncTransforms();
        var est = casa.GetComponent<Estrutura>();
        var piso = est != null && est.pisos.Length > 0 ? est.pisos[0] : null;
        if (piso == null) { log.AppendLine("casa sem piso: a chave fica onde estava"); return; }
        var portas = casa.GetComponentsInChildren<PortaAutomatica>().Select(p => p.GetComponent<Renderer>().bounds).ToList();

        // a porta da frente: a que tem o chão de fora (não o piso) logo do lado
        Bounds frente = portas.FirstOrDefault();
        foreach (var pb in portas)
        {
            Vector3 n = pb.size.x < pb.size.z ? Vector3.right : Vector3.forward;
            foreach (var lado in new[] { n, -n })
                if (Physics.Raycast(pb.center + lado * 1.0f + Vector3.up * 2f, Vector3.down, out var hf, 6f, ~0, QueryTriggerInteraction.Ignore) && hf.collider != piso && hf.point.y < piso.bounds.max.y - 0.1f)
                    frente = pb;
        }
        log.AppendLine($"porta da frente da casa em {frente.center:F1}");

        // mesinha encostada numa parede, longe das portas, com lugar para chegar; de preferência no cômodo do fundo
        var b = piso.bounds;
        Vector3 melhor = Vector3.positiveInfinity, paraParede = Vector3.forward; float nota = float.MinValue;
        var dirs = new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
        for (float x = b.min.x + 0.4f; x < b.max.x - 0.4f; x += 0.2f)
            for (float z = b.min.z + 0.4f; z < b.max.z - 0.4f; z += 0.2f)
            {
                var de = new Vector3(x, b.max.y + 1.8f, z);
                if (!Physics.Raycast(de, Vector3.down, out var h, 3f, ~0, QueryTriggerInteraction.Ignore) || h.collider != piso) continue;
                if (portas.Any(pb => Vector3.Distance(new Vector3(pb.center.x, h.point.y, pb.center.z), h.point) < 1.5f)) continue;
                foreach (var d in dirs)
                {
                    if (!Physics.Raycast(h.point + Vector3.up * 0.5f, d, out var w, 1f, ~0, QueryTriggerInteraction.Ignore) || w.distance < 0.42f || w.distance > 0.55f) continue;
                    Vector3 lat = Vector3.Cross(Vector3.up, d);
                    if (Physics.CheckBox(h.point + Vector3.up * 0.45f, new Vector3(0.5f, 0.35f, 0.5f), Quaternion.LookRotation(d), ~0, QueryTriggerInteraction.Ignore)) continue;
                    Vector3 pe = h.point - d * 1.0f;
                    if (Physics.CheckCapsule(pe + Vector3.up * 0.45f, pe + Vector3.up * 1.6f, 0.3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    float n2 = Vector3.Distance(new Vector3(frente.center.x, 0f, frente.center.z), new Vector3(h.point.x, 0f, h.point.z));
                    if (n2 > nota) { nota = n2; melhor = h.point; paraParede = d; }
                }
            }
        if (float.IsInfinity(melhor.x)) { log.AppendLine("casa: nenhum ponto livre no piso"); return; }

        // uma mesinha com a chave em cima
        var mesaMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scenes/Prologo/Mesa.mat");
        if (mesaMat == null) mesaMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scenes/Prologo/Madeira Velha.mat");
        var mesa = GameObject.CreatePrimitive(PrimitiveType.Cube);
        mesa.name = "Mesinha";
        mesa.transform.SetParent(grupo, true);
        mesa.transform.position = melhor + Vector3.up * 0.38f;
        mesa.transform.rotation = Quaternion.LookRotation(paraParede);
        mesa.transform.localScale = new Vector3(0.9f, 0.76f, 0.6f);
        if (mesaMat != null) mesa.GetComponent<Renderer>().sharedMaterial = mesaMat;

        // luz fraca de janela dentro da casa (sem ela o interior fica preto)
        var luz = new GameObject("Luz da Casa").AddComponent<Light>();
        luz.transform.SetParent(grupo, false);
        luz.transform.position = new Vector3(b.center.x, b.max.y + 2.2f, b.center.z);
        luz.type = LightType.Point; luz.intensity = 2.4f; luz.range = 8f; luz.shadows = LightShadows.None;
        luz.color = new Color(0.8f, 0.82f, 0.9f);

        var chave = raiz.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Chave do Escritorio");
        if (chave != null)
        {
            chave.SetParent(grupo, true);
            chave.position = melhor + Vector3.up * 0.79f;
            chave.rotation = Quaternion.LookRotation(paraParede);
            log.AppendLine($"chave do escritório agora na casa da estação, em {chave.position:F1}");
        }

        // o escritório agora aponta para a casa
        var porta = raiz.GetComponentsInChildren<PortaInteragivel>(true).FirstOrDefault();
        if (porta != null)
        {
            var so = new SerializedObject(porta);
            so.FindProperty("falaTrancada").stringValue = "Trancada. \"ESCRITÓRIO DA ESTAÇÃO\"... o chefe da estação morava na casa ao lado. A chave deve estar lá.";
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // um comentário na mesinha, depois de pegar a chave
        var com = mesa.AddComponent<Comentario>();
        var sc = new SerializedObject(com);
        sc.FindProperty("acao").stringValue = "OLHAR A MESINHA";
        sc.FindProperty("fala").stringValue = "A casa do chefe da estação. Saiu com pressa... e não voltou.";
        sc.ApplyModifiedPropertiesWithoutUndo();
        log.AppendLine($"casa da estação aberta, mesinha em {melhor:F1}");
    }
}
