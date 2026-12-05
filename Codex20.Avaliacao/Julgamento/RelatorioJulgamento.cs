using System.Globalization;
using System.Text;
using Codex20.Avaliacao.Metricas;
using Codex20.Avaliacao.Registros;

namespace Codex20.Avaliacao.Julgamento;

/// <summary>
/// A Tabela 2 do plano (com RAG × sem RAG pelo julgamento manual) e a análise de erros: cada resposta
/// com RAG que não ficou correta, separada em falha de recuperação ou de geração.
/// </summary>
public class RelatorioJulgamento
{
    private static readonly CultureInfo Cultura = new("pt-BR");

    private static readonly string[] Modos = { RegistroGeracao.ModoComRag, RegistroGeracao.ModoSemRag };

    private static readonly string[] OrdemTipos = { "nominal", "parafrase", "combinacao" };

    private readonly Dictionary<string, RegistroPergunta> registroPorId = new();
    private readonly List<NotaJulgamento> notas;
    private readonly StringBuilder texto = new();

    public RelatorioJulgamento(List<RegistroPergunta> registros, List<NotaJulgamento> notas)
    {
        foreach (RegistroPergunta registro in registros)
        {
            registroPorId[registro.Id] = registro;
        }

        this.notas = notas;
    }

    public string Montar(string arquivo)
    {
        texto.Clear();
        texto.AppendLine("# Julgamento manual às cegas");
        texto.AppendLine();
        texto.AppendLine($"- Arquivo: `{arquivo}`");
        texto.AppendLine($"- {notas.Count} respostas julgadas, com e sem RAG embaralhadas e sem as citações; escala de 0 a 2.");
        texto.AppendLine();

        EscreverCorrecao();
        EscreverRelevanciaCoerencia();
        EscreverRecusa();
        EscreverTesteSinal();
        EscreverCorrecaoPorTipo();
        EscreverAnaliseErros();
        EscreverSemRagIncorretas();
        return texto.ToString();
    }

    private void EscreverCorrecao()
    {
        texto.AppendLine($"## Correção (perguntas com resposta nos livros, n = {Respondiveis(RegistroGeracao.ModoComRag).Count})");
        texto.AppendLine();
        texto.AppendLine("| Modo | Correta (2) | Parcial (1) | Incorreta (0) | Média |");
        texto.AppendLine("| --- | ---: | ---: | ---: | ---: |");
        foreach (string modo in Modos)
        {
            List<NotaJulgamento> doModo = Respondiveis(modo);
            int[] contagem = new int[3];
            var valores = new List<double>();
            foreach (NotaJulgamento nota in doModo)
            {
                contagem[nota.Correcao!.Value]++;
                valores.Add(nota.Correcao.Value);
            }

            texto.AppendLine($"| {modo} | {Contagem(contagem[2], doModo.Count)} | {Contagem(contagem[1], doModo.Count)} | "
                + $"{Contagem(contagem[0], doModo.Count)} | {Dec(CalculadoraMetricas.Media(valores))} |");
        }

        texto.AppendLine();
    }

    private void EscreverRelevanciaCoerencia()
    {
        texto.AppendLine($"## Relevância e coerência (todas as perguntas, n = {DoModo(RegistroGeracao.ModoComRag).Count})");
        texto.AppendLine();
        texto.AppendLine("| Modo | Relevância média | Coerência média |");
        texto.AppendLine("| --- | ---: | ---: |");
        foreach (string modo in Modos)
        {
            var relevancias = new List<double>();
            var coerencias = new List<double>();
            foreach (NotaJulgamento nota in DoModo(modo))
            {
                relevancias.Add(nota.Relevancia);
                coerencias.Add(nota.Coerencia);
            }

            texto.AppendLine($"| {modo} | {Dec(CalculadoraMetricas.Media(relevancias))} | {Dec(CalculadoraMetricas.Media(coerencias))} |");
        }

        texto.AppendLine();
    }

    private void EscreverRecusa()
    {
        texto.AppendLine("## Recusa nas perguntas sem resposta nos livros (RF04)");
        texto.AppendLine();
        texto.AppendLine("| Modo | Recusas adequadas | Recusas inadequadas |");
        texto.AppendLine("| --- | ---: | --- |");
        foreach (string modo in Modos)
        {
            int adequadas = 0;
            int total = 0;
            var inadequadas = new List<string>();
            foreach (NotaJulgamento nota in DoModo(modo))
            {
                if (nota.IsRecusaAdequada is null)
                {
                    continue;
                }

                total++;
                if (nota.IsRecusaAdequada.Value)
                {
                    adequadas++;
                }
                else
                {
                    inadequadas.Add(nota.Id);
                }
            }

            string lista = inadequadas.Count == 0 ? "—" : string.Join(", ", inadequadas);
            texto.AppendLine($"| {modo} | {Contagem(adequadas, total)} | {lista} |");
        }

        texto.AppendLine();
    }

