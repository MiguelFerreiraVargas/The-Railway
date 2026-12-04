using UnityEngine;

/// <summary>
/// Anima por código o esqueleto do corpo do Cândido (Retro PSX Character, ver TrocaDoCorpo): parado respirando,
/// caminhada e corrida, conforme a velocidade com que o jogador se move.
/// Os movimentos são contidos (passos curtos, joelho e braço com atraso, quadril e ombros
/// girando ao contrário) para não parecer um robô. Com uma arma na mão, o braço direito
/// faz o gesto de sacar (vai até a cintura e volta para a frente) e segura a arma.
/// Não precisa de Animator nem de clipes; funciona com o rig "pelvis/thigh/shin/upper_arm...".
/// </summary>
public class CorpoAnimado : MonoBehaviour
{
    [Tooltip("De onde vem a velocidade (o jogador). Vazio = o pai deste objeto.")]
    public Transform raiz;
    public float velocidadeAndar = 4f;
    public float velocidadeCorrer = 6f;
    [Tooltip("Metros por ciclo completo (dois passos) andando e correndo.")]
    public float passadaAndar = 1.7f, passadaCorrer = 2.8f;

    [Header("Amplitudes (graus)")]
    public float coxaAndar = 20f, coxaCorrer = 30f;
    public float joelhoAndar = 24f, joelhoCorrer = 48f;
    public float bracoAndar = 12f, bracoCorrer = 24f;
    public float cotoveloParado = 10f, cotoveloCorrer = 38f;
    public float inclinarCorrer = 5f;

    [Header("Arma na mão")]
    [Tooltip("Segundos do gesto de sacar (mão vai à cintura e volta para a frente).")]
    public float tempoSacar = 0.38f;
    [Tooltip("Momento do gesto em que a arma aparece na mão.")]
    public float momentoPegar = 0.14f;

    /// <summary>Ligado por ArmasDoJogador quando há arma na mão e o corpo aparece (isométrica).</summary>
    public bool Segurando { get; set; }
    /// <summary>A arma só aparece depois que a mão "pega" ela no gesto de sacar.</summary>
    public bool ArmaVisivel => Segurando && TempoDesdeSacar >= momentoPegar;
    public float TempoDesdeSacar => Time.time - inicioSacar;
    public Transform MaoDireita { get; private set; }

    private Transform pelvis, spine, chest, head, coxaE, coxaD, canelaE, canelaD, peE, peD, bracoE, bracoD, antebracoE, antebracoD;
    private Transform dedosD, polegarD1, polegarD2, dedosE, polegarE1, polegarE2;
    [Tooltip("Para que lado os dedos fecham (depende do rig).")]
    public float sinalDedos = 1f;

    /// <summary>Cena final: 0 = de pé, 1 = de joelhos, curvado, com as mãos no rosto.</summary>
    public float Ajoelhar { get; set; }
    /// <summary>Cena final: soluços (os ombros tremem) enquanto está de joelhos (0 a 1).</summary>
    public float Chorar { get; set; }
    /// <summary>Cena final: o grito (cabeça para trás, braços abertos para baixo), 0 a 1.</summary>
    public float Gritar { get; set; }
    private float canela = 0.45f;

    /// <summary>O corpo do jogador (para as ações pedirem um gesto: pegar, vasculhar, abrir porta, comer...).</summary>
    public static CorpoAnimado DoJogador { get; private set; }

    public enum Gestos { Nenhum, Pegar, Vasculhar, Abrir, Comer, Beber }
    private Gestos gestoAcao;
    private float inicioGesto = -99f, duracaoGesto;
    private Vector3 alvoGesto;
    private bool gestoBaixo;

    /// <summary>
    /// Faz um gesto curto: pegar (abaixa se a coisa está no chão), vasculhar, abrir porta, comer, beber.
    /// Com um alvo, o Cândido vira para ele.
    /// </summary>
    public void Gesto(Gestos tipo, Vector3? alvo = null)
    {
        gestoAcao = tipo;
        inicioGesto = Time.time;
        duracaoGesto = tipo == Gestos.Vasculhar ? 1.1f : tipo == Gestos.Comer || tipo == Gestos.Beber ? 1.3f : tipo == Gestos.Abrir ? 0.55f : 0.75f;
        alvoGesto = alvo ?? (raiz.position + raiz.forward);
        gestoBaixo = alvo.HasValue && alvo.Value.y - raiz.position.y < 0.55f;
        if (alvo.HasValue)
        {
            var d = Vector3.ProjectOnPlane(alvo.Value - raiz.position, Vector3.up);
            if (d.sqrMagnitude > 0.04f) raiz.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }
    }

