using Api.Features.Auditoria;
using Api.Features.Autenticacao;
using Api.Features.Cadastros;
using Api.Features.Cartoes;
using Api.Features.MinhaConta;
using Api.Features.Espacos;
using Api.Features.Lancamentos;
using Api.Features.Membros;
using Api.Features.Sincronizacao;
using Api.Infra;
using Dominio.Cadastros;

namespace Api.Features;

public static class Registro
{
    public static void AdicionarFeatures(this IServiceCollection servicos)
    {
        servicos.AddScoped<ServicoCredenciais>();
        servicos.AddScoped<ServicoTokensUsuario>();
        servicos.AddScoped<ServicoAutenticacao>();
        servicos.AddScoped<ServicoConta>();
        servicos.AddScoped<ServicoEspacos>();
        servicos.AddScoped<ServicoMembros>();
        servicos.AddScoped<ServicoConvites>();
        servicos.AddScoped<ServicoAuditoria>();
        servicos.AddScoped<CalendarioTenant>();
        servicos.AddScoped<ServicoContas>();
        servicos.AddScoped<ServicoCategorias>();
        servicos.AddScoped<ServicoCentros>();
        servicos.AddScoped<ServicoProjetos>();
        servicos.AddScoped<ServicoContatos>();
        servicos.AddScoped<ServicoTags>();
        servicos.AddScoped<ValidadorLancamento>();
        servicos.AddScoped<AcervoLancamentos>();
        servicos.AddScoped<GeradorSeries>();
        servicos.AddScoped<AtribuidorFaturas>();
        servicos.AddScoped<ServicoQuadros>();
        servicos.AddScoped<ServicoCartoes>();
        servicos.AddScoped<ServicoFaturas>();
        servicos.AddScoped<ServicoLancamentos>();
        servicos.AddScoped<ServicoSituacao>();
        servicos.AddScoped<ServicoLote>();
        servicos.AddScoped<ServicoExtrato>();
        servicos.AddSingleton<CompletadorSeries>();
        servicos.AddHostedService<TrabalhoSeries>();
        servicos.AddScoped<ServicoSync>();
        servicos.AddScoped<IEntidadeSync, CadastroSync<ServicoContas, Conta, DadosConta, ContaResumo>>();
        servicos.AddScoped<IEntidadeSync, CadastroSync<ServicoCategorias, Categoria, DadosCategoria, CategoriaResumo>>();
        servicos.AddScoped<IEntidadeSync, CadastroSync<ServicoCentros, Centro, DadosCentro, CentroResumo>>();
        servicos.AddScoped<IEntidadeSync, CadastroSync<ServicoProjetos, Projeto, DadosProjeto, ProjetoResumo>>();
        servicos.AddScoped<IEntidadeSync, CadastroSync<ServicoContatos, Contato, DadosContato, ContatoResumo>>();
        servicos.AddScoped<IEntidadeSync, CadastroSync<ServicoTags, Tag, DadosTag, TagResumo>>();
        servicos.AddScoped<IEntidadeSync, CartaoSync>();
        servicos.AddScoped<IEntidadeSync, FaturaSync>();
        servicos.AddScoped<IEntidadeSync, LancamentoSync>();
        servicos.AddScoped<IEntidadeSync, MembroSync>();
    }

    public static void MapearFeatures(this WebApplication app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();
        api.MapearAutenticacao();
        api.MapearConta();
        api.MapearEspacos();
        api.MapearMembros();
        api.MapearAuditoria();
        api.MapearCadastros();
        api.MapearCartoes();
        api.MapearLancamentos();
        api.MapearSincronizacao();
    }
}
