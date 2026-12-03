using System.Collections.Generic;

/// <summary>
/// Catálogo dos itens do jogo: nome para mostrar, peso (kg), tipo e tamanho na grade da mochila
/// (largura x altura em células; quantos empilham numa peça). A tela usa o nome e o tipo (comer, beber, equipar).
/// </summary>
public static class Itens
{
    public enum Tipo { Comida, Bebida, Arma, Municao, Material, Outro }

    public class Info
    {
        public string id, nome;
        public float peso;
        public Tipo tipo;
        public string descricao;
        public int largura = 1, altura = 1, pilha = 1;
    }

    private static readonly Dictionary<string, Info> todos = new Dictionary<string, Info>();

    static Itens()
    {
        //   id                nome                  peso   tipo           descrição                                         grade (l x a, pilha)
        Add("lata_feijao", "Lata de feijão", 0.5f, Tipo.Comida, "Fome +35.", 1, 1, 1);
        Add("biscoito", "Biscoito velho", 0.2f, Tipo.Comida, "Fome +15.", 1, 1, 3);
        Add("carne_crua", "Carne crua", 0.8f, Tipo.Comida, "Faz mal crua. Asse no fogo.", 2, 1, 1);
        Add("carne_mal", "Carne mal passada", 0.8f, Tipo.Comida, "Ainda rosada. Mata a fome.", 2, 1, 1);
        Add("carne_passada", "Carne passada", 0.8f, Tipo.Comida, "No ponto. Mata a fome e dá forças.", 2, 1, 1);
        Add("carne_queimada", "Carne queimada", 0.6f, Tipo.Outro, "Parece um carvão. Não dá pra comer.", 2, 1, 1);
        Add("agua", "Garrafa d'água", 1.0f, Tipo.Bebida, "Sede +40, estamina +25.", 1, 2, 1);
        Add("soda", "Soda", 0.4f, Tipo.Bebida, "Sede +20, estamina +50, acalma um pouco.", 1, 1, 1);
        Add("fosforos", "Caixa de fósforos", 0.05f, Tipo.Material, "Para acender fogo.", 1, 1, 5);
        Add("galho", "Galho seco", 0.5f, Tipo.Material, "Lenha.", 3, 1, 2);
        Add("municao", "Munição", 0.02f, Tipo.Municao, "Balas para o rifle.", 1, 1, 30);
        Add("faca", "Faca", 0.3f, Tipo.Arma, "Corpo a corpo. Mais dano que o soco.", 2, 1, 1);
        Add("machado", "Machado", 1.5f, Tipo.Arma, "Corpo a corpo pesado. Corta árvores caídas.", 1, 3, 1);
        Add("rifle", "Rifle", 3.5f, Tipo.Arma, "Atira longe. Usa munição.", 4, 2, 1);
        Add("carvao", "Pedra de carvão", 0f, Tipo.Material, "Vai na mão até o tênder.", 0, 0, 99);
        Add("lanterna", "Lanterna", 0.4f, Tipo.Outro, "Na mão direita. [L] liga e desliga.", 2, 1, 1);
        Add("pilha", "Pilha", 0.05f, Tipo.Outro, "Recarrega a lanterna.", 1, 1, 4);
        Add("mascara", "Máscara de gás", 0.6f, Tipo.Outro, "Filtra o ar perto das flores violeta. Use para vestir.", 2, 2, 1);
        Add("mochila", "Mochila", 0.8f, Tipo.Outro, "Vai nas costas: abre uma grade grande.", 0, 0, 1);
    }

    public static IEnumerable<Info> Todos => todos.Values;

    private static void Add(string id, string nome, float peso, Tipo tipo, string descricao, int largura, int altura, int pilha)
        => todos[id] = new Info { id = id, nome = nome, peso = peso, tipo = tipo, descricao = descricao, largura = largura, altura = altura, pilha = pilha };

    /// <summary>Itens que não vão na grade (o carvão vai na mão).</summary>
    public static bool ForaDaGrade(string id) { var i = Get(id); return i == null || i.largura <= 0 || i.altura <= 0; }

    public static Info Get(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        return todos.TryGetValue(id, out var i) ? i : new Info { id = id, nome = id, peso = 0.5f, tipo = Tipo.Outro, descricao = "" };
    }

    public static float Peso(string id) => Get(id)?.peso ?? 0f;
    public static string Nome(string id) => Get(id)?.nome ?? id;
}
