using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Painel que aparece ao lado de um item quando o mouse passa por cima dele (em primeira pessoa,
/// quando a mira passa por cima): uma foto do item, o nome, o que ele faz (quanto cura, mata a
/// fome, dano da arma...) e o peso. A foto é tirada na hora por uma câmera escondida, uma vez por tipo de item.
/// </summary>
public class PainelDoItem : MonoBehaviour
{
    public TMP_FontAsset fonte;
    [Tooltip("Na isométrica, até que distância do Cândido o mouse mostra o item (m).")]
    public float alcanceMouse = 14f;
    [Tooltip("Em primeira pessoa, até que distância a mira mostra o item (m).")]
    public float alcanceMira = 4f;

    /// <summary>Só para testes automáticos: posição do mouse na tela no lugar do mouse de verdade.</summary>
    public static Vector2? MouseTeste;
    private readonly RaycastHit[] acertos = new RaycastHit[24];

    private CanvasGroup grupo;
    private RectTransform painel;
    private RawImage foto;
    private TMP_Text titulo, corpo;
    private ItemColetavel mostrando;
    private static readonly Dictionary<string, RenderTexture> fotos = new Dictionary<string, RenderTexture>();

    private const float Largura = 400f, Altura = 160f;

    private void Start() => Montar();

    private void LateUpdate()
    {
        if (grupo == null) return;
        var cam = Camera.main;
        bool livre = cam != null && !PauseMenu.IsPaused && !Leitura.Aberta && !LoadingScreen.IsLoading;
        var item = livre ? DebaixoDoMouse(cam) : null;
        bool ver = item != null;

        if (ver && item != mostrando) Preencher(item);
        grupo.alpha = Mathf.MoveTowards(grupo.alpha, ver ? 1f : 0f, Time.unscaledDeltaTime * 7f);
        if (grupo.alpha <= 0f) { mostrando = null; return; }
        if (mostrando != null && cam != null) Posicionar(mostrando, cam);
    }

    // O item que o mouse (isométrica) ou a mira (primeira pessoa) está apontando; parede ou chão na frente esconde.
    private ItemColetavel DebaixoDoMouse(Camera cam)
    {
        var modo = ModoCamera.Instance;
        bool iso = modo != null && modo.Isometrico;
        Ray ray;
        if (iso)
        {
            Vector2 m = MouseTeste ?? (UnityEngine.InputSystem.Mouse.current != null ? UnityEngine.InputSystem.Mouse.current.position.ReadValue() : new Vector2(-1f, -1f));
            if (m.x < 0f || m.y < 0f || m.x > Screen.width || m.y > Screen.height) return null;
            ray = cam.ScreenPointToRay(m);
            if (modo != null) return PlayerInteractor.Apontado(ray, modo.transform, alcanceMouse, out _) as ItemColetavel;
        }
        else ray = new Ray(cam.transform.position, cam.transform.forward);

        int n = Physics.RaycastNonAlloc(ray, acertos, 200f, ~0, QueryTriggerInteraction.Collide);
        System.Array.Sort(acertos, 0, n, Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance)));
        Transform jogador = modo != null ? modo.transform : null;
        for (int i = 0; i < n; i++)
        {
            var col = acertos[i].collider;
            if (col == null || (jogador != null && col.transform.IsChildOf(jogador))) continue;
            var it = col.GetComponentInParent<ItemColetavel>();
            if (it != null && it.isActiveAndEnabled && it.Disponivel)
            {
                if (iso && jogador != null && Vector3.Distance(jogador.position, it.transform.position) > alcanceMouse) return null;
                if (!iso && acertos[i].distance > alcanceMira) return null;
                return it;
            }
            if (!col.isTrigger) return null; // chão, parede ou móvel na frente
        }
        return null;
    }

    // ------------------------------------------------------------------ conteúdo

    private void Preencher(ItemColetavel item)
    {
        mostrando = item;
        var info = Itens.Get(item.ItemId);
        int qtd = Mathf.Max(1, item.Quantidade);
        titulo.text = info.nome + (qtd > 1 ? $" <color=#BBBBBB>x{qtd}</color>" : "");
        corpo.text = Detalhes(item.ItemId, qtd, info);
        foto.texture = Foto(item);
    }

    private static string Detalhes(string id, int qtd, Itens.Info info)
    {
        var sb = new StringBuilder();
        var stats = PlayerStats.Instance;
        var c = stats != null ? stats.GetConsumivel(id) : null;
        if (c == null && id == "carne_crua") // mesmos números da mochila
            c = new PlayerStats.ItemConsumivel { itemId = id, fome = 30f, vida = -8f, sanidade = -3f };

        if (c != null)
        {
            Efeito(sb, "Vida", c.vida);
            Efeito(sb, "Fome", c.fome);
            Efeito(sb, "Sede", c.sede);
            Efeito(sb, "Estamina", c.stamina);
            Efeito(sb, "Sanidade", c.sanidade);
            Efeito(sb, "Higiene", c.higiene);
            if (id == "carne_crua") sb.AppendLine("<color=#E06060>Crua faz mal. Asse no fogo.</color>");
        }
        else if (info.tipo == Itens.Tipo.Arma)
        {
            var f = ArmasDoJogador.Ficha(id);
            sb.AppendLine($"Dano <color=#FFB040>{f.dano:0}</color>");
            sb.AppendLine(f.tiro ? $"Alcance {f.alcance:0} m - usa munição" : $"Alcance {f.alcance:0.0} m");
        }
        else if (id == "carne_queimada") sb.AppendLine("<color=#E06060>Não dá pra comer.</color>");
        else if (!string.IsNullOrEmpty(info.descricao)) sb.AppendLine(info.descricao);

        float peso = info.peso * qtd;
        if (peso > 0f) sb.Append($"<size=80%><color=#9A9A9A>Peso {peso:0.##} kg</color></size>");
        return sb.ToString().TrimEnd();
    }

    private static void Efeito(StringBuilder sb, string nome, float valor)
    {
        if (Mathf.Abs(valor) < 0.01f) return;
        string cor = valor > 0f ? "#7CD67C" : "#E06060";
        sb.AppendLine($"{nome} <color={cor}>{(valor > 0f ? "+" : "-")}{Mathf.Abs(valor):0}</color>");
    }

    // ------------------------------------------------------------------ posição

    // ao lado do item na tela (direita; se não couber, esquerda)
    private void Posicionar(ItemColetavel item, Camera cam)
    {
        var rs = item.GetComponentsInChildren<Renderer>();
        Vector3 alvo = item.transform.position;
        if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); alvo = b.center + Vector3.up * b.extents.y; }
        Vector3 tela = cam.WorldToScreenPoint(alvo);
        if (tela.z < 0f) return;

        var canvas = painel.GetComponentInParent<Canvas>();
        float esc = canvas != null ? canvas.scaleFactor : 1f;
        float w = Largura * esc, h = Altura * esc, folga = 40f * esc;
        float x = tela.x + folga;
        if (x + w > Screen.width - 10f) x = tela.x - folga - w;
        float y = Mathf.Clamp(tela.y + 20f * esc, h * 0.5f + 10f, Screen.height - h * 0.5f - 10f);
        x = Mathf.Clamp(x, 10f, Screen.width - w - 10f);
        painel.position = new Vector3(x, y, 0f);
    }

    // ------------------------------------------------------------------ foto do item

    private static int camadaFoto = -1;

    private static RenderTexture Foto(ItemColetavel item)
    {
        if (fotos.TryGetValue(item.ItemId, out var rt) && rt != null && rt.IsCreated()) return rt;
        if (camadaFoto < 0)
        {
            camadaFoto = 31;
            for (int i = 31; i >= 8; i--) if (string.IsNullOrEmpty(LayerMask.LayerToName(i))) { camadaFoto = i; break; }
        }

        rt = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32) { name = "Foto " + item.ItemId, antiAliasing = 2 };
        rt.Create();

        // cópia só das malhas (sem o contorno nem os scripts), longe do mundo
        var raiz = new GameObject("Foto do Item");
        raiz.transform.position = new Vector3(0f, -900f, 0f);
        Vector3 desloc = raiz.transform.position - item.transform.position;
        foreach (var mf in item.GetComponentsInChildren<MeshFilter>())
        {
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || !mr.enabled || mf.sharedMesh == null) continue;
            var p = new GameObject(mf.name) { layer = camadaFoto };
            p.transform.SetParent(raiz.transform, true);
            p.transform.SetPositionAndRotation(mf.transform.position + desloc, mf.transform.rotation);
            p.transform.localScale = mf.transform.lossyScale;
            p.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            var r = p.AddComponent<MeshRenderer>();
            r.sharedMaterials = mr.sharedMaterials.Where(m => m != null && !m.shader.name.Contains("Outline")).ToArray();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        var rends = raiz.GetComponentsInChildren<Renderer>();
        if (rends.Length > 0)
        {
            var b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds);
            float raio = Mathf.Max(0.05f, b.extents.magnitude);

            var camGo = new GameObject("Camera da Foto");
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.cullingMask = 1 << camadaFoto;
            cam.fieldOfView = 30f;
            float dist = raio / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
            Vector3 olhar = new Vector3(0.55f, 0.75f, -0.8f).normalized;
            camGo.transform.position = b.center + olhar * dist;
            camGo.transform.LookAt(b.center);
            cam.nearClipPlane = Mathf.Max(0.01f, dist - raio * 2f);
            cam.farClipPlane = dist + raio * 2f;
            cam.targetTexture = rt;

            var luz = new GameObject("Luz da Foto").AddComponent<Light>();
            luz.type = LightType.Point;
            luz.range = dist * 3f;
            luz.intensity = 2.5f;
            luz.color = new Color(1f, 0.95f, 0.85f);
            luz.transform.position = camGo.transform.position + camGo.transform.up * raio;

            cam.Render();
            cam.targetTexture = null;
            Destroy(luz.gameObject);
            Destroy(camGo);
        }
        Destroy(raiz);
        fotos[item.ItemId] = rt;
        return rt;
    }

    // ------------------------------------------------------------------ montagem do painel

    private void Montar()
    {
        var cgo = new GameObject("Painel do Item", typeof(Canvas), typeof(CanvasScaler));
        var canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        var scaler = cgo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var fundo = new GameObject("Fundo", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        painel = (RectTransform)fundo.transform;
        painel.SetParent(cgo.transform, false);
        painel.anchorMin = painel.anchorMax = Vector2.zero;
        painel.pivot = new Vector2(0f, 0.5f);
        painel.sizeDelta = new Vector2(Largura, Altura);
        fundo.GetComponent<Image>().color = new Color(0.05f, 0.05f, 0.06f, 0.88f);
        fundo.GetComponent<Image>().raycastTarget = false;
        grupo = fundo.GetComponent<CanvasGroup>();
        grupo.alpha = 0f; grupo.blocksRaycasts = false; grupo.interactable = false;

        // faixa de cima, cor do [E]
        var faixa = Retangulo("Faixa", painel, new Color(1f, 0.69f, 0.25f, 0.9f));
        faixa.anchorMin = new Vector2(0f, 1f); faixa.anchorMax = new Vector2(1f, 1f);
        faixa.pivot = new Vector2(0.5f, 1f); faixa.sizeDelta = new Vector2(0f, 3f); faixa.anchoredPosition = Vector2.zero;

        // quadro da foto
        var quadro = Retangulo("Quadro", painel, new Color(1f, 1f, 1f, 0.06f));
        quadro.anchorMin = quadro.anchorMax = new Vector2(0f, 0.5f);
        quadro.pivot = new Vector2(0f, 0.5f);
        quadro.sizeDelta = new Vector2(130f, 130f); quadro.anchoredPosition = new Vector2(14f, -1f);
        var fgo = new GameObject("Foto", typeof(RectTransform), typeof(RawImage));
        var frt = (RectTransform)fgo.transform;
        frt.SetParent(quadro, false);
        frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = frt.offsetMax = Vector2.zero;
        foto = fgo.GetComponent<RawImage>();
        foto.raycastTarget = false;

        titulo = Texto("Nome", 28f, FontStyles.Bold, new Vector2(158f, -12f), new Vector2(-14f, 36f));
        titulo.enableAutoSizing = true; titulo.fontSizeMin = 16f; titulo.fontSizeMax = 28f; // nome comprido diminui em vez de cortar
        titulo.textWrappingMode = TextWrappingModes.NoWrap;
        corpo = Texto("Detalhes", 21f, FontStyles.Normal, new Vector2(158f, -50f), new Vector2(-14f, 100f));
        corpo.lineSpacing = -4f;
    }

    private static RectTransform Retangulo(string nome, Transform pai, Color cor)
    {
        var go = new GameObject(nome, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(pai, false);
        var img = go.GetComponent<Image>();
        img.color = cor; img.raycastTarget = false;
        return rt;
    }

    private TMP_Text Texto(string nome, float tamanho, FontStyles estilo, Vector2 pos, Vector2 tam)
    {
        var go = new GameObject(nome, typeof(RectTransform), typeof(TextMeshProUGUI));
        var rt = (RectTransform)go.transform;
        rt.SetParent(painel, false);
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(tam.x - pos.x, tam.y);
        var t = go.GetComponent<TextMeshProUGUI>();
        if (fonte != null) t.font = fonte;
        t.fontSize = tamanho; t.fontStyle = estilo;
        t.color = new Color(0.95f, 0.93f, 0.88f);
        t.alignment = TextAlignmentOptions.TopLeft;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.raycastTarget = false;
        t.richText = true;
        return t;
    }
}
