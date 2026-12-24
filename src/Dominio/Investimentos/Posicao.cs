using Dominio.Comum;

namespace Dominio.Investimentos;

public readonly record struct Montante(decimal Original, decimal Reais)
{
    public static Montante operator +(Montante a, Montante b) => new(a.Original + b.Original, a.Reais + b.Reais);

    public static Montante operator -(Montante a, Montante b) => new(a.Original - b.Original, a.Reais - b.Reais);

    public static Montante operator *(Montante a, decimal fator) => new(a.Original * fator, a.Reais * fator);

    public static Montante De(long centavos, decimal cambio) => new(centavos, centavos * cambio);
}

public sealed record ResultadoOperacao(
    Guid AtivoId,
    ClasseAtivo Classe,
    DateOnly Data,
    bool DayTrade,
    long AlienadoCentavos,
    long ResultadoCentavos);

public sealed class Posicao
{
    private readonly Ativo ativo;
    private readonly List<ResultadoOperacao> resultados = [];

    private Posicao(Ativo ativo) => this.ativo = ativo;

    public decimal Quantidade { get; private set; }

    public Montante Custo { get; private set; }

    public IReadOnlyList<ResultadoOperacao> Resultados => resultados;

    public static Posicao Calcular(Ativo ativo, IEnumerable<Operacao> operacoes, DateOnly? ate = null)
    {
        var posicao = new Posicao(ativo);
        foreach (var dia in operacoes.Where(o => !o.Provento && (ate == null || o.Data <= ate)).GroupBy(o => o.Data).OrderBy(g => g.Key))
        {
            posicao.Processar(dia.OrderBy(o => o.CriadoEm).ThenBy(o => o.Id).ToList());
        }

        return posicao;
    }

    private void Processar(List<Operacao> dia)
    {
        foreach (var evento in dia.Where(o => o.Tipo is TipoOperacao.Desdobramento or TipoOperacao.Bonificacao))
        {
            Ajustar(evento);
        }

        var negocios = dia
            .Where(o => o.Tipo is TipoOperacao.Compra or TipoOperacao.Venda)
            .GroupBy(o => o.Instituicao?.ToUpperInvariant())
            .SelectMany(CasarDayTrade)
            .Where(n => n.Quantidade > 0)
            .ToList();
        foreach (var compra in negocios.Where(n => n.Compra))
        {
            Comprar(compra);
        }

        foreach (var venda in negocios.Where(n => !n.Compra))
        {
            Vender(venda);
        }

        foreach (var fim in dia.Where(o => o.Tipo is TipoOperacao.Vencimento or TipoOperacao.Exercicio))
        {
            Encerrar(fim);
        }
    }

    private List<Negocio> CasarDayTrade(IEnumerable<Operacao> operacoes)
    {
        var negocios = operacoes.Select(o => new Negocio(o)).ToList();
        if (!ativo.EmBolsa)
        {
            return negocios;
        }

        var compras = new Queue<Negocio>(negocios.Where(n => n.Compra));
        var vendas = new Queue<Negocio>(negocios.Where(n => !n.Compra));
        while (compras.TryPeek(out var compra) && vendas.TryPeek(out var venda))
        {
            var quantidade = Math.Min(compra.Quantidade, venda.Quantidade);
            var alienado = venda.Alienado(quantidade);
            Registrar(venda.Data, true, alienado, venda.Tirar(quantidade) - compra.Tirar(quantidade));
            if (compra.Quantidade == 0)
            {
                compras.Dequeue();
            }

            if (venda.Quantidade == 0)
            {
                vendas.Dequeue();
            }
        }

        return negocios;
    }

    private void Comprar(Negocio compra)
    {
        if (Quantidade < 0)
        {
            var fechada = Math.Min(compra.Quantidade, -Quantidade);
            var premio = Custo * (fechada / Quantidade);
            Baixar(-fechada);
            Registrar(compra.Data, false, 0, premio - compra.Tirar(fechada));
        }

        Quantidade += compra.Quantidade;
        Custo += compra.Total;
    }

    private void Vender(Negocio venda)
    {
        if (Quantidade > 0)
        {
            var fechada = Math.Min(venda.Quantidade, Quantidade);
            var custo = Custo * (fechada / Quantidade);
            Baixar(fechada);
            var alienado = venda.Alienado(fechada);
            Registrar(venda.Data, false, alienado, venda.Tirar(fechada) - custo);
        }

        if (venda.Quantidade > 0 && ativo.Classe != ClasseAtivo.Opcao)
        {
            throw Insuficiente();
        }

        Quantidade -= venda.Quantidade;
        Custo -= venda.Total;
    }

    private void Ajustar(Operacao evento)
    {
        if (evento.Tipo == TipoOperacao.Desdobramento)
        {
            Quantidade = Numero.Limitar(Quantidade * evento.Quantidade);
            return;
        }

        if (Quantidade <= 0)
        {
            throw Insuficiente();
        }

        Quantidade += evento.Quantidade;
        Custo += Montante.De(evento.ValorCentavos + evento.CustosCentavos, evento.Cambio);
    }

    private void Encerrar(Operacao fim)
    {
        if (fim.Quantidade > Math.Abs(Quantidade))
        {
            throw Insuficiente();
        }

        var fechada = fim.Quantidade * Math.Sign(Quantidade);
        var custo = Custo * (fechada / Quantidade);
        Baixar(fechada);
        if (fim.Tipo == TipoOperacao.Vencimento)
        {
            Registrar(fim.Data, false, 0, default(Montante) - custo);
        }
    }

    private void Baixar(decimal quantidade)
    {
        Custo -= Custo * (quantidade / Quantidade);
        Quantidade -= quantidade;
        if (Quantidade == 0)
        {
            Custo = default;
        }
    }

    private void Registrar(DateOnly data, bool dayTrade, long alienado, Montante resultado) =>
        resultados.Add(new ResultadoOperacao(ativo.Id, ativo.Classe, data, dayTrade, alienado, Numero.Centavos(resultado.Reais)));

    private ErroAplicacao Insuficiente() => ErroAplicacao.Invalido(
        "quantidade_insuficiente", $"A quantidade de {ativo.Codigo ?? ativo.Nome} fica menor que zero. Registre antes a compra ou confira as datas");

    private sealed class Negocio(Operacao operacao)
    {
        private readonly decimal bruto = operacao.ValorCentavos * operacao.Cambio / operacao.Quantidade;

        public bool Compra { get; } = operacao.Tipo == TipoOperacao.Compra;

        public DateOnly Data => operacao.Data;

        public decimal Quantidade { get; private set; } = operacao.Quantidade;

        public Montante Total { get; private set; } = Montante.De(
            operacao.ValorCentavos + (operacao.Tipo == TipoOperacao.Compra ? operacao.CustosCentavos : -operacao.CustosCentavos), operacao.Cambio);

        public long Alienado(decimal quantidade) => Numero.Centavos(bruto * quantidade);

        public Montante Tirar(decimal quantidade)
        {
            var parte = quantidade == Quantidade ? Total : Total * (quantidade / Quantidade);
            Quantidade -= quantidade;
            Total -= parte;
            return parte;
        }
    }
}
