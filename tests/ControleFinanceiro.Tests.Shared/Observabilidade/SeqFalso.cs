using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ControleFinanceiro.Tests.Shared.Observabilidade;

/// <summary>
/// Um receptor OTLP em loopback no lugar do Seq: guarda cada requisição recebida e responde 200 com o corpo vazio, que
/// é uma resposta OTLP válida.
/// </summary>
public sealed class SeqFalso : IDisposable
{
    /// <summary>A rota de ingestão de logs OTLP do Seq.</summary>
    public const string RotaLogs = "/ingest/otlp/v1/logs";

    /// <summary>A rota de ingestão de traces OTLP do Seq.</summary>
    public const string RotaTraces = "/ingest/otlp/v1/traces";

    /// <summary>A rota de ingestão de métricas OTLP do Seq.</summary>
    public const string RotaMetricas = "/ingest/otlp/v1/metrics";

    private const string CabecalhoApiKey = "X-Seq-ApiKey";

    // As tags protobuf (número do campo e tipo) do KeyValue e do AnyValue do OTLP.
    private const byte CampoKey = 0x0A;
    private const byte CampoValue = 0x12;
    private const byte CampoStringValue = 0x0A;

    private const int MaximoTentativas = 10;

    private readonly HttpListener _listener;
    private readonly ConcurrentQueue<RequisicaoSeq> _requisicoes = new();

    public SeqFalso()
    {
        (_listener, Url) = Iniciar();
        _ = ReceberAsync();
    }

    public string Url { get; }

    /// <summary>O endpoint de logs, como o <c>endpoint</c> do sink o recebe.</summary>
    public string UrlLogs => $"{Url}{RotaLogs}";

    /// <summary>O endpoint de traces, como o exportador do ServiceDefaults o recebe.</summary>
    public string UrlTraces => $"{Url}{RotaTraces}";

    /// <summary>O endpoint de métricas, como o <c>OpenTelemetry:Metrics:Seq:Endpoint</c> o recebe.</summary>
    public string UrlMetricas => $"{Url}{RotaMetricas}";

    public IReadOnlyCollection<RequisicaoSeq> Requisicoes => _requisicoes.ToArray();

    /// <summary>Os corpos de todas as requisições, juntos, como texto.</summary>
    public string Texto => string.Concat(_requisicoes.Select(requisicao => requisicao.Texto));

    /// <summary>
    /// Se algum corpo traz o atributo OTLP <paramref name="chave"/> com o texto <paramref name="valor"/>: procura a
    /// codificação protobuf do <c>KeyValue</c> inteiro, e não os dois textos soltos, que podem aparecer em qualquer ponto
    /// do corpo. Serve a chaves e valores de menos de 126 bytes.
    /// </summary>
    public bool RecebeuAtributo(string chave, string valor)
    {
        byte[] bytesChave = Encoding.UTF8.GetBytes(chave);
        byte[] bytesValor = Encoding.UTF8.GetBytes(valor);
        byte[] keyValue =
        [
            CampoKey, (byte)bytesChave.Length, .. bytesChave,
            CampoValue, (byte)(bytesValor.Length + 2), CampoStringValue, (byte)bytesValor.Length, .. bytesValor,
        ];

        return _requisicoes.Any(requisicao => requisicao.Corpo.AsSpan().IndexOf(keyValue) >= 0);
    }

    /// <summary>
    /// Se algum corpo traz os <paramref name="bytes"/> em sequência, como o trace id e o span id de um registro OTLP. Não
    /// use o <c>ContainInConsecutiveOrder</c> do FluentAssertions 7 para isso: ele não acha a sequência quando o primeiro
    /// byte dela também vem logo antes, como o tamanho 0x10 do trace id antes de um trace que começa com 0x10.
    /// </summary>
    public bool RecebeuBytes(byte[] bytes) => _requisicoes.Any(requisicao => requisicao.Corpo.AsSpan().IndexOf(bytes) >= 0);

    public void Dispose() => _listener.Close();

    private async Task ReceberAsync()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext contexto;
            try
            {
                contexto = await _listener.GetContextAsync();
            }
            catch (Exception excecao) when (excecao is HttpListenerException or ObjectDisposedException)
            {
                return;
            }

            using MemoryStream corpo = new();
            await contexto.Request.InputStream.CopyToAsync(corpo);
            _requisicoes.Enqueue(new RequisicaoSeq(contexto.Request.Url!.AbsolutePath, contexto.Request.Headers[CabecalhoApiKey], corpo.ToArray()));

            contexto.Response.StatusCode = (int)HttpStatusCode.OK;
            contexto.Response.Close();
        }
    }

    /// <summary>
    /// O <see cref="HttpListener"/> não aceita a porta 0, e outro processo pode tomar a porta livre antes do
    /// <see cref="HttpListener.Start"/>: nesse caso, tenta outra. O listener que falhou fica descartado, e cada tentativa
    /// cria o seu.
    /// </summary>
    private static (HttpListener Listener, string Url) Iniciar()
    {
        for (int tentativa = 1; ; tentativa++)
        {
            string url = $"http://localhost:{PortaLivre()}";
            HttpListener listener = new();
            listener.Prefixes.Add($"{url}/");
            try
            {
                listener.Start();
                return (listener, url);
            }
            catch (HttpListenerException) when (tentativa < MaximoTentativas)
            {
                listener.Close();
            }
        }
    }

    private static int PortaLivre()
    {
        using TcpListener ouvinte = new(IPAddress.Loopback, port: 0);
        ouvinte.Start();
        return ((IPEndPoint)ouvinte.LocalEndpoint).Port;
    }
}

/// <summary>
/// Uma requisição recebida. O corpo é protobuf, que guarda os textos em UTF-8 sem transformação: o <see cref="Texto"/>
/// basta para conferir se um texto chegou ou não, sem decodificar a mensagem.
/// </summary>
public sealed record RequisicaoSeq(string Caminho, string? ApiKey, byte[] Corpo)
{
    public string Texto => Encoding.UTF8.GetString(Corpo);
}
