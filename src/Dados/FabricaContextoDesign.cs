using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Dados;

public sealed class FabricaContextoDesign : IDesignTimeDbContextFactory<FinancasContexto>
{
    private const string ConexaoSomenteDesign = "Server=127.0.0.1;Database=design";

    public FinancasContexto CreateDbContext(string[] args)
    {
        var opcoes = new DbContextOptionsBuilder<FinancasContexto>();
        opcoes.UsarMySqlFinancas(ConexaoSomenteDesign);
        return new FinancasContexto(opcoes.Options, new ContextoAtual());
    }
}
