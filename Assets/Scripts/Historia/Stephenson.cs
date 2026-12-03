/// <summary>
/// Tudo o que o jogo conta sobre George Stephenson (1781-1848), o "pai das ferrovias", o tema do jogo:
/// as páginas do almanaque espalhadas pelas casas, as curiosidades da tela de carregamento e as falas
/// do Cândido durante a viagem. Os textos ficam aqui para ser fácil revisar.
/// </summary>
public static class Stephenson
{
    public const int TotalPaginas = 13;
    public const string Almanaque = "Almanaque Ferroviário";

    /// <summary>Marca de "já leu" da página n (1 a 13). A página 1 é a que fica na casa do começo (Dom).</summary>
    public static string Flag(int n) => "mundo.doc.stephenson" + n;

    public struct Pagina { public string manchete, corpo, fala; }

    /// <summary>Páginas 2 a 9 (a 1 já está na casa do começo). Índice 0 = página 2.</summary>
    public static readonly Pagina[] Paginas =
    {
        new Pagina
        {
            manchete = "Um menino de Wylam",
            corpo = "George Stephenson nasceu em 9 de junho de 1781, em Wylam, no norte da Inglaterra. A casa da família ficava ao lado de uma linha de vagões puxados por cavalos, que levava carvão das minas até o rio.\n\n" +
                    "O pai cuidava da máquina a vapor que tirava água de uma mina. George não foi à escola: aos 18 anos ainda não sabia ler. Pagou do próprio bolso aulas à noite, depois de um dia inteiro de trabalho, e consertava sapatos e relógios para ganhar um extra.",
            fala = "Aprendeu a ler aos dezoito, de noite, cansado. E eu aqui reclamando de andar.",
        },
        new Pagina
        {
            manchete = "Killingworth e a Blücher",
            corpo = "Em 1811, Stephenson consertou uma bomba d'água que nenhum engenheiro conseguia fazer funcionar na mina de Killingworth. Virou o responsável por todas as máquinas da mina.\n\n" +
                    "Em 1814 construiu a sua primeira locomotiva, a Blücher. Ela puxava 30 toneladas de carvão morro acima, a uns 6 km/h. Foi uma das primeiras a usar rodas com friso, que seguram a roda em cima do trilho — como as de hoje.",
            fala = "Rodas com friso. Olhei pro trem lá fora... é a mesma roda.",
        },
        new Pagina
        {
            manchete = "A lâmpada Geordie",
            corpo = "As minas de carvão tinham gás inflamável. Uma chama aberta podia explodir uma galeria inteira com os mineiros dentro.\n\n" +
                    "Em 1815, Stephenson criou uma lâmpada de segurança que deixava o ar entrar por tubinhos finos, sem deixar a chama sair. Quase ao mesmo tempo, o cientista Humphry Davy inventou outra. No nordeste da Inglaterra, os mineiros usaram a de Stephenson por décadas e a chamavam de \"lâmpada Geordie\".",
            fala = "Uma luz pra não morrer no escuro. Apertei a lanterna no bolso sem perceber.",
        },
        new Pagina
        {
            manchete = "27 de setembro de 1825",
            corpo = "Nesse dia abriu a ferrovia Stockton–Darlington, a primeira ferrovia pública do mundo a usar locomotivas a vapor. Stephenson era o engenheiro da obra.\n\n" +
                    "Ele mesmo conduziu a Locomotion nº 1, puxando vagões de carvão e um vagão com passageiros. Uma multidão correu ao lado dos trilhos. Em alguns trechos, o trem passou dos 20 km/h.",
            fala = "Uma multidão correndo do lado do trem. Faz tempo que eu não vejo multidão nenhuma.",
        },
        new Pagina
        {
            manchete = "O pântano de Chat Moss",
            corpo = "Para ligar Liverpool a Manchester, a ferrovia tinha que atravessar Chat Moss, um pântano tão mole que um homem afundava andando nele. Diziam que era impossível.\n\n" +
                    "Stephenson mandou forrar o caminho com feixes de galhos e urze, uma camada por cima da outra, e assentou os trilhos em cima. A linha \"boiou\" sobre o pântano — e está lá até hoje.",
            fala = "Fez trilho boiar num pântano. Tem gente que não desiste mesmo.",
        },
        new Pagina
        {
            manchete = "As provas de Rainhill",
            corpo = "Em outubro de 1829, os donos da ferrovia Liverpool–Manchester fizeram um concurso para escolher a locomotiva da linha. Cinco máquinas se inscreveram.\n\n" +
                    "A Rocket, construída por George e pelo filho Robert, foi a única que completou todas as provas. Chegou a uns 48 km/h e ganhou o prêmio de 500 libras. A caldeira com vários tubos dentro virou o padrão das locomotivas a vapor por mais de cem anos.",
            fala = "Pai e filho construindo uma máquina juntos. Não me lembro do meu pai. Não me lembro de nada.",
        },
        new Pagina
        {
            manchete = "Liverpool–Manchester, 1830",
            corpo = "A ferrovia Liverpool–Manchester abriu em 15 de setembro de 1830: a primeira linha entre duas cidades, com horários fixos e quase só locomotivas a vapor.\n\n" +
                    "No dia da festa, o deputado William Huskisson desceu do trem nos trilhos e foi atingido pela Rocket. Stephenson o levou no trem mais rápido que conseguiu para buscar socorro. Ele não sobreviveu. O trem já mudava o mundo — e mostrava que também podia ser perigoso.",
            fala = "Nunca desça nos trilhos com o trem andando. Anotado.",
        },
        new Pagina
        {
            manchete = "A medida que ficou",
            corpo = "A distância entre os trilhos que Stephenson usou em Killingworth — 4 pés e 8 polegadas e meia, ou 1.435 mm — veio dos vagões de carvão da região. Ele usou a mesma medida em todas as suas ferrovias.\n\n" +
                    "Em 1846, a Inglaterra fez dela a bitola oficial. Hoje mais da metade das ferrovias do mundo usa a mesma medida. George Stephenson morreu em 12 de agosto de 1848, em Chesterfield. Ficou conhecido como o pai das ferrovias.",
            fala = "Um metro, quarenta e três e meio. Esses trilhos aqui seguem a régua dele até hoje.",
        },
    };

