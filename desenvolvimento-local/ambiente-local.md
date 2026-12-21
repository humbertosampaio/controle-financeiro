# Ambiente local

O que preparar uma vez por máquina antes de subir o AppHost (`dotnet run --project src/ControleFinanceiro.AppHost`), que sobe o Postgres, o Seq, a API e o worker.

1. **Aspire CLI** na mesma versão do `Aspire.Hosting.AppHost` do `Directory.Packages.props`. Ela dá o `aspire describe` e o `aspire logs`, que leem o estado e os logs dos recursos sem o navegador.

   ```bash
   dotnet tool install -g Aspire.Cli --version <versão>
   ```

   Ao atualizar o Aspire, atualize a CLI junto: `dotnet tool update -g Aspire.Cli --version <versão>`.

2. **Senha do Postgres** nos User Secrets do AppHost, nunca em `appsettings*.json` (inviolável 2 do `CLAUDE.md` da raiz):

   ```bash
   dotnet user-secrets set "Parameters:PostgresPassword" "<senha>" --project src/ControleFinanceiro.AppHost
   ```

3. **Senha de admin do Seq** nos User Secrets do AppHost. Escolha uma senha nova: ela vira a do usuário `admin` na primeira subida e depois fica no volume `seq-volume` (a configuração do Seq está em [docs/servidor-mcp.md](../docs/servidor-mcp.md#seq)):

   ```bash
   dotnet user-secrets set "Parameters:SeqAdminPassword" "<senha>" --project src/ControleFinanceiro.AppHost
   ```

4. **Chave de ingestão do Seq** nos User Secrets da API e do worker, a mesma chave do servidor MCP e do agente (como criá-la está em [docs/servidor-mcp.md](../docs/servidor-mcp.md#seq)):

   ```bash
   dotnet user-secrets set "Seq:ApiKey" "<chave>" --project src/ControleFinanceiro.WebApi
   dotnet user-secrets set "Seq:ApiKey" "<chave>" --project src/ControleFinanceiro.Worker
   ```

5. **Credenciais e itens da Pluggy** nos User Secrets da API, que sincroniza pelo Open Finance. Sem eles, a API não sobe: a seção `Pluggy` é conferida na partida. O `ClientId` e o `ClientSecret` vêm do Dashboard da Pluggy, e cada `Itens:<n>` é o itemId de uma conexão do MeuPluggy, a partir de `0`:

   ```bash
   dotnet user-secrets set "Pluggy:ClientId" "<client-id>" --project src/ControleFinanceiro.WebApi
   dotnet user-secrets set "Pluggy:ClientSecret" "<client-secret>" --project src/ControleFinanceiro.WebApi
   dotnet user-secrets set "Pluggy:Itens:0" "<item-id>" --project src/ControleFinanceiro.WebApi
   ```

## Log da API e do worker

A API e o worker logam pelo Serilog, configurado na seção `Serilog` do `appsettings.json` de cada um, em três lugares:

- **no console**, que o dashboard do Aspire mostra em Console;
- **no dashboard do Aspire**, em Structured Logs, ligado aos traces pelo `TraceId` e pelo `SpanId`. O endereço, o protocolo, a chave e o nome do recurso vêm das variáveis `OTEL_*` que o AppHost injeta; rodando fora dele, esse destino não existe. Traces e métricas ficam no OpenTelemetry ([abaixo](#traces-e-métricas-da-api-e-do-worker));
- **no Seq local**, com o `service.name` `webapi` e `worker`, do mesmo jeito que o do [servidor MCP](../docs/servidor-mcp.md#seq): `Information` ou mais grave, com a exceção inteira, e o endpoint no `appsettings.Development.json`.

Os testes de integração tiram da API em memória os endpoints de log, de traces e de métricas do Seq e conferem que ficaram vazios: o log, os traces e as métricas deles não chegam ao Seq do desenvolvedor.

## Traces e métricas da API e do worker

O OpenTelemetry do `ServiceDefaults` manda os traces e as métricas (ASP.NET Core, HttpClient e runtime) a dois destinos, cada um com o seu exportador:

- **ao dashboard do Aspire**, pelas variáveis `OTEL_*` que o AppHost injeta;
- **ao Seq local**, pelos endpoints `OpenTelemetry:Traces:Seq:Endpoint` e `OpenTelemetry:Metrics:Seq:Endpoint` do `appsettings.Development.json` e a chave `Seq:ApiKey` dos User Secrets, a mesma do log. As variáveis `OTEL_*` não valem para ele, e sem o endpoint de um sinal o exportador dele não é registrado. Com o Seq fora do ar, o lote é descartado, e a API e o worker respondem como antes. No Seq, o `TraceId` de um log leva ao trace dele.

As métricas vão ao Seq em temporalidade delta, a que ele recomenda, e só as versões a partir da 2026.1 as aceitam por OTLP. Elas levam nomes de instrumento, rota, método, status e dados do runtime, nenhum dado financeiro.

O que cada span leva:

- **requisição da API:** método, rota, `url.path` (com os ids da rota), status e duração. A query string chega redigida (`?filtro=Redacted`), e o corpo, os headers e a exceção não vão;
- **consulta da API ao banco** (`AddConsultasBanco` da Persistence, pelo `Npgsql.OpenTelemetry`, registrado só na API), filha da requisição que a fez: o SQL parametrizado (tabelas, colunas e `$1`, `$2`), o banco, o host e o usuário do Postgres, nunca os valores dos parâmetros. Na falha do comando, o Npgsql grava no span a exceção, com a mensagem e a pilha, e a mensagem do Postgres pode repetir um valor; é o mesmo risco aceito do log de erro do EF, que já vai ao Seq, e as opções de rastreio do Npgsql não permitem desligá-lo. O worker não registra essa fonte: a consulta ao outbox a cada volta do laço viraria um trace raiz;
- **mensagem do outbox no worker** (`ControleFinanceiro.Outbox`, span `ProcessarMensagem`), aberto só quando há mensagem pendente: o `IdMensagem` e o `TipoEvento`, e, na falha, o status de erro com o tipo da exceção. O `Conteudo` da mensagem nunca vai, porque traz dados das transações importadas.

O servidor MCP e o agente de conciliação não sobem pelo AppHost: os pré-requisitos deles estão no [docs/servidor-mcp.md](../docs/servidor-mcp.md) e no [docs/agente-conciliacao.md](../docs/agente-conciliacao.md).