    /// <summary>Prólogo, acordando: 0 = deitado de costas, ~0,38 sentado, ~0,72 agachado, 1 = de pé (normal).</summary>
    public float Levantar { get; set; } = 1f;
    /// <summary>Mão esquerda na testa (dor de cabeça), 0 a 1.</summary>
    public float MaoNaCabeca { get; set; }
    /// <summary>Tontura: o tronco e a cabeça balançam devagar, meio caídos (0 a 1).</summary>
    public float Tonto { get; set; }

    // medidas do corpo em pé (no espaço do pai, chão em y = 0)
    private Vector3 quadril0;
    private float coxaComp, canelaComp, tornozelo0, peFrente0, peEx0, peDx0;
    private Quaternion rotModelo;

    /// <summary>Arma na mão ("" = nenhuma): muda a pose de carregar.</summary>
    public string Arma { get; set; } = "";
    public Transform MaoEsquerda { get; private set; }
    /// <summary>Onde o cabo passa: no meio da palma (entre o punho e a base dos dedos).</summary>
    public Vector3 PegaDireita => MaoDireita == null ? Vector3.zero
        : dedosD != null ? Vector3.Lerp(MaoDireita.position, dedosD.position, 0.7f)
        // rig sem dedos (Retro PSX Character): o osso da mão começa no punho; a palma fica uns 7 cm adiante
        : antebracoD != null ? MaoDireita.position + (MaoDireita.position - antebracoD.position).normalized * 0.07f
        : MaoDireita.position;
    private Transform[] ossos;
    private Quaternion[] bind;
    private Vector3 posModelo;
    private Vector3 ultimaPos;
    private float fase, mistura, corrida, vel, segurar;
    private float ultimoYaw, virada, velAntes, arranque;
    private float inicioSacar = -99f;
    private CharacterController cc;
    private TrainInteraction[] trens = new TrainInteraction[0];

    /// <summary>Começa o gesto de sacar (chamado quando a arma da mão muda).</summary>
    public void Sacar() => inicioSacar = Time.time;

    public Transform AntebracoDireito => antebracoD;
    private float inicioGolpe = -99f;
    private string tipoGolpe = "";

    /// <summary>Golpe com a arma da mão ("" = soco, "faca", "machado", "rifle" = tranco do tiro).</summary>
    public void Golpe(string arma) { inicioGolpe = Time.time; tipoGolpe = arma ?? ""; }

    private void Awake()
    {
        if (raiz == null) raiz = transform.parent != null ? transform.parent : transform;
        if (raiz.CompareTag("Player")) DoJogador = this;
        // nomes do rig do Cândido (Retro PSX Character / male_casual) ou do Mixamo (personagens PSX)
        pelvis = Osso("pelvis", "Hips"); spine = Osso("spine", "Spine"); chest = OssoOpcional("chest", "Spine2"); head = Osso("head", "Head");
        // rig com uma vértebra só (Retro PSX Character): o peito curva junto com ela
        if (chest == null) chest = spine;
        coxaE = Osso("thigh_left", "LeftUpLeg"); coxaD = Osso("thigh_right", "RightUpLeg");
        canelaE = Osso("shin.L", "LeftLeg"); canelaD = Osso("shin.R", "RightLeg");
        peE = Osso("foot_left", "LeftFoot"); peD = Osso("foot_right", "RightFoot");
        bracoE = Osso("upper_arm_left", "LeftArm"); bracoD = Osso("upper_arm_right", "RightArm");
        antebracoE = Osso("forearm_left", "LeftForeArm"); antebracoD = Osso("forearm_right", "RightForeArm");
        MaoDireita = Osso("hand_right", "RightHand");
        MaoEsquerda = Osso("hand_left", "LeftHand");
        dedosD = OssoOpcional("f_middle.01.R", "RightHandMiddle1"); polegarD1 = OssoOpcional("thumb.01.R", "RightHandThumb1"); polegarD2 = OssoOpcional("thumb.02.R", "RightHandThumb2");
        dedosE = OssoOpcional("f_middle.01.L", "LeftHandMiddle1"); polegarE1 = OssoOpcional("thumb.01.L", "LeftHandThumb1"); polegarE2 = OssoOpcional("thumb.02.L", "LeftHandThumb2");
        ossos = new[] { pelvis, spine, chest, head, coxaE, coxaD, canelaE, canelaD, peE, peD, bracoE, bracoD, antebracoE, antebracoD, MaoEsquerda, dedosD, polegarD1, polegarD2, dedosE, polegarE1, polegarE2 };
        bind = new Quaternion[ossos.Length];
        for (int i = 0; i < ossos.Length; i++) if (ossos[i] != null) bind[i] = ossos[i].localRotation;
        posModelo = transform.localPosition;
        rotModelo = transform.localRotation;
        var pai = transform.parent;
        if (pai != null && coxaE != null && coxaD != null && canelaE != null && peE != null && peD != null)
        {
            quadril0 = pai.InverseTransformPoint((coxaE.position + coxaD.position) * 0.5f);
            coxaComp = Vector3.Distance(coxaE.position, canelaE.position);
            canelaComp = Vector3.Distance(canelaE.position, peE.position);
            Vector3 pe = pai.InverseTransformPoint(peE.position), pd = pai.InverseTransformPoint(peD.position);
            tornozelo0 = (pe.y + pd.y) * 0.5f;
            peFrente0 = (pe.z + pd.z) * 0.5f - quadril0.z;
            peEx0 = pe.x; peDx0 = pd.x;
        }
        // modelos em pose de T (Mixamo): quanto girar cada braço para ele ficar caído ao lado do corpo
        quedaE = Queda(bracoE, antebracoE, 1f);
        quedaD = Queda(bracoD, antebracoD, -1f);
        ultimaPos = raiz.position;
        ultimoYaw = raiz.eulerAngles.y;
        if (canelaE != null && peE != null) canela = Vector3.Distance(canelaE.position, peE.position);
        cc = raiz.GetComponent<CharacterController>();
        trens = FindObjectsByType<TrainInteraction>(FindObjectsSortMode.None);

        // O Animator importado do .fbx não tem clipes; desligado para não brigar com os ossos
        var anim = GetComponent<Animator>();
        if (anim != null) anim.enabled = false;
    }

