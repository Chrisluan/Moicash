using Api.Infra.Seguranca;
using Dados;
using Dominio.Cadastros;
using Dominio.Lancamentos;

namespace Api.Features.Cadastros;

public sealed record DadosContato(
    string Nome,
    TipoContato Tipo,
    string? Documento = null,
    string? Email = null,
    string? Telefone = null,
    bool Arquivada = false,
    Guid? Id = null) : IDadosCadastro;

public sealed record ContatoResumo(
    Guid Id,
    long Rev,
    string Nome,
    TipoContato Tipo,
    string? Documento,
    string? Email,
    string? Telefone,
    bool Arquivada) : IResumoCadastro;

public sealed class ServicoContatos(FinancasContexto contexto, SessaoAtual sessao)
    : ServicoCadastroMesclavel<Contato, DadosContato, ContatoResumo>(contexto, sessao)
{
    public override ContatoResumo Resumir(Contato entidade) => new(
        entidade.Id,
        entidade.Rev,
        entidade.Nome,
        entidade.Tipo,
        entidade.Documento,
        entidade.Email,
        entidade.Telefone,
        entidade.Arquivada);

    protected override Task PreencherAsync(Contato entidade, DadosContato dados, CancellationToken cancelamento)
    {
        entidade.Tipo = dados.Tipo;
        entidade.Documento = Documento.Normalizar(dados.Documento);
        entidade.Email = Contato.Opcional(dados.Email, Contato.TamanhoEmail);
        entidade.Telefone = Contato.Opcional(dados.Telefone, Contato.TamanhoTelefone);
        return Task.CompletedTask;
    }

    protected override IQueryable<Lancamento> UsadosPor(Guid id) => Contexto.Lancamentos.Where(l => l.ContatoId == id);

    protected override void Trocar(Lancamento lancamento, Guid origem, Guid destino) => lancamento.ContatoId = destino;
}
