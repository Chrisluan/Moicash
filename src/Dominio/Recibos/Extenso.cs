namespace Dominio.Recibos;

public static class Extenso
{
    private static readonly string[] AteDezenove =
    [
        "zero", "um", "dois", "três", "quatro", "cinco", "seis", "sete", "oito", "nove", "dez", "onze", "doze", "treze",
        "quatorze", "quinze", "dezesseis", "dezessete", "dezoito", "dezenove",
    ];

    private static readonly string[] Dezenas = ["", "", "vinte", "trinta", "quarenta", "cinquenta", "sessenta", "setenta", "oitenta", "noventa"];

    private static readonly string[] Centenas =
        ["", "cento", "duzentos", "trezentos", "quatrocentos", "quinhentos", "seiscentos", "setecentos", "oitocentos", "novecentos"];

    private static readonly (string Um, string Varios)[] Classes =
        [(string.Empty, string.Empty), ("mil", "mil"), ("milhão", "milhões"), ("bilhão", "bilhões"), ("trilhão", "trilhões")];

    public static string EmReais(long centavos)
    {
        var (reais, resto) = Math.DivRem(centavos, 100);
        var partes = new List<string>();
        if (reais > 0)
        {
            var ligacao = reais >= 1_000_000 && reais % 1_000_000 == 0 ? " de " : " ";
            partes.Add(Inteiro(reais) + ligacao + (reais == 1 ? "real" : "reais"));
        }

        if (resto > 0)
        {
            partes.Add($"{Inteiro(resto)} {(resto == 1 ? "centavo" : "centavos")}");
        }

        return partes.Count == 0 ? "zero real" : string.Join(" e ", partes);
    }

    public static string Inteiro(long numero)
    {
        if (numero == 0)
        {
            return AteDezenove[0];
        }

        var grupos = new List<(int Valor, int Classe)>();
        for (var (resto, classe) = (numero, 0); resto > 0; resto /= 1000, classe++)
        {
            if (resto % 1000 > 0)
            {
                grupos.Insert(0, ((int)(resto % 1000), classe));
            }
        }

        var texto = Grupo(grupos[0].Valor, grupos[0].Classe);
        for (var i = 1; i < grupos.Count; i++)
        {
            var ultimo = i == grupos.Count - 1;
            var simples = grupos[i].Valor < 100 || grupos[i].Valor % 100 == 0;
            texto += (ultimo && simples ? " e " : grupos[i].Classe == 0 ? " " : ", ") + Grupo(grupos[i].Valor, grupos[i].Classe);
        }

        return texto;
    }

    private static string Grupo(int valor, int classe) => classe switch
    {
        0 => AteMil(valor),
        1 when valor == 1 => Classes[1].Um,
        _ => $"{AteMil(valor)} {(valor == 1 ? Classes[classe].Um : Classes[classe].Varios)}",
    };

    private static string AteMil(int valor)
    {
        if (valor == 100)
        {
            return "cem";
        }

        var partes = new List<string>();
        if (valor >= 100)
        {
            partes.Add(Centenas[valor / 100]);
        }

        var resto = valor % 100;
        if (resto >= 20)
        {
            partes.Add(Dezenas[resto / 10]);
            resto %= 10;
        }

        if (resto > 0)
        {
            partes.Add(AteDezenove[resto]);
        }

        return string.Join(" e ", partes);
    }
}
