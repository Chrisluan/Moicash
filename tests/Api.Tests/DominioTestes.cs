using System.Text;
using Dominio.Acesso;

namespace Api.Tests;

public sealed class DominioTestes
{
    private static readonly byte[] SegredoRfc = Encoding.ASCII.GetBytes("12345678901234567890");

    [Theory]
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(1234567890, "005924")]
    [InlineData(20000000000, "353130")]
    public void TotpSegueVetoresDaRfc6238(long segundos, string esperado) =>
        Assert.Equal(esperado, Totp.Calcular(SegredoRfc, segundos / 30));

    [Fact]
    public void TotpRecusaCodigoForaDaTolerancia()
    {
        var agora = DateTimeOffset.FromUnixTimeSeconds(1234567890);

        Assert.NotNull(Totp.Validar(SegredoRfc, Totp.Calcular(SegredoRfc, Totp.PassoEm(agora) - 1), agora));
        Assert.Null(Totp.Validar(SegredoRfc, Totp.Calcular(SegredoRfc, Totp.PassoEm(agora) - 3), agora));
    }

    [Theory]
    [InlineData("f", "MY")]
    [InlineData("foobar", "MZXW6YTBOI")]
    public void Base32SegueRfc4648(string texto, string esperado) =>
        Assert.Equal(esperado, Base32.Codificar(Encoding.ASCII.GetBytes(texto)));

    [Theory]
    [InlineData(Papel.Editor, NivelAcesso.Escrita)]
    [InlineData(Papel.Leitor, NivelAcesso.Leitura)]
    [InlineData(Papel.Personalizado, NivelAcesso.Nenhum)]
    public void PapelDefineNivel(Papel papel, NivelAcesso esperado) =>
        Assert.Equal(esperado, Permissoes.Nivel(papel, new Dictionary<Modulo, NivelAcesso>(), Modulo.Metas));

    [Fact]
    public void SomenteDonoAtribuiDono()
    {
        Assert.True(Permissoes.PodeAtribuir(Papel.Dono, Papel.Dono));
        Assert.False(Permissoes.PodeAtribuir(Papel.Admin, Papel.Dono));
        Assert.False(Permissoes.PodeAtribuir(Papel.Editor, Papel.Leitor));
    }
}
