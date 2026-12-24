using Api.Features.Cadastros;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Investimentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Investimentos;

public sealed record DadosAtivo(
    string Nome,
    ClasseAtivo Classe,
    string? Codigo = null,
    string Moeda = Conta.MoedaPadrao,
    bool Arquivada = false,
    Guid? Id = null) : IDadosCadastro;

public sealed record AtivoResumo(Guid Id, long Rev, string Nome, ClasseAtivo Classe, string? Codigo, string Moeda, bool Arquivada) : IResumoCadastro;

public sealed class ServicoAtivos(FinancasContexto contexto, SessaoAtual sessao)
    : ServicoCadastro<Ativo, DadosAtivo, AtivoResumo>(contexto, sessao)
{
    public override bool PodeLer => Sessao.Nivel(Modulo.Investimentos) >= NivelAcesso.Leitura;

    protected override Modulo ModuloDono => Modulo.Investimentos;

    public override AtivoResumo Resumir(Ativo entidade) => new(
        entidade.Id, entidade.Rev, entidade.Nome, entidade.Classe, entidade.Codigo, entidade.Moeda, entidade.Arquivada);

    protected override async Task PreencherAsync(Ativo entidade, DadosAtivo dados, CancellationToken cancelamento)
    {
        var (classe, moeda) = (entidade.Classe, entidade.Moeda);
        entidade.Definir(dados.Codigo, dados.Classe, dados.Moeda);
        if (entidade.Codigo is { } codigo && await Contexto.Ativos.AnyAsync(a => a.Codigo == codigo && a.Id != entidade.Id, cancelamento))
        {
            throw ErroAplicacao.Conflito("codigo_repetido", "Já existe um investimento com este código");
        }

        if ((classe != entidade.Classe || moeda != entidade.Moeda) && await EmUsoAsync(entidade.Id, cancelamento))
        {
            throw ErroAplicacao.Conflito("em_uso", "Este investimento já tem operações. A classe e a moeda não podem mudar");
        }
    }

    protected override Task<bool> EmUsoAsync(Guid id, CancellationToken cancelamento) =>
        Contexto.Operacoes.AnyAsync(o => o.AtivoId == id, cancelamento);
}
