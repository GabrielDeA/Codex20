using System.Text.RegularExpressions;

namespace Codex20.Avaliacao.Julgamento;

/// <summary>
/// Tira as citações da resposta antes do julgamento às cegas: "[2]" denuncia a resposta com RAG e
/// "(Livro do Jogador, p. 95)" a sem RAG. As fontes já foram medidas no Passo 4, então o julgamento
/// não perde nada.
/// </summary>
public static class LimpadorCitacoes
{
    /// <summary>A mesma forma que o <c>LeitorCitacoes</c> reconhece: [2], [1, 3], [1; 3].</summary>
    private static readonly Regex RegexCitacaoNumero = new(@"[ \t]*\[\d+(?:\s*[,;]\s*\d+)*\]");

    /// <summary>Parênteses que citam um dos livros, com ou sem página.</summary>
    private static readonly Regex RegexCitacaoLivro = new(
        @"[ \t]*\([^()]*(?:Livro do Jogador|Guia do Mestre|Manual dos Monstros)[^()]*\)",
        RegexOptions.IgnoreCase);

    /// <summary>"dano ." → "dano.": o espaço que ficou antes da pontuação.</summary>
    private static readonly Regex RegexEspacoAntesPontuacao = new(@"[ \t]+([.,;:])");

    public static string Limpar(string texto)
    {
        string limpo = RegexCitacaoNumero.Replace(texto, string.Empty);
        limpo = RegexCitacaoLivro.Replace(limpo, string.Empty);
        limpo = RegexEspacoAntesPontuacao.Replace(limpo, "$1");
        return limpo.Trim();
    }
}
