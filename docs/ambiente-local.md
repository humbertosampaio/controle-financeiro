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

3. **Senha de admin do Seq** nos User Secrets do AppHost. Escolha uma senha nova: ela vira a do usuário `admin` na primeira subida e depois fica no volume `seq-volume` (a configuração do Seq está em [docs/servidor-mcp.md](servidor-mcp.md#seq)):

   ```bash
   dotnet user-secrets set "Parameters:SeqAdminPassword" "<senha>" --project src/ControleFinanceiro.AppHost
   ```

4. **Chave de ingestão do Seq** nos User Secrets da API e do worker, a mesma chave do servidor MCP e do agente (como criá-la está em [docs/servidor-mcp.md](servidor-mcp.md#seq)):

   ```bash
   dotnet user-secrets set "Serilog:WriteTo:Seq:Args:apiKey" "<chave>" --project src/ControleFinanceiro.WebApi
   dotnet user-secrets set "Serilog:WriteTo:Seq:Args:apiKey" "<chave>" --project src/ControleFinanceiro.Worker
   ```

## Log da API e do worker

A API e o worker logam pelo Serilog, configurado na seção `Serilog` do `appsettings.json` de cada um, em três lugares:

- **no console**, que o dashboard do Aspire mostra em Console;
- **no dashboard do Aspire**, em Structured Logs, ligado aos traces pelo `TraceId` e pelo `SpanId`. O endereço, o protocolo, a chave e o nome do recurso vêm das variáveis `OTEL_*` que o AppHost injeta; rodando fora dele, esse destino não existe. Traces e métricas continuam no OpenTelemetry e só vão ao dashboard;
- **no Seq local**, com o `service.name` `webapi` e `worker`, do mesmo jeito que o do [servidor MCP](servidor-mcp.md#seq): `Information` ou mais grave, com a exceção inteira, e o endpoint no `appsettings.Development.json`.

Os testes de integração tiram o endpoint do Seq da API em memória e conferem que ele ficou vazio: o log deles não chega ao Seq do desenvolvedor.

O servidor MCP e o agente de conciliação não sobem pelo AppHost: os pré-requisitos deles estão no [docs/servidor-mcp.md](servidor-mcp.md) e no [docs/agente-conciliacao.md](agente-conciliacao.md).
