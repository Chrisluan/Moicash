using Dominio.Anexos;
using Dominio.Avisos;
using Dominio.Cadastros;
using Dominio.Cambios;
using Dominio.Cartoes;
using Dominio.Comum;
using Dominio.Importacoes;
using Dominio.Investimentos;
using Dominio.Lancamentos;
using Dominio.Metas;
using Dominio.Regras;
using Dominio.Transferencias;

namespace Api.Features.Copias;

public sealed record PreferenciaCopiada(
    IReadOnlyList<QuadroPainel> Painel,
    bool AvisarVencimentos,
    bool AvisarPorEmail,
    int AntecedenciaDias,
    int Hora);

public sealed class Copia
{
    public const int VersaoAtual = 1;
    public const string NomeDados = "dados.json";

    public int Versao { get; init; }

    public PreferenciaCopiada? Preferencia { get; init; }

    public List<Conta> Contas { get; init; } = [];

    public List<Categoria> Categorias { get; init; } = [];

    public List<Centro> Centros { get; init; } = [];

    public List<Projeto> Projetos { get; init; } = [];

    public List<Contato> Contatos { get; init; } = [];

    public List<Tag> Tags { get; init; } = [];

    public List<Cartao> Cartoes { get; init; } = [];

    public List<Fatura> Faturas { get; init; } = [];

    public List<Recorrencia> Recorrencias { get; init; } = [];

    public List<Lancamento> Lancamentos { get; init; } = [];

    public List<LancamentoItem> Itens { get; init; } = [];

    public List<LancamentoTag> TagsLancamento { get; init; } = [];

    public List<Meta> Metas { get; init; } = [];

    public List<Anexo> Anexos { get; init; } = [];

    public List<Importacao> Importacoes { get; init; } = [];

    public List<TransferenciaProgramada> Transferencias { get; init; } = [];

    public List<TransferenciaGerada> TransferenciasGeradas { get; init; } = [];

    public List<RegraClassificacao> Regras { get; init; } = [];

    public List<Cambio> Cambios { get; init; } = [];

    public List<Ativo> Ativos { get; init; } = [];

    public List<Operacao> Operacoes { get; init; } = [];

    public List<Cotacao> Cotacoes { get; init; } = [];

    public List<AlvoAlocacao> Alvos { get; init; } = [];

    public IEnumerable<IReadOnlyList<IDoTenant>> Listas() =>
    [
        Contas, Categorias, Centros, Projetos, Contatos, Tags, Cartoes, Faturas, Recorrencias, Lancamentos, Itens, TagsLancamento,
        Metas, Anexos, Importacoes, Transferencias, TransferenciasGeradas, Regras,
        Cambios, Ativos, Operacoes, Cotacoes, Alvos,
    ];

    public static string NomeAnexo(Guid id) => $"anexos/{id}";
}

public sealed record ResultadoRestauracao(int Lancamentos, int Cadastros, int Recorrencias, int Anexos, int JaExistiam);
