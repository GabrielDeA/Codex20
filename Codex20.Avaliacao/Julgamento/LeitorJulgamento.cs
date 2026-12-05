using Codex20.Avaliacao.Gabarito;
using Codex20.Avaliacao.Registros;

namespace Codex20.Avaliacao.Julgamento;

/// <summary>
/// Lê a planilha preenchida e a chave, e confere cada nota. Célula vazia é pendência (o julgamento não
/// acabou); valor fora da escala é erro. O que vale para cada linha (correção ou recusa) vem do JSONL,
/// não do "n/a" da planilha, que pode ter sido apagado sem querer.
/// </summary>
public static class LeitorJulgamento
{
    public static List<NotaJulgamento> Ler(string caminhoJsonl, List<RegistroPergunta> registros, ProblemasGabarito problemas, List<string> pendencias)
    {
        var isRespondivelPorId = new Dictionary<string, bool>();
        foreach (RegistroPergunta registro in registros)
        {
            isRespondivelPorId[registro.Id] = registro.IsRespondivel;
        }

        Dictionary<string, string[]> chave = LerChave(PlanilhaJulgamento.CaminhoChave(caminhoJsonl), problemas);
        List<LinhaCsv> linhas = LeitorCsv.Ler(LeitorCsv.LerArquivo(PlanilhaJulgamento.CaminhoPlanilha(caminhoJsonl), problemas));
        var notas = new List<NotaJulgamento>();
        if (linhas.Count == 0)
        {
            problemas.AdicionarErro(1, "planilha vazia.");
            return notas;
        }

        Dictionary<string, int> indice = LerCabecalho(linhas[0], problemas);
        if (!problemas.IsValido)
        {
            return notas;
        }

        var codigosLidos = new HashSet<string>();
        for (int i = 1; i < linhas.Count; i++)
        {
            LinhaCsv linha = linhas[i];
            if (linha.IsVazia)
            {
                continue;
            }

            string codigo = Campo(linha, indice, "codigo");
            if (!chave.TryGetValue(codigo, out string[]? idModo))
            {
                problemas.AdicionarErro(linha.Numero, $"código '{codigo}' não está na chave.");
                continue;
            }

            codigosLidos.Add(codigo);
            bool isRespondivel = isRespondivelPorId[idModo[0]];
            int errosAntes = problemas.Erros.Count;
            int pendenciasAntes = pendencias.Count;

            int? correcao = null;
            if (isRespondivel)
            {
                correcao = LerNota(linha, indice, "correcao", codigo, problemas, pendencias);
            }

            int? relevancia = LerNota(linha, indice, "relevancia", codigo, problemas, pendencias);
            int? coerencia = LerNota(linha, indice, "coerencia", codigo, problemas, pendencias);

            bool? isRecusaAdequada = null;
            if (!isRespondivel)
            {
                string recusa = LeitorPerguntas.Normalizar(Campo(linha, indice, "recusa_adequada"));
                if (recusa.Length == 0)
                {
                    pendencias.Add($"{codigo}: recusa_adequada");
                }
                else if (recusa == "sim" || recusa == "s")
                {
                    isRecusaAdequada = true;
                }
                else if (recusa == "nao" || recusa == "n")
                {
                    isRecusaAdequada = false;
                }
                else
                {
                    problemas.AdicionarErro(linha.Numero, $"{codigo}: recusa_adequada '{recusa}' deveria ser sim ou nao.");
                }
            }

            if (problemas.Erros.Count > errosAntes || pendencias.Count > pendenciasAntes)
            {
                continue;
            }

            notas.Add(new NotaJulgamento
            {
                Codigo = codigo,
                Id = idModo[0],
                Modo = idModo[1],
                Correcao = correcao,
                Relevancia = relevancia!.Value,
                Coerencia = coerencia!.Value,
                IsRecusaAdequada = isRecusaAdequada,
                Observacao = Campo(linha, indice, "observacao"),
            });
        }

        foreach (string codigo in chave.Keys)
        {
            if (!codigosLidos.Contains(codigo))
            {
                problemas.AdicionarErro(1, $"a resposta {codigo} sumiu da planilha.");
            }
        }

        return notas;
    }

    /// <summary>codigo → [id, modo].</summary>
    private static Dictionary<string, string[]> LerChave(string caminho, ProblemasGabarito problemas)
    {
        var chave = new Dictionary<string, string[]>();
        List<LinhaCsv> linhas = LeitorCsv.Ler(LeitorCsv.LerArquivo(caminho, problemas));
        for (int i = 1; i < linhas.Count; i++)
        {
            if (!linhas[i].IsVazia && linhas[i].Campos.Count >= 3)
            {
                chave[linhas[i].Campos[0].Trim()] = new[] { linhas[i].Campos[1].Trim(), linhas[i].Campos[2].Trim() };
            }
        }

        return chave;
    }

    private static Dictionary<string, int> LerCabecalho(LinhaCsv cabecalho, ProblemasGabarito problemas)
    {
        var indice = new Dictionary<string, int>();
        for (int i = 0; i < cabecalho.Campos.Count; i++)
        {
            indice.TryAdd(LeitorPerguntas.Normalizar(cabecalho.Campos[i]), i);
        }

        foreach (string coluna in PlanilhaJulgamento.Colunas)
        {
            if (!indice.ContainsKey(coluna))
            {
                problemas.AdicionarErro(cabecalho.Numero, $"falta a coluna '{coluna}' na planilha.");
            }
        }

        return indice;
    }

    private static int? LerNota(LinhaCsv linha, Dictionary<string, int> indice, string coluna, string codigo,
        ProblemasGabarito problemas, List<string> pendencias)
    {
        string valor = Campo(linha, indice, coluna);
        if (valor.Length == 0)
        {
            pendencias.Add($"{codigo}: {coluna}");
            return null;
        }

        if (valor == "0" || valor == "1" || valor == "2")
        {
            return int.Parse(valor);
        }

        problemas.AdicionarErro(linha.Numero, $"{codigo}: {coluna} '{valor}' deveria ser 0, 1 ou 2.");
        return null;
    }

    private static string Campo(LinhaCsv linha, Dictionary<string, int> indice, string coluna)
    {
        int posicao = indice[coluna];
        return posicao < linha.Campos.Count ? linha.Campos[posicao].Trim() : string.Empty;
    }
}
