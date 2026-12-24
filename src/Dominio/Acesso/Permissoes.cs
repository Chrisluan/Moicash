namespace Dominio.Acesso;

public enum Papel
{
    Dono,
    Admin,
    Editor,
    Leitor,
    Personalizado,
}

public enum Modulo
{
    Lancamentos,
    Cadastros,
    Cartoes,
    Metas,
    Relatorios,
    Ferramentas,
    Investimentos,
}

public enum NivelAcesso
{
    Nenhum,
    Leitura,
    Escrita,
}

public static class Permissoes
{
    public static NivelAcesso Nivel(Papel papel, IReadOnlyDictionary<Modulo, NivelAcesso> personalizadas, Modulo modulo) =>
        papel switch
        {
            Papel.Dono or Papel.Admin or Papel.Editor => NivelAcesso.Escrita,
            Papel.Leitor => NivelAcesso.Leitura,
            _ => personalizadas.GetValueOrDefault(modulo, NivelAcesso.Nenhum),
        };

    public static bool Administra(Papel papel) => papel is Papel.Dono or Papel.Admin;

    public static bool PodeAtribuir(Papel autor, Papel alvo) =>
        autor == Papel.Dono || (autor == Papel.Admin && alvo != Papel.Dono);
}
