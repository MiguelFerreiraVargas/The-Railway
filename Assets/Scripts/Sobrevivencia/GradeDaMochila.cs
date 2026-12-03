using System.Collections.Generic;
using System.Linq;

/// <summary>
/// O que o Cândido carrega, em grades (estilo Project Zomboid com grade): cada contêiner (o inventário
/// dele, a mochila) tem a sua grade, e cada item ocupa um retângulo de células (Itens: largura x altura)
/// e pode ser girado. Quem manda nas quantidades é o PlayerInventory; aqui só fica onde cada peça
/// está e se algo novo cabe. Item novo vai para o primeiro contêiner em que couber.
/// </summary>
public class GradeDaMochila
{
    public class Caixa
    {
        public string nome;
        public int Largura, Altura;
        public bool Ativa = true;
        public float capacidadeKg;
    }

    public class Peca
    {
        public string id;
        public int qtd, x, y, caixa;
        public bool girada;
        public int L => girada ? Itens.Get(id).altura : Itens.Get(id).largura;
        public int A => girada ? Itens.Get(id).largura : Itens.Get(id).altura;
    }

    public readonly List<Caixa> Caixas = new List<Caixa>();
    public readonly List<Peca> Pecas = new List<Peca>();

    public GradeDaMochila() { }

    public Caixa Adicionar(string nome, int largura, int altura, float capacidadeKg)
    {
        var c = new Caixa { nome = nome, Largura = largura, Altura = altura, capacidadeKg = capacidadeKg };
        Caixas.Add(c);
        return c;
    }

    /// <summary>Muda tamanho ou liga/desliga um contêiner (pegou a mochila) e arruma o que não coube mais.</summary>
    public void Configurar(int caixa, int largura, int altura, bool ativa)
    {
        var c = Caixas[caixa];
        if (c.Largura == largura && c.Altura == altura && c.Ativa == ativa) return;
        c.Largura = largura; c.Altura = altura; c.Ativa = ativa;
        var fora = Pecas.Where(p => p.caixa == caixa && (!ativa || p.x < 0 || p.x + p.L > largura || p.y + p.A > altura)).OrderByDescending(p => p.L * p.A).ToList();
        foreach (var p in fora) Pecas.Remove(p);
        foreach (var p in fora)
        {
            if (AcharLugar(p.id, out int cx, out int x, out int y, out bool g)) { p.caixa = cx; p.x = x; p.y = y; p.girada = g; }
            else { p.x = p.y = -1; }
            Pecas.Add(p);
        }
    }

    public bool Livre(int caixa, int x, int y, int l, int a, Peca ignorar = null)
    {
        if (caixa < 0 || caixa >= Caixas.Count || !Caixas[caixa].Ativa) return false;
        var c = Caixas[caixa];
        if (x < 0 || y < 0 || x + l > c.Largura || y + a > c.Altura) return false;
        foreach (var p in Pecas)
        {
            if (p == ignorar || p.caixa != caixa || p.x < 0) continue;
            if (x < p.x + p.L && p.x < x + l && y < p.y + p.A && p.y < y + a) return false;
        }
        return true;
    }

    /// <summary>Primeiro lugar livre: contêiner por contêiner, de cima para baixo, da esquerda para a direita.</summary>
    public bool AcharLugar(string id, out int caixa, out int x, out int y, out bool girada)
    {
        var i = Itens.Get(id);
        for (int c = 0; c < Caixas.Count; c++)
        {
            if (!Caixas[c].Ativa) continue;
            for (int gy = 0; gy < Caixas[c].Altura; gy++)
                for (int gx = 0; gx < Caixas[c].Largura; gx++)
                {
                    if (Livre(c, gx, gy, i.largura, i.altura)) { caixa = c; x = gx; y = gy; girada = false; return true; }
                    if (i.largura != i.altura && Livre(c, gx, gy, i.altura, i.largura)) { caixa = c; x = gx; y = gy; girada = true; return true; }
                }
        }
        caixa = x = y = -1; girada = false;
        return false;
    }

    /// <summary>Se "quantidade" a mais de um item cabe (completa as pilhas que já existem e acha lugar para o resto).</summary>
    public bool Cabe(string id, int quantidade)
    {
        if (Itens.ForaDaGrade(id)) return true;
        int pilha = System.Math.Max(1, Itens.Get(id).pilha);
        int sobra = quantidade;
        foreach (var p in Pecas) if (p.id == id && p.x >= 0) sobra -= pilha - p.qtd;
        if (sobra <= 0) return true;
        int novas = (sobra + pilha - 1) / pilha;
        var colocadas = new List<Peca>();
        bool cabe = true;
        for (int k = 0; k < novas && cabe; k++)
        {
            if (!AcharLugar(id, out int c, out int x, out int y, out bool g)) { cabe = false; break; }
            var p = new Peca { id = id, qtd = pilha, caixa = c, x = x, y = y, girada = g };
            Pecas.Add(p); colocadas.Add(p);
        }
        foreach (var p in colocadas) Pecas.Remove(p);
        return cabe;
    }

    /// <summary>Deixa as grades iguais ao que o inventário tem (quantidades por item).</summary>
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
            foreach (var p in Pecas.Where(p => p.id == id).OrderBy(p => p.x < 0 ? 0 : 1).ThenBy(p => p.qtd).ToList())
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
            foreach (var p in Pecas.Where(p => p.id == kv.Key && p.x >= 0))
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
                if (!AcharLugar(kv.Key, out int c, out int x, out int y, out bool g)) { c = 0; x = -1; y = -1; }
                Pecas.Add(new Peca { id = kv.Key, qtd = qtd, caixa = c, x = x, y = y, girada = g });
            }
        }
    }

    /// <summary>Tenta mover (e girar) uma peça, inclusive para outro contêiner; devolve false se não cabe lá.</summary>
    public bool Mover(Peca p, int caixa, int x, int y, bool girada)
    {
        bool antes = p.girada;
        p.girada = girada;
        if (!Livre(caixa, x, y, p.L, p.A, p)) { p.girada = antes; return false; }
        p.caixa = caixa; p.x = x; p.y = y;
        return true;
    }

    public int CelulasUsadas(int caixa) => Pecas.Where(p => p.caixa == caixa && p.x >= 0).Sum(p => p.L * p.A);
    public float PesoNa(int caixa) => Pecas.Where(p => p.caixa == caixa && p.x >= 0).Sum(p => Itens.Peso(p.id) * p.qtd);
}
