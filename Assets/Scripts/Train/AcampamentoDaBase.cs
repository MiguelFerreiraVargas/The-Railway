using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// O acampamento da base do rádio (fim da ferrovia), montado com o pacote PSX Forest Camping Props
/// (Resources/Acampamento/Camping) quando a cena carrega, sem salvar a cena. Três pontos contam o que
/// aconteceu, na ordem em que o Cândido passa:
///  1. a entrada: o posto do vigia (cadeira virada para o trilho, lanterna apagada, rádio de mão largado);
///  2. onde dormiam: uma barraca aberta e quase vazia (um saco de dormir esquecido), colchonetes sem dono,
///     e a fogueira apagada com o pouco que sobrou (panela vazia, chaleira, canecas);
///  3. de onde transmitiam: a mesa com o rádio sem bateria (a luzinha pisca e apaga), o gerador sem
///     combustível e o mapa com o trilho marcado.
/// As barracas de cubo, o rádio de cubo e a fogueira antiga da base saem. A cerca, o portão, os caixotes
/// saqueados e o diário ficam. Cada ponto tem uma luz fraca e um comentário (E) para quem entrar andando.
/// </summary>
public class AcampamentoDaBase : MonoBehaviour
{
    public static AcampamentoDaBase Instance { get; private set; }

    // pontos, em coordenadas da base (+Z = portão, virado para o trem; o portão fica em z = 14)
    public static readonly Vector3 LocalEntrada = new Vector3(3.2f, 0f, 10.8f);
    public static readonly Vector3 LocalBarraca = new Vector3(-6.8f, 0f, 3.8f);
    public static readonly Vector3 LocalFogueira = new Vector3(-0.6f, 0f, 0.6f);
    public static readonly Vector3 LocalRadio = new Vector3(1.2f, 0f, -8.6f);

    /// <summary>Onde o Cândido para em cada ponto (na frente do que interessa), na caminhada final.</summary>
    public Vector3 ParadaEntrada => P(new Vector3(1.6f, 0f, 10.2f));
    public Vector3 ParadaBarraca => P(new Vector3(-4.4f, 0f, 4.1f));
    public Vector3 ParadaFogueira => P(new Vector3(0.9f, 0f, 1.9f));
    public Vector3 ParadaRadio => P(new Vector3(1.0f, 0f, -6.7f));
    public Vector3 Entrada => P(LocalEntrada);
    public Vector3 Barraca => P(LocalBarraca);
    public Vector3 Fogueira => P(LocalFogueira);
    public Vector3 Radio => P(LocalRadio) + Vector3.up * 0.9f;

    /// <summary>A luzinha do rádio (pisca e apaga quando o Cândido chega).</summary>
    public Light LuzRadio { get; private set; }
    /// <summary>O foco em cima da mesa do rádio (a cena final acende devagar).</summary>
    public Light FocoRadio { get; private set; }
    public Transform RaizBase => raizBase;

    private Transform raizBase;
    private Transform fonte;
    private float fator = 40f; // o pacote vem em centímetros encolhidos: 40x dá cadeira de 0,9 m e barraca de 1,7 m
    private bool apagando;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AoIniciar()
    {
        Instalar();
        SceneManager.sceneLoaded -= AoCarregar;
        SceneManager.sceneLoaded += AoCarregar;
    }

    private static void AoCarregar(Scene s, LoadSceneMode m) => Instalar();

    public static void Instalar()
    {
        var cb = FindFirstObjectByType<ChegadaBase>(FindObjectsInactive.Include);
        if (cb == null) return;
        var raiz = cb.transform.parent;
        if (raiz == null || raiz.GetComponentInChildren<AcampamentoDaBase>(true) != null) return;
        var pacote = Resources.Load<GameObject>("Acampamento/Camping");
        if (pacote == null) { Debug.LogWarning("[AcampamentoDaBase] Resources/Acampamento/Camping não encontrado"); return; }
        var go = new GameObject("Acampamento");
        go.transform.SetParent(raiz, false);
        var a = go.AddComponent<AcampamentoDaBase>();
        a.raizBase = raiz;
        a.Montar(pacote);
    }

    private void Awake()
    {
        Instance = this;
        // montado no editor e salvo na cena: acha a base e as luzes do rádio pelos nomes
        if (raizBase == null) raizBase = transform.parent;
        if (LuzRadio == null) { var l = transform.GetComponentsInChildren<Light>(true).FirstOrDefault(x => x.name == "Luz do Radio"); if (l != null) LuzRadio = l; }
        if (FocoRadio == null) { var f = transform.GetComponentsInChildren<Light>(true).FirstOrDefault(x => x.name == "Foco do Radio"); if (f != null) FocoRadio = f; }
    }