    private Transform OssoOpcional(params string[] nomes)
    {
        var todos = GetComponentsInChildren<Transform>(true);
        foreach (var nome in nomes)
            foreach (var t in todos)
                if (t.name == nome || t.name.EndsWith(":" + nome)) return t;
        return null;
    }

    private Transform Osso(params string[] nomes)
    {
        var todos = GetComponentsInChildren<Transform>(true);
        foreach (var nome in nomes)
            foreach (var t in todos)
                if (t.name == nome || t.name.EndsWith(":" + nome)) return t;
        Debug.LogWarning($"[CorpoAnimado] osso \"{nomes[0]}\" não encontrado em {name}");
        return null;
    }

    private float quedaE, quedaD;

    // ângulo (em volta da frente do corpo) para o braço apontar para baixo, com uma folga para fora;
    // braço que já está caído (o do Cândido) não mexe
    private float Queda(Transform braco, Transform antebraco, float lado)
    {
        if (braco == null || antebraco == null || raiz == null) return 0f;
        Vector3 dir = Vector3.ProjectOnPlane(antebraco.position - braco.position, raiz.forward);
        if (dir.sqrMagnitude < 1e-6f) return 0f;
        float a = Vector3.SignedAngle(dir, Vector3.down, raiz.forward);
        if (Mathf.Abs(a) < 30f) return 0f;
        return a - 10f * Mathf.Sign(a); // para 10° antes: o braço fica um pouco afastado do corpo
    }