    /// <summary>
    /// Páginas 10 a 13: soltas nos acampamentos dos vagões tombados e no vagão do trem (PaginasExtras).
    /// Índice 0 = página 10.
    /// </summary>
    public static readonly Pagina[] PaginasExtras =
    {
        new Pagina
        {
            manchete = "Robert, o filho",
            corpo = "Robert Stephenson nasceu em 1803. George, que aprendeu a ler tarde, pagou a melhor escola que pôde para o filho — e à noite os dois estudavam juntos: o menino ensinava ao pai o que tinha aprendido no dia.\n\n" +
                    "Em 1823, pai e filho abriram em Newcastle a Robert Stephenson and Company, a primeira fábrica do mundo feita só para construir locomotivas. Foi de lá que saíram a Locomotion e a Rocket.",
            fala = "O filho ensinava o pai a ler. Quem será que me ensinaria alguma coisa agora?",
        },
        new Pagina
        {
            manchete = "15 de setembro de 1830",
            corpo = "No dia da inauguração da linha Liverpool–Manchester, o deputado William Huskisson desceu do trem numa parada para cumprimentar o Duque de Wellington. Não percebeu a Rocket vindo pela outra linha e foi atropelado.\n\n" +
                    "O próprio George Stephenson levou o ferido na locomotiva Northumbrian, a toda velocidade, até a cidade de Eccles. Não adiantou: Huskisson morreu naquela noite. A ferrovia que encurtava as distâncias também mostrou, no primeiro dia, o seu perigo.",
            fala = "Desceu do trem um minuto e não voltou. Eu nunca desço sem olhar dos dois lados.",
        },
        new Pagina
        {
            manchete = "Os engenheiros mecânicos",
            corpo = "Em 1847, um grupo de engenheiros se reuniu em Birmingham e fundou a Instituição dos Engenheiros Mecânicos. O primeiro presidente foi George Stephenson — o homem que tinha começado cuidando de uma bomba d'água numa mina.\n\n" +
                    "Ele nunca deixou de se ver como um operário. Dizia aos jovens que o trabalho e a perseverança valiam mais do que qualquer diploma.",
            fala = "Começou numa bomba d'água. Terminou ensinando engenheiro. Ainda dá tempo pra muita coisa.",
        },
        new Pagina
        {
            manchete = "Tapton House",
            corpo = "Nos últimos anos, Stephenson foi morar em Tapton House, perto de Chesterfield. Trocou as locomotivas pelas estufas: cultivava abacaxis, uvas e melões, e dizem que inventou um tubo de vidro para os pepinos crescerem retos.\n\n" +
                    "Morreu ali em 12 de agosto de 1848, aos 67 anos. Na época, as ferrovias inglesas que ele ajudou a começar já somavam milhares de quilômetros.",
            fala = "Depois de tudo, foi plantar abacaxi. Se eu chegar inteiro, quero uma horta. Só isso.",
        },
    };

    /// <summary>Curiosidades curtas (tela de carregamento).</summary>
    public static readonly string[] Curiosidades =
    {
        "George Stephenson só aprendeu a ler aos 18 anos, em aulas à noite.",
        "A Locomotion nº 1 de Stephenson puxou o primeiro trem público a vapor, em 1825.",
        "A Rocket, de George e Robert Stephenson, venceu as provas de Rainhill em 1829.",
        "A bitola de Stephenson, 1.435 mm, é usada em mais da metade das ferrovias do mundo.",
        "Stephenson inventou uma lâmpada de segurança para mineiros: a lâmpada Geordie.",
        "Para atravessar o pântano de Chat Moss, Stephenson fez os trilhos boiarem sobre galhos.",
        "Há páginas sobre George Stephenson espalhadas pelas casas. Leia todas.",
    };

    /// <summary>Falas do Cândido conforme o trem avança na linha (posição de 0 a 1).</summary>
    public static readonly (float ponto, string fala)[] NaViagem =
    {
        (0.04f, "Fogo, água e carvão. Uma locomotiva a vapor funciona do mesmo jeito que as do Stephenson, duzentos anos atrás."),
        (0.22f, "A Locomotion nº 1 passava dos 20 km/h. Essa aqui não é muito mais rápida que isso."),
        (0.42f, "Os trilhos têm um metro e quarenta e três e meio de distância. A medida do Stephenson. Ainda é a mesma."),
        (0.62f, "Na Rainhill, a Rocket chegou a 48 km/h. Tinha gente que achava que o corpo humano não aguentava essa velocidade."),
        (0.80f, "Liguei o rádio de novo... só chiado. A voz da base parou de chamar."),
        (0.93f, "Liverpool a Manchester. Stephenson chegou do outro lado. Eu também vou chegar."),
    };
}
