using Codex20.Avaliacao.Gabarito;
using Codex20.Avaliacao.Registros;

namespace Codex20.Avaliacao.Julgamento;

/// <summary>
/// A planilha do julgamento manual às cegas (Passo 5) e a chave que desfaz o embaralhamento. Uma linha
/// por resposta da 1ª rodada, com e sem RAG misturadas.
/// </summary>
public static class PlanilhaJulgamento
{
    /// <summary>Fixa, para gerar de novo a mesma ordem se a planilha se perder antes de ser preenchida.</summary>
    public const int Semente = 20261106;

    public const string NaoSeAplica = "n/a";

    public static readonly string[] Colunas =
    {
        "codigo", "pergunta", "resposta_referencia", "resposta", "correcao", "relevancia", "coerencia", "recusa_adequada", "observacao",
    };

    public static string CaminhoPlanilha(string caminhoJsonl)
    {
        return Path.ChangeExtension(caminhoJsonl, ".julgamento.csv");
    }

    public static string CaminhoChave(string caminhoJsonl)
    {
        return Path.ChangeExtension(caminhoJsonl, ".julgamento.chave.csv");
    }

    /// <param name="perguntas">
    /// O CSV de perguntas: a resposta de referência não vai para o JSONL, só para cá.
    /// </param>
    public static int Gerar(string caminhoJsonl, List<RegistroPergunta> registros, List<PerguntaAvaliacao> perguntas)
    {
        var referenciaPorId = new Dictionary<string, string>();
        foreach (PerguntaAvaliacao pergunta in perguntas)
        {
            referenciaPorId[pergunta.Id] = pergunta.RespostaReferencia;
        }

        var respostas = new List<RespostaParaJulgar>();
        foreach (RegistroPergunta registro in registros)
        {
            if (!referenciaPorId.TryGetValue(registro.Id, out string? referencia))
            {
                throw new InvalidOperationException($"A pergunta {registro.Id} do JSONL não está no CSV de perguntas.");
            }

            foreach (RegistroGeracao geracao in registro.Geracoes)
            {
                if (geracao.Rodada != 1)
                {
                    continue;
                }

                respostas.Add(new RespostaParaJulgar
                {
                    Registro = registro,
                    Geracao = geracao,
                    RespostaReferencia = referencia,
                });
            }
        }

        // Fisher–Yates com semente fixa: com e sem RAG da mesma pergunta não ficam vizinhas.
        var aleatorio = new Random(Semente);
        for (int i = respostas.Count - 1; i > 0; i--)
        {
            int j = aleatorio.Next(i + 1);
            RespostaParaJulgar troca = respostas[i];
            respostas[i] = respostas[j];
            respostas[j] = troca;
        }

        var planilha = new List<List<string>> { new List<string>(Colunas) };
        var chave = new List<List<string>> { new List<string> { "codigo", "id", "modo" } };

        for (int i = 0; i < respostas.Count; i++)
        {
            RespostaParaJulgar resposta = respostas[i];
            string codigo = $"R{i + 1:000}";
            bool isRespondivel = resposta.Registro.IsRespondivel;

            // "n/a" já preenchido onde o critério não vale: correção nas perguntas sem resposta nos
            // livros, recusa nas que têm.
            planilha.Add(new List<string>
            {
                codigo,
                resposta.Registro.Pergunta,
                resposta.RespostaReferencia,
                LimpadorCitacoes.Limpar(resposta.Geracao.Texto),
                isRespondivel ? string.Empty : NaoSeAplica,
                string.Empty,
                string.Empty,
                isRespondivel ? NaoSeAplica : string.Empty,
                string.Empty,
            });

            chave.Add(new List<string> { codigo, resposta.Registro.Id, resposta.Geracao.Modo });
        }

        LeitorCsv.Escrever(CaminhoPlanilha(caminhoJsonl), planilha);
        LeitorCsv.Escrever(CaminhoChave(caminhoJsonl), chave);
        return respostas.Count;
    }

    private class RespostaParaJulgar
    {
        public RegistroPergunta Registro { get; init; } = new();

        public RegistroGeracao Geracao { get; init; } = new();

        public string RespostaReferencia { get; init; } = string.Empty;
    }
}
