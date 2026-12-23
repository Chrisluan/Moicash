using Dominio.Comum;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace Api.Infra.Web;

public sealed class TratadorErros(IProblemDetailsService problemas) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (Traduzir(exception) is not { } erro)
        {
            return false;
        }

        var status = StatusDe(erro.Tipo);
        httpContext.Response.StatusCode = status;
        return await problemas.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = erro.Message,
                Extensions = { ["codigo"] = erro.Codigo },
            },
        });
    }

    public static ErroAplicacao? Traduzir(Exception erro) => erro switch
    {
        ErroAplicacao aplicacao => aplicacao,
        DbUpdateConcurrencyException => ErroAplicacao.RevDivergente(),
        DbUpdateException { InnerException: MySqlException { ErrorCode: MySqlErrorCode.DuplicateKeyEntry } } =>
            ErroAplicacao.Conflito("duplicado", "Já existe um registro igual"),
        _ => null,
    };

    public static string CodigoPadrao(int? status) => status switch
    {
        StatusCodes.Status400BadRequest => "requisicao_invalida",
        StatusCodes.Status401Unauthorized => "nao_autenticado",
        StatusCodes.Status403Forbidden => "sem_permissao",
        StatusCodes.Status404NotFound => "nao_encontrado",
        StatusCodes.Status429TooManyRequests => "muitas_tentativas",
        _ => "erro_interno",
    };

    private static int StatusDe(TipoErro tipo) => tipo switch
    {
        TipoErro.Invalido => StatusCodes.Status400BadRequest,
        TipoErro.NaoAutenticado => StatusCodes.Status401Unauthorized,
        TipoErro.Proibido => StatusCodes.Status403Forbidden,
        TipoErro.NaoEncontrado => StatusCodes.Status404NotFound,
        TipoErro.Conflito => StatusCodes.Status409Conflict,
        TipoErro.RevDivergente => StatusCodes.Status412PreconditionFailed,
        TipoErro.RevAusente => StatusCodes.Status428PreconditionRequired,
        TipoErro.MuitasTentativas => StatusCodes.Status429TooManyRequests,
        TipoErro.Indisponivel => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status500InternalServerError,
    };
}
