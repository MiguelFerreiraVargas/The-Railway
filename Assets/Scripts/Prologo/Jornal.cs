using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Jornal/documento no chão: abre a tela de leitura.</summary>
public class Jornal : Interagivel
{
    [SerializeField] private string nomeJornal = "Folha da Estação";
    [SerializeField] private string data = "";
    [SerializeField] private string manchete = "";
    [SerializeField] [TextArea(4, 12)] private string corpo = "";
    [SerializeField] private string flag = "";
    [SerializeField] [TextArea] private string falaDepois = "";

    public override string Texto => GameFlags.Has(flag) ? "LER DE NOVO" : acao;

    /// <summary>Todos os documentos da cena (o mapa e o objetivo das páginas usam).</summary>
    public static readonly List<Jornal> Todos = new List<Jornal>();
    public string Flag => flag;
    public bool Lido => !string.IsNullOrEmpty(flag) && GameFlags.Has(flag);
    /// <summary>É uma das páginas de George Stephenson.</summary>
    public bool PaginaStephenson => !string.IsNullOrEmpty(flag) && flag.StartsWith("mundo.doc.stephenson");

    private void OnEnable() => Todos.Add(this);
    private void OnDisable() => Todos.Remove(this);

    /// <summary>A página de Stephenson ainda não lida mais perto de um ponto (ou null).</summary>
    public static Jornal PaginaMaisPerto(Vector3 de, out float dist)
    {
        Jornal melhor = null; dist = float.MaxValue;
        foreach (var j in Todos)
        {
            if (j == null || !j.PaginaStephenson || j.Lido) continue;
            float d = Vector3.Distance(de, j.transform.position);
            if (d < dist) { dist = d; melhor = j; }
        }
        return melhor;
    }

    /// <summary>Onde fica (para a dica do objetivo quando não está numa casa).</summary>
    public string Lugar { get; set; } = "por aí";

    /// <summary>Monta um documento criado em tempo de jogo (páginas extras).</summary>
    public void Configurar(string nome, string dataTexto, string titulo, string texto, string marca, string fala)
    {
        nomeJornal = nome; data = dataTexto; manchete = titulo; corpo = texto; flag = marca; falaDepois = fala;
        acao = "LER";
    }

    /// <summary>A linha de data/subtítulo (ex.: "George Stephenson — página 3 de 13").</summary>
    public string Data { get => data; set => data = value; }

    public override void Interagir()
    {
        bool primeiraVez = !GameFlags.Has(flag);
        Leitura.Abrir(nomeJornal, data, manchete, corpo, () =>
        {
            GameFlags.Set(flag);
            if (primeiraVez && !string.IsNullOrEmpty(falaDepois)) Narrador.Falar(falaDepois);
        });
    }
}
