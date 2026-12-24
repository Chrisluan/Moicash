using Api.Infra.Seguranca;
using Dados;
using Dominio.Cadastros;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Cadastros;

public sealed record DadosContato(
    string Nome,
    TipoContato Tipo,
    string? Documento = null,
    string? Email = null,
    string? Telefone = null,
    string? Endereco = null,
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
    string? Endereco,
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
        entidade.Endereco,
        entidade.Arquivada);

    protected override Task PreencherAsync(Contato entidade, DadosContato dados, CancellationToken cancelamento)
    {
        entidade.Tipo = dados.Tipo;
        entidade.Documento = Documento.Normalizar(dados.Documento);
        entidade.Email = Contato.Opcional(dados.Email, Contato.TamanhoEmail);
        entidade.Telefone = Contato.Opcional(dados.Telefone, Contato.TamanhoTelefone);
        entidade.Endereco = Contato.Opcional(dados.Endereco, Contato.TamanhoEndereco);
        return Task.CompletedTask;
    }

    protected override async Task<bool> EmUsoAsync(Guid id, CancellationToken cancelamento) =>
        await base.EmUsoAsync(id, cancelamento) || await Contexto.Propostas.AnyAsync(p => p.ContatoId == id, cancelamento);

    protected override async Task MoverAsync(Contato origem, Contato destino, CancellationToken cancelamento)
    {
        foreach (var proposta in await Contexto.Propostas.Where(p => p.ContatoId == origem.Id).ToListAsync(cancelamento))
        {
            proposta.ContatoId = destino.Id;
        }
    }

    protected override IQueryable<Lancamento> UsadosPor(Guid id) => Contexto.Lancamentos.Where(l => l.ContatoId == id);

    protected override void Trocar(Lancamento lancamento, Guid origem, Guid destino) => lancamento.ContatoId = destino;
}
