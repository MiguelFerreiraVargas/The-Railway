using System.Collections.Generic;
using System.Linq;

/// <summary>
/// A mochila em grade (estilo Tarkov/Cataclysm, sem tanto detalhe): cada item ocupa um retângulo de
/// células (Itens: largura x altura) e pode ser girado. Quem manda nas quantidades é o PlayerInventory;
/// a grade só guarda onde cada peça está e diz se algo novo cabe. Bolsos: 4 x 2; com mochila: 8 x 6.
/// </summary>
public class GradeDaMochila
{
    public class Peca
    {
        public string id;
        public int qtd, x, y;
        public bool girada;
        public int L => girada ? Itens.Get(id).altura : Itens.Get(id).largura;
        public int A => girada ? Itens.Get(id).largura : Itens.Get(id).altura;
    }

    public int Largura { get; private set; }
    public int Altura { get; private set; }
    public readonly List<Peca> Pecas = new List<Peca>();

    public GradeDaMochila(int largura, int altura) { Largura = largura; Altura = altura; }

    /// <summary>Muda o tamanho (pegou a mochila) e arruma tudo de novo.</summary>
    public void Redimensionar(int largura, int altura)
    {
        if (largura == Largura && altura == Altura) return;
        Largura = largura; Altura = altura;
        var velhas = Pecas.OrderByDescending(p => p.L * p.A).ToList();
        Pecas.Clear();
        foreach (var p in velhas) if (AcharLugar(p.id, out int x, out int y, out bool g)) { p.x = x; p.y = y; p.girada = g; Pecas.Add(p); }
    }

    public bool Livre(int x, int y, int l, int a, Peca ignorar = null)
    {
        if (x < 0 || y < 0 || x + l > Largura || y + a > Altura) return false;
        foreach (var p in Pecas)
        {
            if (p == ignorar) continue;
            if (x < p.x + p.L && p.x < x + l && y < p.y + p.A && p.y < y + a) return false;
        }
        return true;
    }

    /// <summary>Primeiro lugar livre (de cima para baixo, da esquerda para a direita), deitado ou em pé.</summary>
    public bool AcharLugar(string id, out int x, out int y, out bool girada)
    {
        var i = Itens.Get(id);
        for (int gy = 0; gy < Altura; gy++)
            for (int gx = 0; gx < Largura; gx++)
            {
                if (Livre(gx, gy, i.largura, i.altura)) { x = gx; y = gy; girada = false; return true; }
                if (i.largura != i.altura && Livre(gx, gy, i.altura, i.largura)) { x = gx; y = gy; girada = true; return true; }
            }
        x = y = -1; girada = false;
        return false;
    }

    /// <summary>Se "quantidade" a mais de um item cabe (completa as pilhas que já existem e acha lugar para o resto).</summary>
    public bool Cabe(string id, int quantidade)
    {
        if (Itens.ForaDaGrade(id)) return true;
        int pilha = System.Math.Max(1, Itens.Get(id).pilha);
        int sobra = quantidade;
        foreach (var p in Pecas) if (p.id == id) sobra -= pilha - p.qtd;
        if (sobra <= 0) return true;
        int novas = (sobra + pilha - 1) / pilha;
        // testa numa cópia, colocando as peças novas uma a uma
        var teste = new GradeDaMochila(Largura, Altura);
        foreach (var p in Pecas) teste.Pecas.Add(p);
        for (int k = 0; k < novas; k++)
        {
            if (!teste.AcharLugar(id, out int x, out int y, out bool g)) return false;
            teste.Pecas.Add(new Peca { id = id, qtd = pilha, x = x, y = y, girada = g });
        }
        return true;
    }

    /// <summary>Deixa a grade igual ao que o inventário tem (quantidades por item).</summary>
    public void Sincronizar(IReadOnlyList<InventorySlot> slots)
    {
        var total = new Dictionary<string, int>();
        foreach (var s in slots)
            if (!string.IsNullOrEmpty(s.itemId) && s.quantity > 0 && !Itens.ForaDaGrade(s.itemId))
                total[s.itemId] = (total.TryGetValue(s.itemId, out int q) ? q : 0) + s.quantity;

        // tira o que sumiu ou diminuiu (das pilhas menores primeiro)
        foreach (var id in Pecas.Select(p => p.id).Distinct().ToList())
        {
            int quer = total.TryGetValue(id, out int q) ? q : 0;
            int tem = Pecas.Where(p => p.id == id).Sum(p => p.qtd);
            foreach (var p in Pecas.Where(p => p.id == id).OrderBy(p => p.qtd).ToList())
            {
                if (tem <= quer) break;
                int tirar = System.Math.Min(p.qtd, tem - quer);
                p.qtd -= tirar; tem -= tirar;
                if (p.qtd <= 0) Pecas.Remove(p);
            }
        }

        // põe o que chegou: completa pilhas, depois peças novas no primeiro lugar livre
        foreach (var kv in total)
        {
            int pilha = System.Math.Max(1, Itens.Get(kv.Key).pilha);
            int tem = Pecas.Where(p => p.id == kv.Key).Sum(p => p.qtd);
            int falta = kv.Value - tem;
            foreach (var p in Pecas.Where(p => p.id == kv.Key))
            {
                if (falta <= 0) break;
                int por = System.Math.Min(pilha - p.qtd, falta);
                if (por > 0) { p.qtd += por; falta -= por; }
            }
            while (falta > 0)
            {
                int qtd = System.Math.Min(pilha, falta);
                falta -= qtd;
                // sem lugar (save antigo, por exemplo): fica fora da grade, mas continua no inventário
                if (!AcharLugar(kv.Key, out int x, out int y, out bool g)) { x = -1; y = -1; }
                Pecas.Add(new Peca { id = kv.Key, qtd = qtd, x = x, y = y, girada = g });
            }
        }
    }

    /// <summary>Tenta mover (e girar) uma peça; devolve false se não cabe lá.</summary>
    public bool Mover(Peca p, int x, int y, bool girada)
    {
        bool antes = p.girada;
        p.girada = girada;
        if (!Livre(x, y, p.L, p.A, p)) { p.girada = antes; return false; }
        p.x = x; p.y = y;
        return true;
    }

    public int CelulasUsadas => Pecas.Where(p => p.x >= 0).Sum(p => p.L * p.A);
}