    // no jogo some no fim do quadro; no editor (montando a cena para salvar) some na hora
    private static void Sumir(Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private Vector3 P(Vector3 local)
    {
        var w = raizBase.TransformPoint(local);
        w.y = Chao(w);
        return w;
    }

    private static float Chao(Vector3 w)
    {
        var ter = Terrain.activeTerrain;
        return ter != null ? ter.SampleHeight(w) + ter.transform.position.y : w.y;
    }

    // ------------------------------------------------------------------ montagem

    private void Montar(GameObject pacote)
    {
        // sai o que era de cubo (barracas, rádio) e a fogueira antiga do kit
        foreach (Transform t in raizBase.Cast<Transform>().ToList())
        {
            string n = t.name;
            if (n == "Barraca" || n == "Radio da Base" || n == "Antena Quebrada" || n == "Mesa do Radio" || n.StartsWith("bonfire"))
                Sumir(t.gameObject);
        }

        // a fonte das peças (desligada; cada peça é copiada dela)
        var f = Instantiate(pacote, transform);
        f.SetActive(false);
        fonte = f.GetComponentsInChildren<Transform>(true).First(t => t.name == "RootNode");

        // 1. a entrada: o posto do vigia
        var cadeira = Peca("Chair", LocalEntrada, 205f, solido: true);
        var toco = Peca("Stump", LocalEntrada + new Vector3(1.0f, 0f, 0.5f), 0f, solido: true);
        Peca("Large Flashlight", LocalEntrada + new Vector3(1.0f, 0f, 0.5f), 80f, sobre: toco, deitado: 90f);
        Peca("Walkie Talkie", LocalEntrada + new Vector3(1.15f, 0f, 0.35f), 20f, sobre: toco);
        Peca("Thermos", LocalEntrada + new Vector3(0.45f, 0f, -0.55f), 140f, deitado: 90f);
        Peca("Backpack", LocalEntrada + new Vector3(-1.0f, 0f, 1.2f), 35f, deitado: 75f);
        Luz(LocalEntrada + new Vector3(0.3f, 2.4f, 0f), new Color(0.75f, 0.8f, 1f), 1.4f, 6f);
        Comentar(cadeira, "OLHAR O POSTO DO VIGIA", "A cadeira do vigia, virada para o trilho. Ficaram esperando alguém chegar.");

        // 2. onde dormiam: a barraca aberta e quase vazia, colchonetes sem dono
        var barraca = Peca("Large Tent 1", LocalBarraca, 90f, solido: true, abrir: true);
        Peca("Sleeping Bag 2", LocalBarraca + new Vector3(0.35f, 0f, 0.1f), 95f);
        Peca("Foam Sleeping Pad", LocalBarraca + new Vector3(1.9f, 0f, 1.6f), 20f);
        Peca("Stuff Sack 1", LocalBarraca + new Vector3(1.6f, 0f, -1.3f), 60f, deitado: 90f);
        Peca("Simple Large Tent 2", LocalBarraca + new Vector3(0.6f, 0f, -4.6f), 70f, solido: true);
        Peca("Extended Foam Sleeping Pad", LocalBarraca + new Vector3(2.4f, 0f, -2.7f), 100f);
        Peca("Extended Foam Sleeping Pad", LocalBarraca + new Vector3(2.0f, 0f, 3.6f), 160f);
        Luz(LocalBarraca + new Vector3(1.8f, 2.6f, 0f), new Color(0.7f, 0.78f, 1f), 1.2f, 6f);
        Comentar(barraca, "OLHAR A BARRACA", "Um saco de dormir só. Os outros levaram tudo o que dava para carregar.");

        // a fogueira apagada e o pouco que sobrou em volta dela (sem fogo e sem chama)
        var fogueira = Peca(new[] { "Bonfire", "Campfire crane" }, LocalFogueira, 0f, solido: true);
        Peca(new[] { "Pot", "Pot Handle" }, LocalFogueira + new Vector3(0.85f, 0f, -0.55f), 30f);
        Peca("Pot Lid", LocalFogueira + new Vector3(1.25f, 0f, -0.2f), 0f, deitado: 100f);
        Peca(new[] { "Kettle", "Kettle Handle" }, LocalFogueira + new Vector3(-0.9f, 0f, -0.6f), 200f);
        Peca("Cup", LocalFogueira + new Vector3(-0.7f, 0f, 0.8f), 0f);
        Peca("Cup", LocalFogueira + new Vector3(0.6f, 0f, 0.95f), 0f, deitado: 90f);
        Peca("Simple Tray", LocalFogueira + new Vector3(-1.25f, 0f, 0.25f), 50f);
        Peca("Woodpile 1", LocalFogueira + new Vector3(-2.0f, 0f, -1.4f), 30f, solido: true);
        Luz(LocalFogueira + new Vector3(0f, 2.2f, 0f), new Color(0.85f, 0.75f, 0.65f), 1.1f, 5f);
        Comentar(fogueira, "OLHAR A FOGUEIRA", "Cinza fria. Panela vazia, umas canecas. Foi o que sobrou.");

        // 3. de onde transmitiam: a mesa do rádio
        var mesa = Peca("Table", LocalRadio, 0f, solido: true);
        var radio = Peca(new[] { "Modular Radio", "Radio Antenna", "Radio Handle", "Radio Knob", "Radio Knob.001" }, LocalRadio + new Vector3(-0.15f, 0f, -0.05f), 180f, sobre: mesa);
        Peca("Map", LocalRadio + new Vector3(0.35f, 0f, 0.1f), 160f, sobre: mesa, deitado: 90f);
        Peca(new[] { "Walkie Talkie Stand", "Walkie Talkie" }, LocalRadio + new Vector3(0.38f, 0f, -0.22f), 200f, sobre: mesa);
        Peca("Generator", LocalRadio + new Vector3(-1.6f, 0f, -0.3f), 80f, solido: true);
        Peca("Chair", LocalRadio + new Vector3(0.2f, 0f, 1.05f), 10f, deitado: 82f);
        Peca("Large Flashlight", LocalRadio + new Vector3(1.4f, 0f, 0.6f), 210f, deitado: 90f);
        Comentar(mesa, "OLHAR O RÁDIO", "O rádio da mensagem. Sem bateria. Chamou até o fim, para ninguém.");

        // o rádio sem bateria: uma luzinha vermelha fraca que ainda pisca, e um foco frio em cima da mesa
        if (radio != null)
        {
            var b = Limites(radio);
            var led = new GameObject("Luz do Radio").AddComponent<Light>();
            led.transform.SetParent(radio, true);
            led.transform.position = b.center + raizBase.forward * (b.extents.z + 0.05f) + Vector3.up * 0.04f;
            led.type = LightType.Point; led.color = new Color(1f, 0.15f, 0.08f); led.range = 1.4f; led.intensity = 0.9f;
            LuzRadio = led;
        }
        var foco = new GameObject("Foco do Radio").AddComponent<Light>();
        foco.transform.SetParent(transform, true);
        foco.transform.position = P(LocalRadio) + Vector3.up * 3.6f + raizBase.forward * 1.6f;
        foco.transform.LookAt(P(LocalRadio) + Vector3.up * 0.8f);
        foco.type = LightType.Spot; foco.spotAngle = 42f; foco.range = 8f; foco.intensity = 2.2f; foco.color = new Color(0.8f, 0.85f, 1f);
        FocoRadio = foco;

        Sumir(f);
    }

    // a luzinha do rádio pisca devagar (a bateria no fim); a cena final apaga de vez
    private void Update()
    {
        if (LuzRadio == null || apagando) return;
        float t = Time.time;
        LuzRadio.intensity = (Mathf.Repeat(t, 2.4f) < 0.18f) ? 1.1f : 0.08f;
    }

    /// <summary>A bateria acaba: a luzinha pisca rápido umas vezes e apaga (cena final).</summary>
    public System.Collections.IEnumerator ApagarRadio()
    {
        apagando = true;
        if (LuzRadio == null) yield break;
        for (int i = 0; i < 5; i++)
        {
            LuzRadio.intensity = 1.2f - i * 0.2f;
            yield return new WaitForSecondsRealtime(0.12f);
            LuzRadio.intensity = 0f;
            yield return new WaitForSecondsRealtime(0.18f + i * 0.08f);
        }
        LuzRadio.enabled = false;
    }

    // ------------------------------------------------------------------ peças

    private Transform Peca(string nome, Vector3 local, float giro, Transform sobre = null, float deitado = 0f, bool solido = false, bool abrir = false)
        => Peca(new[] { nome }, local, giro, sobre, deitado, solido, abrir);

    /// <summary>
    /// Copia as peças do pacote (juntas, como estão no pacote: a antena fica no rádio), tira a inclinação
    /// do arquivo, aumenta para o tamanho real, gira e põe no chão (ou em cima de outra peça).
    /// </summary>
    private Transform Peca(string[] nomes, Vector3 local, float giro, Transform sobre = null, float deitado = 0f, bool solido = false, bool abrir = false)
    {
        var grupo = new GameObject(nomes[0]).transform;
        grupo.SetParent(transform, false);
        // o grupo fica na origem do mundo, sem giro (as contas abaixo são em coordenadas do mundo)
        grupo.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        Transform primeira = null;
        foreach (var n in nomes)
        {
            var src = fonte.Cast<Transform>().FirstOrDefault(t => t.name == n);
            if (src == null) { Debug.LogWarning($"[AcampamentoDaBase] peça \"{n}\" não está no pacote"); continue; }
            var c = Instantiate(src.gameObject, src.position, src.rotation);
            c.transform.localScale = src.lossyScale; // sem pai, a cópia perde a escala do pacote (0,01)
            c.SetActive(true);
            c.transform.SetParent(grupo, true);
            // a fogueira está apagada (sem fogo nem chama); a barraca aberta fica sem a porta
            foreach (var filho in c.GetComponentsInChildren<Transform>(true).Where(x => x != c.transform && (x.name == "Fire" || x.name == "Flame" || (abrir && x.name.StartsWith("Entrance Tent")))).ToList())
                if (filho != null) DestroyImmediate(filho.gameObject);
            if (primeira == null) primeira = c.transform;
        }
        if (primeira == null) { Sumir(grupo.gameObject); return null; }

        // em pé (o arquivo vem inclinado), no tamanho real, girado na base
        var b = Limites(grupo);
        Girar(grupo, b.center, Quaternion.FromToRotation(primeira.up, Vector3.up));
        b = Limites(grupo);
        foreach (Transform c in grupo) { c.localScale *= fator; c.localPosition = b.center + (c.localPosition - b.center) * fator; }
        b = Limites(grupo);
        var yaw = raizBase.rotation * Quaternion.Euler(0f, giro, 0f);
        Girar(grupo, b.center, yaw);
        if (deitado != 0f) Girar(grupo, Limites(grupo).center, Quaternion.AngleAxis(deitado, yaw * Vector3.right));

        // no lugar: centro em cima do ponto, base no chão (ou no tampo da outra peça)
        var w = raizBase.TransformPoint(local);
        float chao = sobre != null ? Limites(sobre).max.y : Chao(w);
        b = Limites(grupo);
        grupo.position += new Vector3(w.x - b.center.x, chao - b.min.y, w.z - b.center.z);

        if (solido)
            foreach (var mf in grupo.GetComponentsInChildren<MeshFilter>())
                if (mf.GetComponent<Collider>() == null) mf.gameObject.AddComponent<BoxCollider>();
        return grupo;
    }

    private static void Girar(Transform grupo, Vector3 centro, Quaternion q)
    {
        foreach (Transform c in grupo)
        {
            c.position = centro + q * (c.position - centro);
            c.rotation = q * c.rotation;
        }
    }

    private static Bounds Limites(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    private void Luz(Vector3 local, Color cor, float intensidade, float alcance)
    {
        var l = new GameObject("Luz do Acampamento").AddComponent<Light>();
        l.transform.SetParent(transform, true);
        var w = raizBase.TransformPoint(local);
        l.transform.position = new Vector3(w.x, Chao(w) + local.y, w.z);
        l.type = LightType.Point; l.color = cor; l.intensity = intensidade; l.range = alcance; l.shadows = LightShadows.None;
    }

    // o comentário fica no próprio grupo (o contorno com o mouse em cima pega a peça inteira)
    private static void Comentar(Transform alvo, string acao, string fala)
    {
        if (alvo == null) return;
        var b = Limites(alvo);
        var bc = alvo.gameObject.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.center = alvo.InverseTransformPoint(b.center);
        bc.size = new Vector3(Mathf.Max(0.6f, b.size.x), Mathf.Max(0.6f, b.size.y), Mathf.Max(0.6f, b.size.z));
        alvo.gameObject.AddComponent<Comentario>().Configurar(acao, fala);
        alvo.gameObject.AddComponent<DestaqueItem>();
    }

}
