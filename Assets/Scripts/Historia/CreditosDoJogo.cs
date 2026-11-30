/// <summary>
/// Os nomes que sobem nos créditos do final. Edite aqui: equipe e os assets usados.
/// Os autores foram conferidos nas páginas de onde os assets vêm (itch.io, Asset Store, readmes);
/// quando não deu para confirmar, fica só o nome do asset.
/// </summary>
public static class CreditosDoJogo
{
    public static readonly string[] Equipe =
    {
        "Calebe Vaine",
        "Thiago Luiz",
        "Miguel Ferreira Vargas",
    };

    public static readonly (string secao, string[] itens)[] Assets =
    {
        ("PERSONAGENS", new[]
        {
            "Characters PSX",
            "male_casual (corpo do Cândido)",
        }),
        ("CENÁRIO E OBJETOS", new[]
        {
            "Low Poly Home Set - VNB-Leo",
            "PSX Derelict Furniture - Daniel Jurys",
            "Retro PSX Street Furniture - kkryy",
            "Tambo Minimarket (PS1 Environment) - McPato",
            "Retro Nature Pack - ElegantCrow",
            "Old Russian House",
            "Old Stash House",
            "Low Poly Stylized Plants Pack",
        }),
        ("ARMAS E FERRAMENTAS", new[]
        {
            "Retro Weapons Pack",
            "Facas (Knife 001-004)",
            "Fire Axe",
            "Coal (pedra de carvão)",
        }),
        ("EFEITOS, CÉU E PROGRAMAÇÃO", new[]
        {
            "AllSky Free - rpgwhitelock",
            "Free Smoke Effects Pack - msVFX",
            "Quick Outline - Chris Nolet",
            "Easy Collider - Mystery Studio",
            "Starter Assets - Unity Technologies",
        }),
        ("INTERFACE", new[]
        {
            "Fonte VCR OSD Mono - Riciery Leal",
            "Cursor Pack - Kenney",
        }),
        ("MÚSICA", new[]
        {
            "Trilha gerada pelo próprio jogo (TrilhaSonora)",
        }),
        ("HISTÓRIA", new[]
        {
            "Textos sobre George Stephenson baseados na biografia dele:",
            "Wylam, Killingworth, Stockton-Darlington, Rainhill e Liverpool-Manchester",
        }),
    };
}
