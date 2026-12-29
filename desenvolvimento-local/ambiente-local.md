# Ambiente local

O que preparar uma vez por máquina antes de subir o AppHost (`dotnet run --project src/ControleFinanceiro.AppHost`), que sobe o Postgres, o Seq, a API e o worker.

1. **Aspire CLI** na mesma versão do `Aspire.Hosting.AppHost` do `Directory.Packages.props`. Ela dá o `aspire describe` e o `aspire logs`, que leem o estado e os logs dos recursos sem o navegador.

   ```powershell
   dotnet tool install -g Aspire.Cli --version <versão>
   ```

   Ao atualizar o Aspire, atualize a CLI junto: `dotnet tool update -g Aspire.Cli --version <versão>`.

2. **Senha do Postgres** nos User Secrets do AppHost, nunca em `appsettings*.json` (inviolável 2 do `CLAUDE.md` da raiz):

   ```powershell
   dotnet user-secrets set "Parameters:PostgresPassword" "<senha>" --project src/ControleFinanceiro.AppHost
   ```

3. **Senha de admin do Seq** nos User Secrets do AppHost. Escolha uma senha nova: ela vira a do usuário `admin` na primeira subida e depois fica no volume `seq-volume` (a configuração do Seq está em [docs/servidor-mcp.md](../docs/servidor-mcp.md#seq)):

   ```powershell
   dotnet user-secrets set "Parameters:SeqAdminPassword" "<senha>" --project src/ControleFinanceiro.AppHost
   ```

4. **Chave de ingestão do Seq** nos User Secrets da API e do worker, a mesma chave do servidor MCP e do agente (como criá-la está em [docs/servidor-mcp.md](../docs/servidor-mcp.md#seq)):

   ```powershell
   dotnet user-secrets set "Seq:ApiKey" "<chave>" --project src/ControleFinanceiro.WebApi
   dotnet user-secrets set "Seq:ApiKey" "<chave>" --project src/ControleFinanceiro.Worker
   ```

5. **Credenciais e itens da Pluggy** nos User Secrets da API, do worker e do servidor MCP, que sincronizam pelo Open Finance. Sem eles, nenhum dos três sobe: a seção `Pluggy` é conferida na partida. O `ClientId` e o `ClientSecret` vêm do Dashboard da Pluggy, e cada `Itens:<n>` é o itemId de uma conexão do MeuPluggy, a partir de `0`:

   ```powershell
   dotnet user-secrets set "Pluggy:ClientId" "<client-id>" --project src/ControleFinanceiro.WebApi
   dotnet user-secrets set "Pluggy:ClientSecret" "<client-secret>" --project src/ControleFinanceiro.WebApi
   dotnet user-secrets set "Pluggy:Itens:0" "<item-id>" --project src/ControleFinanceiro.WebApi
   ```

   Depois, copie para o worker todos os da API:

   ```powershell
   dotnet user-secrets list --project src/ControleFinanceiro.WebApi | Select-String '^Pluggy:' | ForEach-Object { $chave, $valor = $_.Line -split ' = ', 2; dotnet user-secrets set $chave $valor --project src/ControleFinanceiro.Worker }
   ```

   E para o servidor MCP, como nos [pré-requisitos dele](../docs/servidor-mcp.md#pré-requisitos).

   Ao renovar uma autorização no MeuPluggy, o itemId da conexão muda: atualize o `Itens:<n>` na API, no worker e no servidor MCP, e reinicie os três. O host que ficar com o item antigo recebe a conexão expirada.

6. **Usuário da sincronização diária** nos User Secrets do worker, o mesmo `Mcp:IdUsuario` do servidor MCP. Sem ele, o worker não sobe: a seção `SincronizacaoDiaria` é conferida na partida. O worker sincroniza na subida e depois a cada 24 h:

   ```powershell
   $idUsuario = (dotnet user-secrets list --project src/ControleFinanceiro.Mcp | Select-String '^Mcp:IdUsuario = (.+)$').Matches[0].Groups[1].Value
   dotnet user-secrets set "SincronizacaoDiaria:IdUsuario" $idUsuario --project src/ControleFinanceiro.Worker
   ```

## Recomeçar do zero

Para apagar o que o Open Finance traz e sincronizar de novo. O [`limpar-open-finance.sql`](limpar-open-finance.sql) apaga as contas, as importações, as transações, os vínculos e as cobranças ligados a elas, as transferências próprias entre elas, inclusive as desfeitas, as marcas de devolução de aporte, as despesas adiadas e parceladas nascidas das faturas e as mensagens do outbox. Ficam o usuário, os cartões, os beneficiários, as categorias e as empresas com os aliases, as despesas recorrentes e as geradas por elas, pendentes de novo. A sincronização acha os cartões cadastrados pelo final e só cria os que faltam. Os comandos rodam da raiz do repositório.

1. **Backup do banco** em `dados/`, com o AppHost rodando (o container do Postgres se chama `database`):

   ```powershell
   $arquivo = "controlefinanceiro-$(Get-Date -Format yyyy-MM-dd-HHmm).dump"
   docker exec database sh -c "PGPASSWORD=`$POSTGRES_PASSWORD pg_dump -U postgres -Fc -f /tmp/$arquivo controlefinanceiro"
   docker cp "database:/tmp/$arquivo" "dados/$arquivo"
   ```

2. **Meses com compra ligada**: a limpeza apaga as compras que a geração do mês ligou às recorrentes, e a sincronização as traz sem recorrente. Guarde antes os meses em que há alguma, para o passo 7; o arquivo vazio, sem erro do comando, quer dizer que não há o que gerar de novo:

   ```powershell
   docker exec database sh -c "PGPASSWORD=`$POSTGRES_PASSWORD psql -U postgres -d controlefinanceiro -At -c 'SELECT DISTINCT mes_referencia FROM despesas WHERE ligacao_recorrente IS NOT NULL AND id_despesa_recorrente IS NOT NULL ORDER BY 1'" > dados/meses-com-compra-ligada.txt
   ```

3. **Limpeza**, numa transação só, que confere no fim que nada do Open Finance ficou para trás; um erro desfaz tudo:

   ```powershell
   docker cp desenvolvimento-local/limpar-open-finance.sql database:/tmp/limpar-open-finance.sql
   docker exec database sh -c "PGPASSWORD=`$POSTGRES_PASSWORD psql -U postgres -d controlefinanceiro -v ON_ERROR_STOP=1 -f /tmp/limpar-open-finance.sql"
   ```

   O `pg_dump` e o `psql` rodam pelo `sh` do container, que lê a senha do `POSTGRES_PASSWORD` dele: sem ela, o `pg_dump` cria o arquivo vazio e falha. A crase deixa o PowerShell passar a variável sem expandi-la, e o comando não leva aspas internas, que o PowerShell perde ao repassar os argumentos ao `docker`.

4. **Sincronização**, com os User Secrets da Pluggy preenchidos (passo 5 da preparação, um `Itens:<n>` por conexão). O `POST` sem período precisa do corpo `{}`: sem ele, a API responde 415. O id do usuário é o `Mcp:IdUsuario` dos User Secrets do servidor MCP:

   ```powershell
   $idUsuario = (dotnet user-secrets list --project src/ControleFinanceiro.Mcp | Select-String '^Mcp:IdUsuario = (.+)$').Matches[0].Groups[1].Value
   Invoke-RestMethod -Method Post -Uri "http://localhost:5070/api/usuarios/$idUsuario/sincronizacoes" -ContentType 'application/json' -Body '{}' | ConvertTo-Json -Depth 10
   ```

   A resposta traz cada conexão com as contas e os cartões. Cada conta vem com o tipo informado pela Pluggy, as transações lidas, novas e já existentes, ou a recusa da conta. Cada cartão vem com as faturas fechadas dos últimos 12 meses ainda não importadas, cada uma gravada num commit próprio, com os cartões da fatura (obtidos ou criados pelo final, com o papel da fonte e o ciclo estimado pelas faturas) e as despesas adiadas e parceladas criadas, ou a recusa da fatura; ou a recusa do cartão inteiro. Uma segunda sincronização relê só os últimos dias de cada conta e pula as faturas já importadas.

   Cada sincronização consulta o `/bills` da Pluggy uma vez por cartão com fatura fechada no período. O que cada chamada consome das cotas e os sinais de cota esgotada estão no [docs/pluggy.md](../docs/pluggy.md#na-prática).

5. **Conferência dos cartões**: os finais dos `Cartoes` de cada fatura gravada, ou a `listar_cartoes` do servidor MCP, com banco, final e dias, devem ser os dos cartões que você tem. Um final que você não reconhece, ou um cartão com o banco ou os dias errados, se resolve restaurando o backup do passo 1 e corrigindo a causa (o cadastro do cartão ou o código) antes de sincronizar de novo. A restauração usa o backup mais recente de `dados/` e roda numa transação só, que espera as transações abertas da API e do worker:

   ```powershell
   $arquivo = (Get-ChildItem dados/controlefinanceiro-*.dump | Sort-Object LastWriteTime | Select-Object -Last 1).Name
   docker cp "dados/$arquivo" "database:/tmp/$arquivo"
   docker exec database sh -c "PGPASSWORD=`$POSTGRES_PASSWORD pg_restore -U postgres -d controlefinanceiro --clean --if-exists --single-transaction /tmp/$arquivo"
   ```

6. **Worker** de pé (o AppHost o sobe), para tratar as mensagens do outbox que a sincronização deixou, entre elas a conciliação das parcelas e dos estornos das faturas e a identificação das transferências próprias. Espere todas serem tratadas antes de seguir, senão o passo 7 liga à recorrente a compra que a fatura já devolveu. O comando mostra quantas faltam, e chega a 0; se parar antes, alguma falhou, e o motivo está na coluna `ultimo_erro` dela:

   ```powershell
   docker exec database sh -c "PGPASSWORD=`$POSTGRES_PASSWORD psql -U postgres -d controlefinanceiro -At -c 'SELECT count(*) FROM mensagens_outbox WHERE processada_em IS NULL'"
   ```

7. **Geração dos meses de novo**: o bloco gera os meses guardados no passo 2 e mostra as contagens de cada um. A geração só alcança as recorrentes vigentes no mês, e não liga as compras das outras: antes de rodar o bloco, confira o mês de início de cada uma e corrija o que estiver errado pelo `PATCH /api/usuarios/{idUsuario}/despesas-recorrentes/{id}`. Ela cria também a despesa da recorrente que você cadastrou depois de ter gerado aquele mês, e a da recorrente no crédito cuja fatura não voltou na sincronização: a contagem `geradas` acima de zero diz que isso aconteceu, e não há rota que apague a despesa. A ligação que você tinha desfeito se perde com a limpeza, e a geração a refaz: desfaça-a outra vez.

   ```powershell
   $idUsuario = (dotnet user-secrets list --project src/ControleFinanceiro.Mcp | Select-String '^Mcp:IdUsuario = (.+)$').Matches[0].Groups[1].Value
   Get-Content dados/meses-com-compra-ligada.txt | ForEach-Object {
       $mes = [datetime]$_
       $corpo = @{ ano = $mes.Year; mes = $mes.Month } | ConvertTo-Json
       $contagens = Invoke-RestMethod -Method Post -Uri "http://localhost:5070/api/usuarios/$idUsuario/despesas/geracoes" -ContentType 'application/json' -Body $corpo
       $contagens | Select-Object @{ Name = 'mes'; Expression = { $mes.ToString('MM/yyyy') } }, *
   } | Format-Table
   ```

8. **Roteiro de conferência** do [servidor MCP](../docs/servidor-mcp.md#roteiro-de-conferência), de ponta a ponta, inclusive os candidatos a pagamento da fatura sincronizada.

O gabarito da [avaliação do agente](../docs/agente-conciliacao.md#avaliar-a-taxa-de-acerto) são os vínculos confirmados, que a limpeza apaga: refaça os vínculos das despesas geradas pelas recorrentes antes de avaliar de novo.

## Log da API e do worker

A API e o worker logam pelo Serilog, configurado na seção `Serilog` do `appsettings.json` de cada um, em três lugares:

- **no console**, que o dashboard do Aspire mostra em Console;
- **no dashboard do Aspire**, em Structured Logs, ligado aos traces pelo `TraceId` e pelo `SpanId`. O endereço, o protocolo, a chave e o nome do recurso vêm das variáveis `OTEL_*` que o AppHost injeta; rodando fora dele, esse destino não existe. Traces e métricas ficam no OpenTelemetry ([abaixo](#traces-e-métricas-da-api-e-do-worker));
- **no Seq local**, com o `service.name` `webapi` e `worker`, do mesmo jeito que o do [servidor MCP](../docs/servidor-mcp.md#seq): `Information` ou mais grave, com a exceção inteira, e o endpoint no `appsettings.Development.json`.

O pedido que a API recusa por uma regra do negócio (um 404, um 409 ou um 422 vindo de um `Erro`) deixa um `Warning` com o `Codigo` e a `Descricao`, que diz o motivo e pode citar o banco, o final de uma conta ou de um cartão e o tipo da conta. A validação de entrada (400) não deixa nada, porque a mensagem pode repetir o que foi digitado, nem o recurso inexistente: o 404 dele e o 422 da despesa recorrente cujo beneficiário, categoria ou cartão não é do usuário.

A sincronização, pela API ou pelo worker, deixa os avisos, as recusas e o período recusado em `Warning`, as contagens em `Information` e a falha ao listar as conexões em `Error`, com os mesmos dados do [log do servidor MCP](../docs/servidor-mcp.md#log-do-servidor).

Os testes de integração tiram da API em memória os endpoints de log, de traces e de métricas do Seq e conferem que ficaram vazios: o log, os traces e as métricas deles não chegam ao Seq do desenvolvedor.

## Traces e métricas da API e do worker

O OpenTelemetry do `ServiceDefaults` manda os traces e as métricas (ASP.NET Core, HttpClient e runtime) a dois destinos, cada um com o seu exportador:

- **ao dashboard do Aspire**, pelas variáveis `OTEL_*` que o AppHost injeta;
- **ao Seq local**, pelos endpoints `OpenTelemetry:Traces:Seq:Endpoint` e `OpenTelemetry:Metrics:Seq:Endpoint` do `appsettings.Development.json` e a chave `Seq:ApiKey` dos User Secrets, a mesma do log. As variáveis `OTEL_*` não valem para ele, e sem o endpoint de um sinal o exportador dele não é registrado. Com o Seq fora do ar, o lote é descartado, e a API e o worker respondem como antes. No Seq, o `TraceId` de um log leva ao trace dele.

As métricas vão ao Seq em temporalidade delta, a que ele recomenda, e só as versões a partir da 2026.1 as aceitam por OTLP. Elas levam nomes de instrumento, rota, método, status e dados do runtime, nenhum dado financeiro.

O que cada span leva:

- **requisição da API:** método, rota, `url.path` (com os ids da rota), status e duração. A query string chega redigida (`?filtro=Redacted`), e o corpo, os headers e a exceção não vão;
- **consulta da API ao banco** (`AddConsultasBanco` da Persistence, pelo `Npgsql.OpenTelemetry`, registrado só na API), filha da requisição que a fez: o SQL parametrizado (tabelas, colunas e `$1`, `$2`), o banco, o host e o usuário do Postgres, nunca os valores dos parâmetros. Na falha do comando, o Npgsql grava no span a exceção, com a mensagem e a pilha, e a mensagem do Postgres pode repetir um valor; é o mesmo risco aceito do log de erro do EF, que já vai ao Seq, e as opções de rastreio do Npgsql não permitem desligá-lo. O worker não registra essa fonte: a consulta ao outbox a cada volta do laço viraria um trace raiz;
- **chamada da API à Pluggy** (instrumentação de `HttpClient` do ServiceDefaults), filha da requisição que a fez: método, host, caminho (com o itemId da conexão), status e duração. A query chega redigida, e o corpo e os headers, com o token da Pluggy, não vão. O log `System.Net.Http.HttpClient` da API registra a mesma URL. No worker, a chamada da sincronização diária aparece como trace raiz, sem requisição acima dela;
- **mensagem do outbox no worker** (`ControleFinanceiro.Outbox`, span `ProcessarMensagem`), aberto só quando há mensagem pendente: o `IdMensagem` e o `TipoEvento`, e, na falha, o status de erro com o tipo da exceção. O `Conteudo` da mensagem nunca vai, porque traz dados das transações importadas.

O servidor MCP e o agente de conciliação não sobem pelo AppHost: os pré-requisitos deles estão no [docs/servidor-mcp.md](../docs/servidor-mcp.md) e no [docs/agente-conciliacao.md](../docs/agente-conciliacao.md).
