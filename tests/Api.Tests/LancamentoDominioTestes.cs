using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Lancamentos;

namespace Api.Tests;

public sealed class LancamentoDominioTestes
{
    private static readonly DateOnly Hoje = new(2027, 1, 20);
    private static readonly DateTime Agora = new(2027, 1, 20, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Origem = Guid.CreateVersion7();
    private static readonly Guid Destino = Guid.CreateVersion7();

    [Fact]
    public void CabecalhoEhASomaDosItens()
    {
        var lancamento = Novo(new(TipoItem.Receita, 500_000), new(TipoItem.Despesa, -45_050));

        Assert.Equal(454_950, lancamento.ValorCentavos);

        lancamento.Aplicar(Modelo(new ModeloItem(TipoItem.Receita, 100)), Agora);

        Assert.Equal(100, lancamento.ValorCentavos);
        Assert.Single(lancamento.ItensAtivos);
        Assert.Equal(2, lancamento.Itens.Count);
    }

    [Theory]
    [InlineData(10_000, 3, 3_334, 3_333)]
    [InlineData(-10_000, 3, -3_334, -3_333)]
    [InlineData(-9_000, 3, -3_000, -3_000)]
    [InlineData(100, 7, 16, 14)]
    public void SobraDeCentavosVaiNaPrimeiraParcela(long total, int parcelas, long primeira, long demais)
    {
        var valores = Enumerable.Range(1, parcelas).Select(seq => Parcelamento.Valor(total, seq, parcelas)).ToList();

        Assert.Equal(primeira, valores[0]);
        Assert.All(valores.Skip(1), valor => Assert.Equal(demais, valor));
        Assert.Equal(total, valores.Sum());
    }

    [Fact]
    public void ValorMenorQueUmCentavoPorParcelaEhRecusado() =>
        Assert.Equal("valor_insuficiente", Assert.Throws<ErroAplicacao>(() => Parcelamento.Valor(-5, 1, 6)).Codigo);

    [Fact]
    public void Dia31CaiNoUltimoDiaEVoltaAo31()
    {
        var recorrencia = Serie(new DateOnly(2027, 1, 31), Frequencia.Mensal);

        Assert.Equal(
            [new(2027, 1, 31), new(2027, 2, 28), new(2027, 3, 31), new(2027, 4, 30), new(2027, 5, 31)],
            Enumerable.Range(1, 5).Select(recorrencia.DataDe));
    }

    [Theory]
    [InlineData(AjusteFimDeSemana.Manter, 16)]
    [InlineData(AjusteFimDeSemana.Antecipar, 15)]
    [InlineData(AjusteFimDeSemana.Adiar, 18)]
    public void SabadoSegueOAjusteEscolhido(AjusteFimDeSemana ajuste, int dia) =>
        Assert.Equal(new DateOnly(2027, 1, dia), Calendario.Ajustar(new DateOnly(2027, 1, 16), ajuste));

    [Fact]
    public void FixaCobre24MesesEContinuaDeOndeParou()
    {
        var recorrencia = Serie(new DateOnly(2027, 1, 20), Frequencia.Mensal);

        Assert.Equal(25, recorrencia.Avancar(Hoje).Count());
        Assert.Empty(recorrencia.Avancar(Hoje));
        Assert.Equal([26], recorrencia.Avancar(Hoje.AddMonths(1)));
        Assert.Equal(new DateOnly(2029, 2, 20), recorrencia.DataDe(26));
    }

    [Fact]
    public void ReancorarMudaDatasMantendoASequencia()
    {
        var recorrencia = Serie(new DateOnly(2027, 1, 10), Frequencia.Mensal);
        recorrencia.Reancorar(3, new DateOnly(2027, 3, 25), new DateOnly(2027, 3, 1));

        Assert.Equal(new DateOnly(2027, 4, 25), recorrencia.DataDe(4));
        Assert.Equal(new DateOnly(2027, 1, 25), recorrencia.DataDe(1));
        Assert.Equal(new DateOnly(2027, 5, 1), recorrencia.CompetenciaDe(5));
    }

    [Fact]
    public void StatusEhDerivadoPelaPrecedencia()
    {
        var lancamento = Novo(new ModeloItem(TipoItem.Despesa, -100));
        lancamento.Datar(Hoje, Hoje);
        Assert.Equal(StatusLancamento.Agendado, lancamento.Status(Hoje));
        Assert.Equal(StatusLancamento.Pendente, lancamento.Status(Hoje.AddDays(1)));

        lancamento.Efetivar(Hoje, Hoje, Agora);
        Assert.Equal(StatusLancamento.Confirmado, lancamento.Status(Hoje.AddDays(1)));

        lancamento.Conciliar(Origem, Agora);
        Assert.Equal(StatusLancamento.Conciliado, lancamento.Status(Hoje));
    }

    [Fact]
    public void EstornoInverteOrigemEDestinoESoAceitaConfirmado()
    {
        var lancamento = Novo(new ModeloItem(TipoItem.Transferencia, -700, ContaDestinoId: Destino, ValorDestinoCentavos: 700));
        Assert.Throws<ErroAplicacao>(() => lancamento.Estornar(Guid.CreateVersion7(), Hoje, Hoje, Agora));

        lancamento.Efetivar(Hoje, Hoje, Agora);
        var estorno = lancamento.Estornar(Guid.CreateVersion7(), Hoje, Hoje, Agora);

        Assert.Equal(700, estorno.ValorCentavos);
        Assert.Equal(-700, estorno.ItensAtivos.Single().ValorDestinoCentavos);
        Assert.Equal(lancamento.Id, estorno.EstornoDeId);
        Assert.Throws<ErroAplicacao>(() => lancamento.Estornar(Guid.CreateVersion7(), Hoje, Hoje, Agora));
        Assert.Throws<ErroAplicacao>(estorno.ExigirEditavel);
    }

    [Theory]
    [InlineData(TipoItem.Receita, -1, "sinal_invalido")]
    [InlineData(TipoItem.Despesa, 1, "sinal_invalido")]
    [InlineData(TipoItem.Despesa, 0, "valor_invalido")]
    [InlineData(TipoItem.Transferencia, -1, "destino_invalido")]
    public void ItemInvalidoEhRecusado(TipoItem tipo, long valor, string codigo) =>
        Assert.Equal(codigo, Assert.Throws<ErroAplicacao>(() => Modelo(new ModeloItem(tipo, valor)).Validar()).Codigo);

    [Fact]
    public void TransferenciaExigeOutraContaEValorNaOutraMoeda()
    {
        var propria = Modelo(new ModeloItem(TipoItem.Transferencia, -1, ContaDestinoId: Origem));
        var valida = Modelo(new ModeloItem(TipoItem.Transferencia, -500, ContaDestinoId: Destino));
        var reais = new Dictionary<Guid, string> { [Origem] = "BRL", [Destino] = "BRL" };
        var dolares = new Dictionary<Guid, string> { [Origem] = "BRL", [Destino] = "USD" };

        Assert.Equal("destino_igual_origem", Assert.Throws<ErroAplicacao>(propria.Validar).Codigo);
        Assert.Equal(500, valida.ComDestinos(reais).Itens[0].ValorDestinoCentavos);
        Assert.Equal("valor_destino_ausente", Assert.Throws<ErroAplicacao>(() => valida.ComDestinos(dolares)).Codigo);
    }

    [Theory]
    [InlineData("529.982.247-25", "52998224725")]
    [InlineData("11.222.333/0001-81", "11222333000181")]
    [InlineData("12.abc.345/01de-35", "12ABC34501DE35")]
    [InlineData(" ", null)]
    public void DocumentoValidoEhNormalizado(string entrada, string? esperado) =>
        Assert.Equal(esperado, Documento.Normalizar(entrada));

    [Theory]
    [InlineData("111.111.111-11")]
    [InlineData("529.982.247-24")]
    [InlineData("12.ABC.345/01DE-36")]
    [InlineData("123")]
    public void DocumentoInvalidoEhRecusado(string entrada) =>
        Assert.Throws<ErroAplicacao>(() => Documento.Normalizar(entrada));

    [Fact]
    public void CategoriaNaoFicaDentroDeDescendente()
    {
        var (avo, mae, filha) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        var pais = new Dictionary<Guid, Guid?> { [avo] = null, [mae] = avo, [filha] = mae };

        Assert.Throws<ErroAplicacao>(() => Categoria.ExigirSemCiclo(avo, filha, pais));
        Categoria.ExigirSemCiclo(filha, avo, pais);
        Assert.Equal([mae, filha], Categoria.ComDescendentes(mae, pais));
    }

    private static Recorrencia Serie(DateOnly inicio, Frequencia frequencia) => new()
    {
        Tipo = TipoRecorrencia.Fixa,
        Frequencia = frequencia,
        Ancora = inicio,
        AncoraCompetencia = inicio,
    };

    private static ModeloLancamento Modelo(params ModeloItem[] itens) => new(Origem, "Teste", itens, null, null, null, []);

    private static Lancamento Novo(params ModeloItem[] itens)
    {
        var lancamento = new Lancamento { TenantId = Guid.CreateVersion7(), Id = Guid.CreateVersion7() };
        lancamento.Aplicar(Modelo(itens), Agora);
        return lancamento;
    }
}
