using Dominio.Cadastros;
using Dominio.Comum;

namespace Dominio.Investimentos;

public enum TipoOperacao
{
    Compra,
    Venda,
    Dividendo,
    Jcp,
    Rendimento,
    Desdobramento,
    Bonificacao,
    Vencimento,
    Exercicio,
}

public sealed class Operacao : EntidadeTenant
{
    public const int TamanhoInstituicao = 60;
    public const long MaximoCentavos = 9_999_999_999_999;

    public Guid AtivoId { get; set; }

    public TipoOperacao Tipo { get; set; }

    public DateOnly Data { get; set; }

    public decimal Quantidade { get; set; }

    public long ValorCentavos { get; set; }

    public long CustosCentavos { get; set; }

    public long ImpostoRetidoCentavos { get; set; }

    public decimal Cambio { get; set; } = 1m;

    public string? Instituicao { get; set; }

    public bool Provento => Tipo is TipoOperacao.Dividendo or TipoOperacao.Jcp or TipoOperacao.Rendimento;

    public void Definir(
        Ativo ativo,
        TipoOperacao tipo,
        DateOnly data,
        string? quantidade,
        long valor,
        long custos,
        long impostoRetido,
        decimal cambio,
        string? instituicao)
    {
        (AtivoId, Tipo, Data, Cambio) = (ativo.Id, tipo, data, cambio);
        Quantidade = Provento ? 0m : Numero.Ler(quantidade);
        (ValorCentavos, CustosCentavos, ImpostoRetidoCentavos) = (valor, custos, impostoRetido);
        Instituicao = Contato.Opcional(instituicao, TamanhoInstituicao);
        if (tipo is TipoOperacao.Vencimento or TipoOperacao.Exercicio && ativo.Classe != ClasseAtivo.Opcao)
        {
            throw ErroAplicacao.Invalido("tipo_invalido", "Vencimento e exercício valem só para opções");
        }

        var semValor = tipo is TipoOperacao.Desdobramento or TipoOperacao.Vencimento or TipoOperacao.Exercicio;
        if (valor < 0 || custos < 0 || impostoRetido < 0 || valor > MaximoCentavos || custos > MaximoCentavos || impostoRetido > MaximoCentavos
            || (semValor ? valor + custos + impostoRetido != 0 : valor == 0 && tipo != TipoOperacao.Bonificacao))
        {
            throw ErroAplicacao.Invalido("valor_invalido", semValor ? "Este tipo de operação não tem valor" : "Confira o valor, os custos e o imposto");
        }

        if (tipo == TipoOperacao.Venda && custos > valor)
        {
            throw ErroAplicacao.Invalido("valor_invalido", "Os custos não podem passar do valor da venda");
        }
    }
}