    private static float Suave(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // velocidade de andar: a do CharacterController (sentado no trem, a posição muda mas ele não anda)
        Vector3 d = raiz.position - ultimaPos; d.y = 0f;
        ultimaPos = raiz.position;
        float v;
        bool sentado = false;
        bool descendo = false;
        foreach (var t in trens) if (t != null) { if (t.IsInsideTrain) sentado = true; if (t.Descendo || t.Subindo) descendo = true; }
        if (sentado) { v = 0f; d = Vector3.zero; }
        else if (descendo) v = Mathf.Min(d.magnitude / dt, velocidadeAndar); // descendo do trem: pela posição
        else if (cc != null && cc.enabled)
        {
            var vc = cc.velocity; vc.y = 0f;
            v = vc.magnitude;
            d = vc * dt;
        }
        // sem CharacterController, ou com ele desligado (a caminhada da cena final é levada por código): pela posição
        else v = d.magnitude / dt;
        if (v > 20f) v = 0f; // teleporte
        vel = Mathf.Lerp(vel, v, 1f - Mathf.Exp(-8f * dt));

        // entra e sai do passo e da corrida aos poucos
        float alvoMistura = Mathf.Clamp01(vel / (velocidadeAndar * 0.5f));
        float alvoCorrida = Mathf.Clamp01((vel - velocidadeAndar) / Mathf.Max(0.1f, velocidadeCorrer - velocidadeAndar));
        mistura = Mathf.MoveTowards(mistura, alvoMistura, dt * 4.5f);
        corrida = Mathf.MoveTowards(corrida, alvoCorrida, dt * 3.5f);
        // virada (graus/s) e aceleração, suavizadas: o corpo inclina para dentro da curva e para a frente ao arrancar
        float yaw = raiz.eulerAngles.y;
        float giroAgora = Mathf.DeltaAngle(ultimoYaw, yaw) / dt;
        ultimoYaw = yaw;
        if (Mathf.Abs(giroAgora) > 900f) giroAgora = 0f; // teleporte / virada de câmera
        virada = Mathf.Lerp(virada, giroAgora, 1f - Mathf.Exp(-6f * dt));
        float acel = (vel - velAntes) / dt;
        velAntes = vel;
        arranque = Mathf.Lerp(arranque, Mathf.Clamp(acel, -12f, 12f), 1f - Mathf.Exp(-5f * dt));
        float m = Suave(mistura), r = Suave(corrida);

        float passada = Mathf.Lerp(passadaAndar, passadaCorrer, r);
        fase += d.magnitude / passada * Mathf.PI * 2f;
        fase = Mathf.Repeat(fase, Mathf.PI * 2f);

        for (int i = 0; i < ossos.Length; i++) if (ossos[i] != null) ossos[i].localRotation = bind[i];
        float aj0 = Ajoelhar;

        // Acordando (prólogo): o corpo inteiro gira em volta do quadril (deitado -> sentado) e o quadril
        // sobe do chão até a altura de pé; as pernas são plantadas no chão por IK no fim do quadro
        bool acordando = Levantar < 0.999f && transform.parent != null && coxaComp > 0f;
        float k1 = 1f, k2 = 1f, k3 = 1f;
        Vector3 basePos = posModelo;
        if (acordando)
        {
            float u = Mathf.Clamp01(Levantar);
            k1 = Suave(Mathf.InverseLerp(0.12f, 0.38f, u)); // senta
            k2 = Suave(Mathf.InverseLerp(0.48f, 0.72f, u)); // agacha
            k3 = Suave(Mathf.InverseLerp(0.72f, 1f, u));    // fica de pé
            float giro = -90f * (1f - k1);
            float h = Mathf.Lerp(Mathf.Lerp(alturaSentado + 0.1f * (1f - k1), Mathf.Max(0.42f, quadril0.y * 0.5f), k2), quadril0.y, k3);
            // o quadril anda para a frente até ficar em cima dos pés (que não escorregam do sentado em diante)
            float perna = coxaComp + canelaComp;
            float z = Mathf.Lerp(Mathf.Lerp(peFrente0 - 0.62f * perna, peFrente0 - 0.16f, k2), 0f, k3);
            var R = Quaternion.AngleAxis(giro, Vector3.right);
            var pivo = new Vector3(quadril0.x, h, quadril0.z + z);
            transform.localRotation = R * rotModelo;
            basePos = pivo + R * (posModelo - quadril0);
        }
        else if (transform.localRotation != rotModelo) transform.localRotation = rotModelo;

        Vector3 dir = raiz.right, frente = raiz.forward;
        Girar(bracoE, frente, quedaE);
        Girar(bracoD, frente, quedaD);
        float s = Mathf.Sin(fase), c = Mathf.Cos(fase);
        float sb = Mathf.Sin(fase - 0.35f); // os braços vêm um pouco atrás das pernas
        float coxa = Mathf.Lerp(coxaAndar, coxaCorrer, r) * m;
        float joelho = Mathf.Lerp(joelhoAndar, joelhoCorrer, r) * m;
        float braco = Mathf.Lerp(bracoAndar, bracoCorrer, r) * m;
        float cotovelo = cotoveloParado + cotoveloCorrer * r * m;

        // Pernas: ângulo negativo em volta do "direita" leva a perna para a frente.
        // O joelho dobra numa curva suave (sem o "estalo" do seno cortado).
        Girar(coxaE, dir, -coxa * s);
        Girar(coxaD, dir, coxa * s);
        Girar(canelaE, dir, joelho * Suave(Mathf.Max(0f, c)) + 3f * m);
        Girar(canelaD, dir, joelho * Suave(Mathf.Max(0f, -c)) + 3f * m);
        Girar(peE, dir, -6f * m * Suave(Mathf.Max(0f, -s)));
        Girar(peD, dir, -6f * m * Suave(Mathf.Max(0f, s)));

        // Arma: o braço direito vai à cintura (para trás) e volta para a frente segurando
        float ts = TempoDesdeSacar;
        float gesto = Segurando && ts < tempoSacar ? Mathf.Sin(Mathf.Clamp01(ts / tempoSacar) * Mathf.PI) : 0f;
        float alvoSegurar = Segurando ? Suave((ts - momentoPegar) / Mathf.Max(0.05f, tempoSacar - momentoPegar)) : 0f;
        segurar = Segurando ? alvoSegurar : Mathf.MoveTowards(segurar, 0f, dt * 5f);

        // Braços balançam ao contrário da perna do mesmo lado (o direito quase parado segurando a arma).
        // Cada arma tem um jeito de carregar: faca baixa na frente, machado caído ao lado, rifle na cintura
        // com as duas mãos (a esquerda vai ao cano por IK, ver MaoEsquerdaEm)
        float pegaBraco = Arma == "faca" ? -22f : Arma == "machado" ? -4f : Arma == "rifle" ? -8f : -26f;
        float pegaAnte = Arma == "faca" ? -42f : Arma == "machado" ? -34f : Arma == "rifle" ? -62f : -48f;
        float rifle = Arma == "rifle" ? segurar : 0f;
        Girar(bracoE, dir, braco * sb * (1f - rifle) - 38f * rifle);
        Girar(bracoD, dir, -braco * sb * (1f - 0.75f * segurar) + 28f * gesto + pegaBraco * segurar);
        Girar(antebracoE, dir, -cotovelo - 6f * m * Suave(Mathf.Max(0f, -sb)) - 60f * rifle);
        Girar(antebracoD, dir, -cotovelo - 6f * m * Suave(Mathf.Max(0f, sb)) * (1f - segurar) - 18f * gesto + pegaAnte * segurar);
        // a mão com a arma vem para a frente do corpo (não aberta para o lado)
        Girar(antebracoD, Vector3.up, -(Arma == "rifle" ? 30f : 22f) * segurar);

        // Golpe: o machado ergue e desce, a faca e o soco vão para a frente, o rifle dá um tranco
        float tg = Time.time - inicioGolpe;
        if (tg >= 0f && tg < 0.55f)
        {
            float volta = Suave((tg - 0.22f) / 0.3f);
            if (tipoGolpe == "machado")
            {
                float sobe = Suave(tg / 0.14f) * (1f - Suave((tg - 0.14f) / 0.08f));
                float desce = Suave((tg - 0.14f) / 0.08f) * (1f - volta);
                Girar(bracoD, dir, -95f * sobe - 35f * desce);
                Girar(antebracoD, dir, -50f * sobe + 30f * desce);
                Girar(spine, dir, 5f * sobe - 10f * desce);
                Girar(spine, Vector3.up, -12f * sobe + 10f * desce);
            }
            else if (tipoGolpe == "rifle")
            {
                float tranco = Mathf.Exp(-tg * 14f);
                Girar(bracoD, dir, 10f * tranco);
                Girar(spine, dir, 5f * tranco);
            }
            else
            {
                float est = Suave(tg / 0.09f) * (1f - Suave((tg - 0.15f) / 0.25f));
                bool soco = tipoGolpe == "";
                Girar(bracoD, dir, (soco ? -75f : -55f) * est);
                Girar(antebracoD, dir, (soco ? -15f : 40f) * est);
                Girar(spine, Vector3.up, 10f * est);
            }
        }

        // Curva e arranque: inclina para dentro da curva (mais correndo) e um pouco para a frente ao acelerar
        float curvaInclina = Mathf.Clamp(-virada * 0.025f, -9f, 9f) * Mathf.Lerp(0.4f, 1f, r) * m;
        Girar(spine, frente, curvaInclina);
        Girar(head, frente, -curvaInclina * 0.6f);
        Girar(spine, dir, Mathf.Clamp(arranque * 0.9f, -6f, 6f) * m);

        // Parado: o peso passa devagar de uma perna para a outra e a cabeça olha em volta
        float parado = (1f - m) * k3;
        if (parado > 0.01f && aj0 < 0.01f)
        {
            float peso = Mathf.Sin(Time.time * 0.55f);
            Girar(pelvis, frente, 1.6f * peso * parado);
            Girar(spine, frente, -1.2f * peso * parado);
            Girar(head, Vector3.up, 9f * Mathf.Sin(Time.time * 0.23f) * Mathf.Sin(Time.time * 0.11f) * parado);
            Girar(coxaE, frente, -1.2f * peso * parado); Girar(coxaD, frente, -1.2f * peso * parado);
        }

        // Tronco: quadril e ombros giram ao contrário, inclina pouco correndo, respira parado
        float respira = Mathf.Sin(Time.time * 1.5f) * (1f - m);
        Girar(pelvis, Vector3.up, -4f * s * m);
        Girar(pelvis, frente, 2f * s * m);
        Girar(spine, dir, inclinarCorrer * r * m);
        Girar(spine, Vector3.up, 3f * s * m - 7f * gesto);
        Girar(chest, dir, -1f * respira);
        // a cabeça compensa o tronco: olha para a frente sem balançar
        Girar(head, Vector3.up, -2f * s * m + 4f * gesto);
        Girar(head, dir, -inclinarCorrer * 0.6f * r * m);

        // Cena final: de joelhos, curvado, mãos no rosto, soluçando; no grito, cabeça para trás e braços abertos
        float aj = Suave(Ajoelhar), gr = Suave(Gritar) * aj;
        if (aj > 0.001f)
        {
            float soluco = Chorar * (1f - gr) * Mathf.Max(0f, Mathf.Sin(Time.time * 7.5f)) * (0.6f + 0.4f * Mathf.Sin(Time.time * 1.3f));
            Girar(coxaE, dir, -8f * aj); Girar(coxaD, dir, -14f * aj);
            Girar(canelaE, dir, 86f * aj); Girar(canelaD, dir, 88f * aj);
            Girar(peE, dir, 35f * aj); Girar(peD, dir, 35f * aj);
            float curva = 1f - gr;
            Girar(spine, dir, (32f * curva - 10f * gr) * aj + 4f * soluco);
            Girar(chest, dir, (16f * curva - 8f * gr) * aj + 3f * soluco);
            Girar(head, dir, (26f * curva - 42f * gr) * aj);
            // mãos no rosto (chorando) -> braços abertos para baixo (grito)
            Girar(bracoE, dir, -30f * aj * curva + 4f * soluco);
            Girar(bracoD, dir, -30f * aj * curva + 4f * soluco);
            Girar(antebracoE, dir, -118f * aj * curva);
            Girar(antebracoD, dir, -118f * aj * curva);
            // as mãos vêm para o meio, no rosto (o rig novo tem os braços um pouco abertos)
            Girar(bracoE, frente, -24f * aj * curva); Girar(bracoD, frente, 24f * aj * curva);
            Girar(bracoE, frente, -40f * gr); Girar(bracoD, frente, 40f * gr);
            Girar(antebracoE, dir, -12f * gr); Girar(antebracoD, dir, -12f * gr);
        }

        if (acordando)
        {
            // tronco: curvado sentado, mais ainda agachado (empurrando o joelho), reto de pé
            float curva = Mathf.Lerp(Mathf.Lerp(18f * k1, 36f, k2), 0f, k3);
            Girar(spine, dir, curva * 0.7f);
            Girar(chest, dir, curva * 0.3f);
            Girar(head, dir, Mathf.Lerp(Mathf.Lerp(12f * k1, 6f, k2), 0f, k3));
            // deitado, a cabeça fica caída para o lado
            Girar(head, transform.TransformDirection(Quaternion.Inverse(rotModelo) * Vector3.up), 28f * (1f - k1));
            // mão direita: apoiada no chão atrás (sentado) -> no joelho (agachado) -> solta
            float apoio = k1 * (1f - k2), joelhoMao = k2 * (1f - k3);
            Girar(bracoD, dir, 26f * apoio - 42f * joelhoMao);
            Girar(antebracoD, dir, -30f * joelhoMao);
        }
        // gesto da ação (pegar, vasculhar, porta, comer, beber): entra, segura e sai suave
        float tgz = Time.time - inicioGesto;
        float wg = 0f, agacha = 0f;
        if (gestoAcao != Gestos.Nenhum && tgz < duracaoGesto)
        {
            wg = Suave(tgz / 0.18f) * (1f - Suave((tgz - (duracaoGesto - 0.25f)) / 0.25f)) * (1f - m * 0.6f) * k3;
            switch (gestoAcao)
            {
                case Gestos.Pegar:
                    if (gestoBaixo)
                    {
                        // agacha: quadril para trás e para baixo, tronco curvado, braço direito até o chão
                        Girar(spine, dir, 38f * wg); Girar(chest, dir, 14f * wg); Girar(head, dir, -10f * wg);
                        Girar(coxaE, dir, -48f * wg); Girar(coxaD, dir, -40f * wg);
                        Girar(canelaE, dir, 82f * wg); Girar(canelaD, dir, 74f * wg);
                        Girar(peE, dir, -30f * wg); Girar(peD, dir, -30f * wg);
                        Girar(bracoD, dir, -62f * wg); Girar(antebracoD, dir, -8f * wg);
                        Girar(bracoE, dir, -10f * wg);
                        agacha = 0.36f * wg;
                    }
                    else
                    {
                        Girar(spine, dir, 12f * wg);
                        Girar(bracoD, dir, -72f * wg); Girar(antebracoD, dir, -14f * wg);
                    }
                    break;
                case Gestos.Vasculhar:
                {
                    float mexe = Mathf.Sin(tgz * 13f);
                    Girar(spine, dir, 24f * wg); Girar(head, dir, 8f * wg);
                    Girar(bracoD, dir, (-62f + 14f * mexe) * wg); Girar(antebracoD, dir, -22f * wg);
                    Girar(bracoE, dir, (-58f - 14f * mexe) * wg); Girar(antebracoE, dir, -24f * wg);
                    break;
                }
                case Gestos.Abrir:
                    Girar(spine, Vector3.up, -8f * wg);
                    Girar(bracoD, dir, -78f * wg); Girar(antebracoD, dir, -6f * wg);
                    break;
                case Gestos.Comer:
                case Gestos.Beber:
                {
                    // mão direita à boca; comendo mastiga, bebendo inclina a cabeça para trás
                    Girar(bracoD, dir, -42f * wg); Girar(bracoD, frente, 22f * wg);
                    Girar(antebracoD, dir, -128f * wg);
                    if (gestoAcao == Gestos.Comer) Girar(head, dir, (6f + 3f * Mathf.Sin(tgz * 16f)) * wg);
                    else Girar(head, dir, -18f * wg);
                    break;
                }
            }
        }
        else if (tgz >= duracaoGesto) gestoAcao = Gestos.Nenhum;

        if (Tonto > 0.01f)
        {
            // tonto: o tronco e a cabeça oscilam devagar, a cabeça meio caída
            float tt = Time.time, td = Tonto * k3;
            Girar(spine, frente, 3.5f * td * Mathf.Sin(tt * 1.7f));
            Girar(spine, dir, 2.5f * td * (0.5f + 0.5f * Mathf.Sin(tt * 1.1f)));
            Girar(head, frente, -4.5f * td * Mathf.Sin(tt * 1.7f + 0.6f));
            Girar(head, dir, 7f * td);
        }

        // Dedos fechados em volta do cabo (a esquerda só com o rifle)
        FecharMao(MaoDireita, dedosD, polegarD1, polegarD2, segurar);
        FecharMao(MaoEsquerda, dedosE, polegarE1, polegarE2, rifle);

        // Sobe e desce a cada passo, numa onda suave (dois picos por ciclo)
        float pulo = Mathf.Cos(2f * fase) * 0.5f * Mathf.Lerp(0.018f, 0.035f, r) * m;
        transform.localPosition = basePos + new Vector3(0f, pulo + respira * 0.004f * k3 - canela * 1.1f * Suave(Ajoelhar) - agacha, 0f);

        if (acordando)
        {
            // pés no chão: esticados (deitado) -> joelhos dobrados (sentado) -> embaixo do quadril
            var pai = transform.parent;
            float perna = coxaComp + canelaComp;
            float hq = pai.InverseTransformPoint((coxaE.position + coxaD.position) * 0.5f).y;
            float esticada = Mathf.Sqrt(Mathf.Max(0.01f, perna * perna * 0.96f - (hq - tornozelo0) * (hq - tornozelo0)));
            float zq = pai.InverseTransformPoint((coxaE.position + coxaD.position) * 0.5f).z;
            float f = Mathf.Lerp(Mathf.Lerp(esticada, 0.62f * perna, k1), 0.16f, k2);
            float zPe = Mathf.Lerp(zq + f, quadril0.z + peFrente0, k3);
            // o joelho aponta para a frente e um pouco para fora (senão os joelhos se cruzam)
            Vector3 fr = pai.forward, lado = pai.right;
            float sE = Mathf.Sign(peEx0 - quadril0.x), sD = Mathf.Sign(peDx0 - quadril0.x);
            Perna(coxaE, canelaE, peE, pai.TransformPoint(new Vector3(peEx0, tornozelo0, zPe)), k1, dir, coxaE.position + fr * 0.6f + lado * (sE * 0.15f));
            Perna(coxaD, canelaD, peD, pai.TransformPoint(new Vector3(peDx0, tornozelo0, zPe)), k1, dir, coxaD.position + fr * 0.6f + lado * (sD * 0.15f));
        }

        // abaixado para pegar algo do chão: os pés ficam plantados onde estavam
        if (!acordando && agacha > 0.01f && transform.parent != null && coxaComp > 0f)
        {
            var pai = transform.parent;
            Vector3 fr = pai.forward, lado = pai.right;
            float sE = Mathf.Sign(peEx0 - quadril0.x), sD = Mathf.Sign(peDx0 - quadril0.x);
            float zPe = quadril0.z + peFrente0;
            Perna(coxaE, canelaE, peE, pai.TransformPoint(new Vector3(peEx0, tornozelo0, zPe)), 1f, dir, coxaE.position + fr * 0.6f + lado * (sE * 0.15f));
            Perna(coxaD, canelaD, peD, pai.TransformPoint(new Vector3(peDx0, tornozelo0, zPe)), 1f, dir, coxaD.position + fr * 0.6f + lado * (sD * 0.15f));
        }

        // mão na testa (dor de cabeça), por IK, misturada com a pose
        if (MaoNaCabeca > 0.01f && head != null && spine != null && bracoE != null && antebracoE != null)
        {
            Quaternion b0 = bracoE.rotation, a0 = antebracoE.rotation;
            Vector3 cima = (head.position - spine.position).normalized;
            Vector3 frenteC = Vector3.ProjectOnPlane(transform.TransformDirection(Quaternion.Inverse(rotModelo) * Vector3.forward), cima).normalized;
            Vector3 lado = Vector3.Cross(cima, frenteC).normalized; // direita do corpo
            Vector3 alvo = head.position + cima * testaAltura + frenteC * testaFrente - lado * 0.03f;
            Vector3 dica = bracoE.position - lado * 0.35f + frenteC * 0.25f - cima * 0.1f;
            MaoEsquerdaEm(alvo, dica);
            float w = Suave(MaoNaCabeca);
            bracoE.rotation = Quaternion.Slerp(b0, bracoE.rotation, w);
            antebracoE.rotation = Quaternion.Slerp(a0, antebracoE.rotation, w);
        }
    }

