using Api.Features.Administracao;
using Api.Features.Anexos;
using Api.Features.Auditoria;
using Api.Features.Autenticacao;
using Api.Features.Avisos;
using Api.Features.Cadastros;
using Api.Features.Cambios;
using Api.Features.Cartoes;
using Api.Features.MinhaConta;
using Api.Features.Consultas;
using Api.Features.Copias;
using Api.Features.Espacos;
using Api.Features.Fechamentos;
using Api.Features.FiltrosSalvos;
using Api.Features.Fiscal;
using Api.Features.Ia;
using Api.Features.Importacoes;
using Api.Features.Investimentos;
using Api.Features.Lancamentos;
using Api.Features.Membros;
using Api.Features.Metas;
using Api.Features.Negocio;
using Api.Features.Planos;
using Api.Features.Recibos;
using Api.Features.Regras;
using Api.Features.Relatorios;
using Api.Features.Sincronizacao;
using Api.Features.Transferencias;
using Api.Infra;
using Api.Infra.Seguranca;
using Api.Infra.Trabalhos;
using Dominio.Cadastros;
using Dominio.Metas;
using Dominio.FiltrosSalvos;
using Dominio.Regras;
using Dominio.Transferencias;

namespace Api.Features;

public static class Registro
{
    public static void AdicionarFeatures(this IServiceCollection servicos)
    {
        servicos.AddScoped<ServicoCredenciais>();
        servicos.AddScoped<ServicoTokensUsuario>();
        servicos.AddScoped<ServicoAutenticacao>();
        servicos.AddScoped<ServicoConta>();
        servicos.AddScoped<Administradores>();
        servicos.AddScoped<ConsultasAdministrador>();
        servicos.AddScoped<ServicoAdministracao>();
        servicos.AddScoped<ServicoPlano>();
        servicos.AddScoped<ExclusaoDados>();
        servicos.AddScoped<ServicoExclusaoConta>();
        servicos.AddScoped<ServicoCambios>();
        servicos.AddScoped<ServicoRecibos>();
        servicos.AddScoped<ServicoCarneLeao>();
        servicos.AdicionarConsultas();
        servicos.AdicionarInvestimentos();
        servicos.AdicionarIa();
        servicos.AddScoped<ServicoResultados>();
        servicos.AddScoped<ServicoContabil>();
        servicos.AddScoped<ServicoCenarios>();
        servicos.AddScoped<ServicoPropostas>();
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
        servicos.AddScoped<ServicoConciliacao>();
        servicos.AddScoped<ServicoFechamento>();
        servicos.AddScoped<ServicoRegras>();
        servicos.AddScoped<ServicoFiltros>();
        servicos.AddScoped<ServicoAnexos>();
        servicos.AddScoped<EsquemaCopia>();
        servicos.AddScoped<LeitorCopia>();
        servicos.AddScoped<ServicoCopia>();
        servicos.AddScoped<ServicoRestauracao>();
        servicos.AddScoped<ServicoPrevia>();
        servicos.AddScoped<ServicoImportacao>();
        servicos.AddScoped<ServicoTransferencias>();
        servicos.AddScoped<PrevisaoTransferencias>();
        servicos.AddScoped<ServicoAplicacao>();
        servicos.AddScoped<ServicoMetas>();
        servicos.AddScoped<ServicoAcompanhamento>();
        servicos.AddScoped<RegistrosFinanceiros>();
        servicos.AddScoped<NomesCadastros>();
        servicos.AddScoped<ServicoRelatorios>();
        servicos.AddScoped<ServicoFluxo>();
        servicos.AddScoped<ServicoSimulacao>();
        servicos.AddScoped<ServicoPendencias>();
        servicos.AddScoped<ServicoExportacao>();
        servicos.AddScoped<ServicoPreferencias>();
        servicos.AddScoped<ServicoNotificacoes>();
        servicos.AddScoped<GeradorLembretes>();
        servicos.AdicionarRotina<CompletadorSeries>();
        servicos.AdicionarRotina<RotinaLembretes>();
        servicos.AdicionarRotina<LimpezaAnexos>();
        servicos.AdicionarRotina<RotinaIndices>();
        servicos.AddHostedService<TrabalhoRotinas>();
        servicos.AddScoped<ServicoSync>();
        servicos.AddScoped<IEntidadeSync, CadastroSync<ServicoContas, Conta, DadosConta, ContaResumo>>();
        servicos.AddScoped<IEntidadeSync, CadastroSync<ServicoCategorias, Categoria, DadosCategoria, CategoriaResumo>>();
        servicos.AddScoped<IEntidadeSync, CadastroSync<ServicoCentros, Centro, DadosCentro, CentroResumo>>();
        servicos.AddScoped<IEntidadeSync, CadastroSync<ServicoProjetos, Projeto, DadosProjeto, ProjetoResumo>>();
        servicos.AddScoped<IEntidadeSync, CadastroSync<ServicoContatos, Contato, DadosContato, ContatoResumo>>();
        servicos.AddScoped<IEntidadeSync, CadastroSync<ServicoTags, Tag, DadosTag, TagResumo>>();
        servicos.AddScoped<IEntidadeSync, CadastroSync<ServicoMetas, Meta, DadosMeta, MetaResumo>>();
        servicos.AddScoped<IEntidadeSync, CadastroSync<ServicoTransferencias, TransferenciaProgramada, DadosTransferencia, TransferenciaResumo>>();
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
        api.MapearAdministracao();
        api.MapearPlano();
        api.MapearCambios();
        api.MapearRecibos();
        api.MapearFiscal();
        api.MapearNegocio();
        api.MapearConsultas();
        api.MapearInvestimentos();
        api.MapearEspacos();
        api.MapearMembros();
        api.MapearAuditoria();
        api.MapearCadastros();
        api.MapearCartoes();
        api.MapearLancamentos();
        api.MapearAnexos();
        api.MapearCopias();
        api.MapearImportacoes();
        api.MapearFechamentos();
        api.MapearCadastro<ServicoRegras, RegraClassificacao, DadosRegra, RegraResumo>("regras");
        api.MapearCadastro<ServicoFiltros, FiltroSalvo, DadosFiltro, FiltroResumo>("filtros");
        api.MapearTransferencias();
        api.MapearMetas();
        api.MapearRelatorios();
        api.MapearIa();
        api.MapearAvisos();
        api.MapearSincronizacao();
    }

    private static void AdicionarRotina<T>(this IServiceCollection servicos)
        where T : Rotina
    {
        servicos.AddSingleton<T>();
        servicos.AddSingleton<Rotina>(s => s.GetRequiredService<T>());
    }
}
