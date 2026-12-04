using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Arruma o prólogo para a câmera isométrica e salva a cena (tudo fica como objeto de verdade, editável):
///  - sai o escritório da estação (uma caixa vazia); a alavanca do regulador, os fósforos, a soda, o
///    calendário e o jornal 5 vão para a casa da estação, que deixa de precisar de chave;
///  - a casa fica só com a porta da frente e ganha móveis de verdade (mesa com as coisas em cima,
///    cadeiras, cama, armário para vasculhar);
///  - o banheiro vira o modelo "outhouse" (Assets/CalebeAssets3D/Banheiro), com o uso na porta;
///  - os dois cubos brancos do lado do vagão ficam só com a colisão (sem aparecer);
///  - a imagem fica igual à da cena principal: sem granulado nem vinheta forte; a tontura do começo dura menos;
///  - o corpo do Cândido é o novo.
/// Comando "prologoarrumar".
/// </summary>
public static class PrologoArrumar
{
    private const string Cena = "Assets/Scenes/Prologo.unity";
    private const string Outhouse = "Assets/CalebeAssets3D/Banheiro/source/outhouse.fbx";

    public static void Rodar(StringBuilder log)
    {
        var ativa = EditorSceneManager.GetActiveScene();
        if (ativa.isDirty) { log.AppendLine($"PARADO: a cena {ativa.name} tem mudanças não salvas."); return; }
        string voltar = ativa.path;
        var cena = EditorSceneManager.OpenScene(Cena, OpenSceneMode.Single);

        Trem(log);
        var casa = Object.FindObjectsByType<Estrutura>(FindObjectsSortMode.None).First(e => e.name == "Casa da Estacao");
        var guardados = TirarEscritorio(log);
        CasaDaEstacao(casa, guardados, log);
        Banheiro(log);
        Imagem(log);
        ArrumarCasas.TrocarCorpo(log);
        TextoDoObjetivo(log);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        log.AppendLine("cena salva: " + Cena);
        if (!string.IsNullOrEmpty(voltar) && voltar != Cena) EditorSceneManager.OpenScene(voltar, OpenSceneMode.Single);
    }

    // os cubos brancos (bloqueios) do lado do vagão: ficam só com a colisão
    private static void Trem(StringBuilder log)
    {
        var trem = GameObject.Find("Trem Parado");
        if (trem == null) return;
        foreach (var r in trem.GetComponentsInChildren<MeshRenderer>(true))
            if ((r.name == "Cube" || r.name.StartsWith("Cube (")) && r.sharedMaterial != null && r.sharedMaterial.name == "Lit" && r.enabled)
            {
                r.enabled = false;
                log.AppendLine($"  {r.name} do vagão: só a colisão (era um cubo branco)");
            }
    }

    // o escritório sai; o que tinha dentro e importa fica guardado para ir para a casa
    private static Transform[] TirarEscritorio(StringBuilder log)
    {
        var esc = GameObject.Find("Escritorio da Estacao");
        var nomes = new[] { "Alavanca do Regulador", "Fosforos", "Soda", "Calendario", "Jornal 5" };
        // as coisas do escritório: dentro dele, ou já na casa (quando a arrumação roda de novo)
        var guardados = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(t => nomes.Contains(t.name) && (esc == null || t.IsChildOf(esc.transform) || t.parent == null || t.parent.name == "Moveis")).ToArray();
        foreach (var t in guardados) t.SetParent(null, true);
        if (esc != null) Object.DestroyImmediate(esc);
        // a chave do escritório não serve mais
        var chave = GameObject.Find("Chave do Escritorio");
        if (chave != null) Object.DestroyImmediate(chave);
        log.AppendLine($"  escritório removido; vão para a casa: {string.Join(", ", guardados.Select(t => t.name))}");
        return guardados;
    }

