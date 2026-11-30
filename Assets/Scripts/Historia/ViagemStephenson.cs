using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Na cena principal: o Cândido comenta a história de George Stephenson conforme o trem avança
/// e o objetivo "Páginas sobre George Stephenson" conta quantas páginas do almanaque já foram lidas.
/// Lendo todas, ele ganha um pouco de sanidade. Instala-se sozinho quando a cena tem a base do rádio.
/// </summary>
public class ViagemStephenson : MonoBehaviour
{
    public const string FlagObjetivo = "stephenson.paginas";
    public const string FlagTodas = "stephenson.todas";

    private TrainInteraction trem;
    private int lidasAntes = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AoIniciar()
    {
        Instalar();
        SceneManager.sceneLoaded -= AoCarregar;
        SceneManager.sceneLoaded += AoCarregar;
    }

    private static void AoCarregar(Scene s, LoadSceneMode m) => Instalar();

    private static void Instalar()
    {
        if (FindFirstObjectByType<ViagemStephenson>() != null) return;
        if (FindFirstObjectByType<ChegadaBase>(FindObjectsInactive.Include) == null) return; // só na cena da viagem
        new GameObject("Historia: George Stephenson").AddComponent<ViagemStephenson>();
    }

    private void Start()
    {
        trem = FindFirstObjectByType<TrainInteraction>();
        Objetivos.Adicionar(FlagObjetivo, "Ler as páginas sobre George Stephenson");
        Atualizar(true);
    }

    private void Update()
    {
        // falas da viagem (uma vez cada, ficam salvas)
        if (trem != null && !Narrador.Falando)
        {
            float t = trem.PosicaoNoTrilho;
            for (int i = 0; i < Stephenson.NaViagem.Length; i++)
            {
                string flag = "viagem.stephenson." + i;
                if (t < Stephenson.NaViagem[i].ponto || GameFlags.Has(flag)) continue;
                GameFlags.Set(flag);
                // passou de vários pontos de uma vez (carregou um save adiantado): só a última fala
                bool proximaTambem = i + 1 < Stephenson.NaViagem.Length && t >= Stephenson.NaViagem[i + 1].ponto;
                if (!proximaTambem) Narrador.Falar(Stephenson.NaViagem[i].fala);
                break;
            }
        }
        Atualizar(false);
    }

    private void Atualizar(bool forcar)
    {
        int lidas = 0;
        for (int n = 1; n <= Stephenson.TotalPaginas; n++) if (GameFlags.Has(Stephenson.Flag(n))) lidas++;
        if (lidas == lidasAntes && !forcar) return;
        lidasAntes = lidas;

        if (lidas >= Stephenson.TotalPaginas)
        {
            Objetivos.Detalhe(FlagObjetivo, $"todas as {Stephenson.TotalPaginas} páginas lidas");
            if (!GameFlags.Has(FlagTodas))
            {
                GameFlags.Set(FlagTodas);
                Narrador.Falar("Nove páginas. A vida de um homem que ligou cidades com trilhos. Eu só preciso chegar no fim de um.");
                if (PlayerStats.Instance != null) PlayerStats.Instance.Acalmar(15f);
            }
        }
        else Objetivos.Detalhe(FlagObjetivo, $"páginas lidas: {lidas}/{Stephenson.TotalPaginas}   (estão nas casas)");
    }
}