    [Header("Acordar (prólogo)")]
    [Tooltip("Altura da junta do quadril sentado no chão (m).")]
    public float alturaSentado = 0.17f;
    [Tooltip("Onde a mão encosta na testa, a partir do osso da cabeça (m).")]
    public float testaAltura = 0.1f, testaFrente = 0.11f;

    // IK de duas juntas da perna: dobra o joelho até a distância certa e aponta a coxa para o alvo;
    // "plantar" deixa o pé chato no chão
    private void Perna(Transform coxa, Transform canelaT, Transform pe, Vector3 alvo, float plantar, Vector3 dir, Vector3 dica)
    {
        if (coxa == null || canelaT == null || pe == null) return;
        float a = coxaComp, b = canelaComp;
        float d = Mathf.Clamp(Vector3.Distance(coxa.position, alvo), Mathf.Abs(a - b) + 0.02f, a + b - 0.002f);
        float quer = Mathf.Acos(Mathf.Clamp((a * a + b * b - d * d) / (2f * a * b), -1f, 1f)) * Mathf.Rad2Deg;
        // o joelho do rig não dobra exatamente em volta do "direita": corrige em algumas voltas
        for (int i = 0; i < 6; i++)
        {
            float atual = Vector3.Angle(coxa.position - canelaT.position, pe.position - canelaT.position);
            if (Mathf.Abs(atual - quer) < 0.5f) break;
            Girar(canelaT, dir, atual - quer);
        }
        coxa.rotation = Quaternion.FromToRotation(pe.position - coxa.position, alvo - coxa.position) * coxa.rotation;
        // gira a perna inteira em volta da linha quadril-tornozelo até o joelho ficar do lado da "dica"
        Vector3 eixo = (alvo - coxa.position).normalized;
        Vector3 jo = Vector3.ProjectOnPlane(canelaT.position - coxa.position, eixo);
        Vector3 qu = Vector3.ProjectOnPlane(dica - coxa.position, eixo);
        if (jo.sqrMagnitude > 1e-5f && qu.sqrMagnitude > 1e-5f)
            coxa.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(jo, qu, eixo), eixo) * coxa.rotation;
        if (plantar > 0.01f)
        {
            float ang = Vector3.SignedAngle(Vector3.down, pe.position - canelaT.position, dir);
            Girar(pe, dir, -ang * plantar);
        }
    }

    // dobra os dedos em volta do eixo que atravessa os nós dos dedos (do dedo para o polegar)
    private void FecharMao(Transform mao, Transform dedos, Transform pol1, Transform pol2, float quanto)
    {
        if (mao == null || dedos == null || quanto < 0.01f) return;
        Vector3 frente = (dedos.position - mao.position).normalized;
        Vector3 lado = pol1 != null ? Vector3.ProjectOnPlane(pol1.position - dedos.position, frente).normalized : mao.right;
        if (lado.sqrMagnitude < 1e-6f) return;
        Girar(dedos, lado, 85f * quanto * sinalDedos);
        if (pol1 != null) Girar(pol1, frente, -35f * quanto * sinalDedos);
        if (pol2 != null) Girar(pol2, lado, 30f * quanto * sinalDedos);
    }

    /// <summary>
    /// Leva a mão esquerda até um ponto (IK de dois ossos, por CCD) com o cotovelo virado para a "dica".
    /// Chamado depois da pose (pela arma, no LateUpdate dela).
    /// </summary>
    public void MaoEsquerdaEm(Vector3 alvo, Vector3 dica)
    {
        if (bracoE == null || antebracoE == null || MaoEsquerda == null) return;
        for (int i = 0; i < 8; i++)
        {
            antebracoE.rotation = Quaternion.FromToRotation(MaoEsquerda.position - antebracoE.position, alvo - antebracoE.position) * antebracoE.rotation;
            bracoE.rotation = Quaternion.FromToRotation(MaoEsquerda.position - bracoE.position, alvo - bracoE.position) * bracoE.rotation;
        }
        Vector3 eixo = (alvo - bracoE.position).normalized;
        Vector3 cot = Vector3.ProjectOnPlane(antebracoE.position - bracoE.position, eixo);
        Vector3 quer = Vector3.ProjectOnPlane(dica - bracoE.position, eixo);
        if (cot.sqrMagnitude > 1e-6f && quer.sqrMagnitude > 1e-6f)
            bracoE.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(cot, quer, eixo), eixo) * bracoE.rotation;
    }

    private static void Girar(Transform t, Vector3 eixo, float graus)
    {
        if (t == null || Mathf.Abs(graus) < 0.001f) return;
        t.rotation = Quaternion.AngleAxis(graus, eixo) * t.rotation;
    }
}
