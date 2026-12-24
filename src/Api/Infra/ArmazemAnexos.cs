namespace Api.Infra;

public sealed class ArmazemAnexos(string pastaDados)
{
    private readonly string raiz = Path.Combine(pastaDados, "anexos");

    public async Task GravarAsync(Guid tenantId, Guid id, Stream conteudo, CancellationToken cancelamento)
    {
        Directory.CreateDirectory(Pasta(tenantId));
        try
        {
            await using var arquivo = new FileStream(Caminho(tenantId, id), FileMode.Create, FileAccess.Write);
            await conteudo.CopyToAsync(arquivo, cancelamento);
        }
        catch
        {
            Apagar(tenantId, id);
            throw;
        }
    }

    public FileStream? Abrir(Guid tenantId, Guid id)
    {
        var caminho = Caminho(tenantId, id);
        return File.Exists(caminho)
            ? new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete)
            : null;
    }

    public void Apagar(Guid tenantId, Guid id)
    {
        var caminho = Caminho(tenantId, id);
        if (File.Exists(caminho))
        {
            File.Delete(caminho);
        }
    }

    public void ApagarTudo(Guid tenantId)
    {
        var pasta = Pasta(tenantId);
        if (Directory.Exists(pasta))
        {
            Directory.Delete(pasta, true);
        }
    }

    private string Pasta(Guid tenantId) => Path.Combine(raiz, tenantId.ToString());

    private string Caminho(Guid tenantId, Guid id) => Path.Combine(Pasta(tenantId), id.ToString());
}
