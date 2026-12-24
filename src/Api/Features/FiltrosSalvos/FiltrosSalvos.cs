using Api.Features.Cadastros;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.FiltrosSalvos;

namespace Api.Features.FiltrosSalvos;

public sealed record DadosFiltro(string Nome, string Consulta, bool Arquivada = false, Guid? Id = null) : IDadosCadastro;

public sealed record FiltroResumo(Guid Id, long Rev, string Nome, string Consulta, bool Arquivada) : IResumoCadastro;

public sealed class ServicoFiltros(FinancasContexto contexto, SessaoAtual sessao)
    : ServicoCadastro<FiltroSalvo, DadosFiltro, FiltroResumo>(contexto, sessao)
{
    protected override Modulo ModuloDono => Modulo.Lancamentos;

    public override FiltroResumo Resumir(FiltroSalvo entidade) =>
        new(entidade.Id, entidade.Rev, entidade.Nome, entidade.Consulta, entidade.Arquivada);

    protected override Task<bool> EmUsoAsync(Guid id, CancellationToken cancelamento) => Task.FromResult(false);

    protected override Task PreencherAsync(FiltroSalvo entidade, DadosFiltro dados, CancellationToken cancelamento)
    {
        entidade.Definir(dados.Consulta);
        return Task.CompletedTask;
    }
}
