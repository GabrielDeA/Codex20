namespace Codex20.Avaliacao.Julgamento;

/// <summary>Uma linha da planilha preenchida, já ligada à pergunta e ao modo pela chave.</summary>
public class NotaJulgamento
{
    public string Codigo { get; init; } = string.Empty;

    public string Id { get; init; } = string.Empty;

    /// <summary>com-rag ou sem-rag.</summary>
    public string Modo { get; init; } = string.Empty;

    /// <summary>0 a 2; <c>null</c> nas perguntas sem resposta nos livros.</summary>
    public int? Correcao { get; init; }

    public int Relevancia { get; init; }

    public int Coerencia { get; init; }

    /// <summary><c>null</c> nas perguntas com resposta nos livros.</summary>
    public bool? IsRecusaAdequada { get; init; }

    public string Observacao { get; init; } = string.Empty;
}