    private static void CasaDaEstacao(Estrutura casa, Transform[] guardados, StringBuilder log)
    {
        ArrumarCasas.SoPortasDeFora(casa, log);
        // a mesinha de cubo sai: entram móveis de verdade
        var velha = GameObject.Find("Mesinha");
        if (velha != null) Object.DestroyImmediate(velha);
        var raiz = casa.transform.parent != null ? casa.transform.parent : casa.transform;
        // a pasta de móveis das rodadas anteriores sai inteira (as coisas da história já foram guardadas)
        foreach (var velhos in casa.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Moveis").ToList())
            Object.DestroyImmediate(velhos.gameObject);
        foreach (var velhos in raiz.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Moveis" && t != null).ToList())
            if (velhos != null) Object.DestroyImmediate(velhos.gameObject);
        Transform moveis;
        moveis = new GameObject("Moveis").transform;
        moveis.SetParent(casa.transform, false);
        Physics.SyncTransforms();

        var pb = casa.pisos[0].bounds;
        var mesa = ArrumarCasas.Mobiliar(casa, "Mesa Redonda", moveis, pb.center, 0f, log, noMeio: true, nome: "Mesa");
        if (mesa != null)
        {
            ArrumarCasas.Mobiliar(casa, "Cadeira de Jantar", moveis, mesa.transform.position, 0f, log, noMeio: false, nome: "Cadeira");
            // em cima da mesa: a alavanca, os fósforos e a soda (as coisas da história ficam à vista)
            Vector2[] lugares = { new Vector2(0.5f, 0.55f), new Vector2(0.25f, 0.3f), new Vector2(0.75f, 0.3f), new Vector2(0.3f, 0.75f) };
            int i = 0;
            foreach (var t in guardados.Where(t => t.name != "Calendario" && t.GetComponent<Jornal>() == null))
            {
                t.SetParent(moveis, true);
                ArrumarCasas.EmCima(t, mesa, lugares[i++ % lugares.Length]);
                log.AppendLine($"    {t.name} em cima da mesa ({t.position:F2})");
            }
            var jornal = guardados.FirstOrDefault(t => t.GetComponent<Jornal>() != null);
            if (jornal != null)
            {
                jornal.SetParent(moveis, true);
                ArrumarCasas.EmCima(jornal, mesa, new Vector2(0.75f, 0.75f));
                log.AppendLine($"    {jornal.name} em cima da mesa");
            }
            // a mesa conta o que aconteceu
            var com = mesa.AddComponent<Comentario>();
            com.Configurar("OLHAR A MESA", "A casa do chefe da estação. Largou tudo em cima da mesa e saiu com pressa.");
            var bc = mesa.AddComponent<BoxCollider>(); bc.isTrigger = true;
            var bm = ArrumarCasas.Limites(mesa);
            bc.center = mesa.transform.InverseTransformPoint(bm.center); bc.size = mesa.transform.InverseTransformVector(bm.size + new Vector3(0.1f, 0.1f, 0.1f));
            bc.size = new Vector3(Mathf.Abs(bc.size.x), Mathf.Abs(bc.size.y), Mathf.Abs(bc.size.z));
        }
        var cama = ArrumarCasas.Mobiliar(casa, "Cama", moveis, new Vector3(pb.max.x, pb.center.y, pb.min.z), 0f, log);
        var armario = ArrumarCasas.Mobiliar(casa, "Armario", moveis, new Vector3(pb.min.x, pb.center.y, pb.max.z), -1f, log);
        if (armario != null && armario.GetComponent<Recipiente>() is Recipiente r) { r.flag = "prologo.casa.armario"; EditorUtility.SetDirty(r); }
        var criado = ArrumarCasas.Mobiliar(casa, "Criado-mudo", moveis, cama != null ? cama.transform.position : (Vector3?)null, -1f, log);
        if (criado != null && criado.GetComponent<Recipiente>() is Recipiente r2) { r2.flag = "prologo.casa.criado"; EditorUtility.SetDirty(r2); }

        // o calendário na parede mais perto da mesa, na altura dos olhos
        var cal = guardados.FirstOrDefault(t => t.name == "Calendario");
        if (cal != null && mesa != null)
        {
            cal.SetParent(moveis, true);
            Vector3 de = mesa.transform.position + Vector3.up * 1.6f;
            float melhor = 99f; RaycastHit h = default;
            foreach (var d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                if (Physics.Raycast(de, d, out var hh, 6f, ~0, QueryTriggerInteraction.Ignore) && hh.distance < melhor) { melhor = hh.distance; h = hh; }
            if (melhor < 99f)
            {
                cal.position = h.point + h.normal * 0.04f;
                cal.rotation = Quaternion.LookRotation(-h.normal, Vector3.up);
                log.AppendLine($"    calendário na parede ({cal.position:F2})");
            }
        }
        // a luz de dentro no meio da casa
        var luz = raiz.Find("Luz da Casa");
        if (luz != null) luz.position = new Vector3(pb.center.x, pb.max.y + 2.4f, pb.center.z);
    }

    // o banheiro vira a casinha de madeira (outhouse); o uso fica na porta
    private static void Banheiro(StringBuilder log)
    {
        var est = Object.FindObjectsByType<Estrutura>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(e => e.name == "Banheiro");
        var raiz = est != null ? est.transform : GameObject.Find("Banheiro")?.transform;
        if (raiz == null) { log.AppendLine("  sem banheiro"); return; }
        if (raiz.Find("Casinha") != null) { log.AppendLine("  banheiro já é a casinha"); return; }
        // o centro e a frente do banheiro antigo (a porta ficava em +Z)
        var b = ArrumarCasas.Limites(raiz.gameObject);
        Vector3 centro = new Vector3(b.center.x, 0f, b.center.z);
        var usar = raiz.GetComponentInChildren<Banheiro>(true);
        if (usar != null) usar.transform.SetParent(raiz, true);
        foreach (Transform t in raiz.Cast<Transform>().ToList())
            if (usar == null || t != usar.transform) Object.DestroyImmediate(t.gameObject);
        if (est != null) Object.DestroyImmediate(est); // não é para entrar: usa pela porta

        var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(Outhouse);
        var casinha = (GameObject)PrefabUtility.InstantiatePrefab(modelo, raiz);
        casinha.name = "Casinha";
        casinha.transform.localScale = Vector3.one * 0.01f;
        Physics.SyncTransforms();
        // a porta do modelo virada para +Z (onde ficava a porta do banheiro antigo)
        var porta = casinha.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == "Door");
        var bc0 = ArrumarCasas.Limites(casinha);
        if (porta != null)
        {
            Vector3 d = porta.bounds.center - bc0.center; d.y = 0f;
            float giro = Vector3.SignedAngle(d, Vector3.forward, Vector3.up);
            casinha.transform.rotation = Quaternion.Euler(0f, Mathf.Round(giro / 90f) * 90f, 0f) * casinha.transform.rotation;
            Physics.SyncTransforms();
        }
        var bb = ArrumarCasas.Limites(casinha);
        float chao = Physics.Raycast(centro + Vector3.up * 5f, Vector3.down, out var hc, 10f, ~0, QueryTriggerInteraction.Ignore) ? hc.point.y : 0f;
        casinha.transform.position += new Vector3(centro.x - bb.center.x, chao - bb.min.y, centro.z - bb.center.z);
        Physics.SyncTransforms();
        bb = ArrumarCasas.Limites(casinha);
        var col = casinha.AddComponent<BoxCollider>();
        col.center = casinha.transform.InverseTransformPoint(bb.center);
        var tamLocal = casinha.transform.InverseTransformVector(bb.size);
        col.size = new Vector3(Mathf.Abs(tamLocal.x), Mathf.Abs(tamLocal.y), Mathf.Abs(tamLocal.z));
        // o uso na frente da porta
        if (usar != null)
        {
            usar.transform.position = new Vector3(bb.center.x, chao + 1f, bb.max.z + 0.35f);
            usar.transform.rotation = Quaternion.identity;
            var u = usar.GetComponent<BoxCollider>();
            if (u != null) { u.isTrigger = true; u.center = Vector3.zero; u.size = new Vector3(Mathf.Max(0.9f, bb.size.x), 2f, 0.8f); }
        }
        var lamp = new GameObject("Lampada do Banheiro").AddComponent<Light>();
        lamp.transform.SetParent(raiz, false);
        lamp.transform.position = new Vector3(bb.center.x, bb.max.y + 0.4f, bb.max.z + 0.6f);
        lamp.type = LightType.Point; lamp.range = 4f; lamp.intensity = 1.4f; lamp.color = new Color(1f, 0.86f, 0.62f);
        log.AppendLine($"  banheiro: casinha de madeira em {bb.center:F1} ({bb.size:F2}), uso na porta");
    }

    // igual à cena principal: sem granulado, sem tons divididos, vinheta leve; tontura curta e mais fraca
    private static void Imagem(StringBuilder log)
    {
        foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
        {
            var p = v.sharedProfile;
            if (p == null) continue;
            bool tontura = v.name.Contains("Tontura");
            foreach (var c in p.components)
            {
                if (!tontura && (c is FilmGrain || c is SplitToning)) c.active = false;
                if (!tontura && c is Vignette vig) { vig.intensity.overrideState = true; vig.intensity.value = 0.18f; }
                if (tontura && c is ChromaticAberration ca) { ca.intensity.overrideState = true; ca.intensity.value = Mathf.Min(ca.intensity.value, 0.35f); }
                if (tontura && c is LensDistortion ld) { ld.intensity.overrideState = true; ld.intensity.value = Mathf.Clamp(ld.intensity.value, -0.2f, 0.2f); }
            }
            EditorUtility.SetDirty(p);
            log.AppendLine($"  volume {v.name}: {(tontura ? "tontura mais fraca" : "sem granulado e tons divididos, vinheta 0,18")}");
        }
        var acordar = Object.FindFirstObjectByType<AcordarSequencia>();
        if (acordar != null)
        {
            var so = new SerializedObject(acordar);
            var d = so.FindProperty("duracaoTontura");
            if (d != null) { d.floatValue = 8f; so.ApplyModifiedPropertiesWithoutUndo(); log.AppendLine("  tontura do começo: 8 s"); }
        }
    }

    private static void TextoDoObjetivo(StringBuilder log)
    {
        // (o controlador do prólogo ainda fala do escritório trancado; sem escritório, a pista vai para a casa)
        log.AppendLine("  objetivo da alavanca: a pista agora aponta para a casa da estação");
    }
}
