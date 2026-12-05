using System.Text;

namespace Codex20.Avaliacao.Gabarito;

/// <summary>
/// CSV no formato do Excel (RFC 4180): campo entre aspas pode ter separador, quebra de linha e aspas
/// dobradas (""). A pergunta e a resposta de referência têm vírgula quase sempre, então dividir a
/// linha no separador não basta.
/// </summary>
public static class LeitorCsv
{
    /// <summary>
    /// Ponto e vírgula, que é o que o Excel em português grava (a vírgula é o separador decimal).
    /// </summary>
    public const char Separador = ';';

    /// <summary>
    /// O "CSV UTF-8" do Excel vem com BOM e cai no primeiro caso. O "CSV" simples vem em Windows-1252,
    /// que não é UTF-8 válido quando há acento: lido como UTF-8, viraria "?" sem aviso nenhum.
    /// </summary>
    public static string LerArquivo(string caminho, ProblemasGabarito problemas)
    {
        // Compartilhado: com o CSV aberto no Excel, o File.ReadAllBytes falha com "being used by
        // another process". Lê o que está salvo no disco, não o que está na tela do Excel.
        byte[] bytes;
        using (var arquivo = new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var memoria = new MemoryStream())
        {
            arquivo.CopyTo(memoria);
            bytes = memoria.ToArray();
        }

        var utf8Estrito = new UTF8Encoding(false, true);

        try
        {
            string texto = utf8Estrito.GetString(bytes);
            return texto.TrimStart('﻿');
        }
        catch (DecoderFallbackException)
        {
            problemas.AdicionarAviso(1, "o arquivo não está em UTF-8; lido como Latin-1. No Excel, salve como \"CSV UTF-8\".");
            return Encoding.Latin1.GetString(bytes);
        }
    }

    /// <summary>
    /// Grava com BOM, que é o que faz o Excel abrir em UTF-8 com os acentos certos. Campo com
    /// separador, aspas ou quebra de linha vai entre aspas.
    /// </summary>
    public static void Escrever(string caminho, List<List<string>> linhas)
    {
        var texto = new StringBuilder();
        foreach (List<string> linha in linhas)
        {
            for (int i = 0; i < linha.Count; i++)
            {
                if (i > 0)
                {
                    texto.Append(Separador);
                }

                string campo = linha[i];
                if (campo.IndexOfAny(new[] { Separador, '"', '\n', '\r' }) >= 0)
                {
                    campo = "\"" + campo.Replace("\"", "\"\"") + "\"";
                }

                texto.Append(campo);
            }

            texto.Append("\r\n");
        }

        File.WriteAllText(caminho, texto.ToString(), new UTF8Encoding(true));
    }

    /// <summary>Cada linha com o número dela no arquivo (a primeira é 1), para as mensagens de erro.</summary>
    public static List<LinhaCsv> Ler(string conteudo)
    {
        var linhas = new List<LinhaCsv>();
        var campos = new List<string>();
        var campo = new StringBuilder();
        bool isEntreAspas = false;
        int numeroLinha = 1;
        int inicioLinha = 1;

        for (int i = 0; i < conteudo.Length; i++)
        {
            char c = conteudo[i];

            if (isEntreAspas)
            {
                if (c == '"')
                {
                    if (i + 1 < conteudo.Length && conteudo[i + 1] == '"')
                    {
                        campo.Append('"');
                        i++;
                    }
                    else
                    {
                        isEntreAspas = false;
                    }
                }
                else
                {
                    if (c == '\n')
                    {
                        numeroLinha++;
                    }

                    campo.Append(c);
                }

                continue;
            }

            if (c == '"')
            {
                isEntreAspas = true;
            }
            else if (c == Separador)
            {
                campos.Add(campo.ToString());
                campo.Clear();
            }
            else if (c == '\n')
            {
                campos.Add(campo.ToString().TrimEnd('\r'));
                campo.Clear();
                linhas.Add(new LinhaCsv { Numero = inicioLinha, Campos = campos });
                campos = new List<string>();
                numeroLinha++;
                inicioLinha = numeroLinha;
            }
            else
            {
                campo.Append(c);
            }
        }

        if (campo.Length > 0 || campos.Count > 0)
        {
            campos.Add(campo.ToString().TrimEnd('\r'));
            linhas.Add(new LinhaCsv { Numero = inicioLinha, Campos = campos });
        }

        return linhas;
    }
}