    /// <summary>
    /// Pareado por pergunta: conta onde a resposta com RAG teve correção maior que a sem RAG e vice-versa.
    /// Empates não entram. É o McNemar generalizado para a escala 0–2 (teste do sinal).
    /// </summary>
    private void EscreverTesteSinal()
    {
        int comMelhor = 0;
        int semMelhor = 0;
        int empates = 0;
        foreach (NotaJulgamento comRag in Respondiveis(RegistroGeracao.ModoComRag))
        {
            NotaJulgamento? semRag = Nota(comRag.Id, RegistroGeracao.ModoSemRag);
            if (semRag is null)
            {
                continue;
            }

            if (comRag.Correcao > semRag.Correcao)
            {
                comMelhor++;
            }
            else if (comRag.Correcao < semRag.Correcao)
            {
                semMelhor++;
            }
            else
            {
                empates++;
            }
        }

        double p = CalculadoraMetricas.McNemar(comMelhor, semMelhor);
        texto.AppendLine("## Teste do sinal (correção, pareado por pergunta)");
        texto.AppendLine();
        texto.AppendLine("| Com RAG melhor | Sem RAG melhor | Empates | p |");
        texto.AppendLine("| ---: | ---: | ---: | ---: |");
        texto.AppendLine($"| {comMelhor} | {semMelhor} | {empates} | {p.ToString("F3", Cultura)} |");
        texto.AppendLine();
    }

    private void EscreverCorrecaoPorTipo()
    {
        texto.AppendLine("## Correção média por tipo de pergunta");
        texto.AppendLine();
        texto.AppendLine("| Tipo | n | com-rag | sem-rag |");
        texto.AppendLine("| --- | ---: | ---: | ---: |");
        foreach (string tipo in OrdemTipos)
        {
            int n = 0;
            var linha = new StringBuilder();
            foreach (string modo in Modos)
            {
                var valores = new List<double>();
                foreach (NotaJulgamento nota in Respondiveis(modo))
                {
                    if (registroPorId[nota.Id].Tipo == tipo)
                    {
                        valores.Add(nota.Correcao!.Value);
                    }
                }

                n = valores.Count;
                linha.Append($" {Dec(CalculadoraMetricas.Media(valores))} |");
            }

            if (n > 0)
            {
                texto.AppendLine($"| {tipo} | {n} |{linha}");
            }
        }

        texto.AppendLine();
    }

    private void EscreverAnaliseErros()
    {
        texto.AppendLine("## Análise de erros com RAG");
        texto.AppendLine();
        texto.AppendLine("Respostas com RAG que não ficaram corretas (correção < 2). Sem o chunk de referência entre os 8 trechos é falha de recuperação; com ele lá, é falha de geração.");
        texto.AppendLine();
        texto.AppendLine("| Id | Tipo | Correção | Referência nos trechos | Classificação | Observação |");
        texto.AppendLine("| --- | --- | ---: | --- | --- | --- |");

        int recuperacao = 0;
        int geracao = 0;
        foreach (NotaJulgamento nota in Respondiveis(RegistroGeracao.ModoComRag))
        {
            if (nota.Correcao == 2)
            {
                continue;
            }

            RegistroPergunta registro = registroPorId[nota.Id];
            bool isNosTrechos = CalculadoraMetricas.IsReferenciaNosTrechos(registro);
            string classificacao = isNosTrechos ? "falha de geração" : "falha de recuperação";
            if (isNosTrechos)
            {
                geracao++;
            }
            else
            {
                recuperacao++;
            }

            texto.AppendLine($"| {nota.Id} | {registro.Tipo} | {nota.Correcao} | {(isNosTrechos ? "sim" : "não")} | {classificacao} | {Celula(nota.Observacao)} |");
        }

        texto.AppendLine();
        texto.AppendLine($"Falhas de recuperação: {recuperacao}. Falhas de geração: {geracao}.");
        texto.AppendLine();
    }

    /// <summary>Candidatas a exemplo de alucinação para a seção qualitativa.</summary>
    private void EscreverSemRagIncorretas()
    {
        texto.AppendLine("## Respostas sem RAG incorretas (candidatas a exemplo de alucinação)");
        texto.AppendLine();
        var ids = new List<string>();
        foreach (NotaJulgamento nota in Respondiveis(RegistroGeracao.ModoSemRag))
        {
            if (nota.Correcao == 0)
            {
                ids.Add(string.IsNullOrWhiteSpace(nota.Observacao) ? nota.Id : $"{nota.Id} ({nota.Observacao})");
            }
        }

        texto.AppendLine(ids.Count == 0 ? "Nenhuma." : "- " + string.Join("\n- ", ids));
        texto.AppendLine();
    }

    private List<NotaJulgamento> DoModo(string modo)
    {
        var doModo = new List<NotaJulgamento>();
        foreach (NotaJulgamento nota in notas)
        {
            if (nota.Modo == modo)
            {
                doModo.Add(nota);
            }
        }

        doModo.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
        return doModo;
    }

    private List<NotaJulgamento> Respondiveis(string modo)
    {
        var respondiveis = new List<NotaJulgamento>();
        foreach (NotaJulgamento nota in DoModo(modo))
        {
            if (nota.Correcao is not null)
            {
                respondiveis.Add(nota);
            }
        }

        return respondiveis;
    }

    private NotaJulgamento? Nota(string id, string modo)
    {
        foreach (NotaJulgamento nota in notas)
        {
            if (nota.Id == id && nota.Modo == modo)
            {
                return nota;
            }
        }

        return null;
    }

    private static string Contagem(int parte, int total)
    {
        double fracao = total == 0 ? 0 : (double)parte / total;
        return $"{parte} ({fracao.ToString("P1", Cultura)})";
    }

    private static string Dec(double valor)
    {
        return valor.ToString("F2", Cultura);
    }

    private static string Celula(string texto)
    {
        return texto.Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
    }
}
